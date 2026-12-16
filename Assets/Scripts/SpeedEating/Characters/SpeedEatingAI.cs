using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using static CannibalCafe.SpeedEating.DatingCatalog;

namespace CannibalCafe.SpeedEating
{
    // One instance per table, owned by the Photon host. The private roles stay here.
    public sealed class SpeedEatingAI
    {
        readonly OpenRouterChat relay;
        readonly DatingCharacter[] cast;
        float retryAt;
        int liveRequests;
        bool simulating;
        bool fallbackReported;

        public SpeedEatingAI(OpenRouterChat relay)
        {
            this.relay = relay;
            try
            {
                cast = Resources.Load<DatingCatalog>("DatingCatalog").CreateTable();
            }
            catch (Exception e) when (e is NullReferenceException or ArgumentException or
                                      IndexOutOfRangeException or FormatException or OverflowException)
            {
                throw new InvalidOperationException("Check the Speed Eating dating catalog and portrait assets.", e);
            }
        }

        public IEnumerator Generate(Action<DatingProfile> completed)
        {
            foreach (var character in cast)
            {
                var payload = new { speaker = character.Role() };
                string[] answers = null;
                yield return Request("speed-profile", payload, 3, 45, lines => answers = lines);
                var profile = character.Profile;
                profile.answers = answers ?? LocalDialogue.Answers(character);
                completed(profile);
                yield return null;
            }
        }

        public IEnumerator Reply(int speaker, int partner, IReadOnlyList<AiChatMessage> history,
            IReadOnlyList<AiConversation> memories, Action<string> done, float secondsLeft = 120f)
        {
            var actor = cast[speaker];
            var other = cast[partner].Profile;
            var payload = new
            {
                speaker = actor.Role(),
                partner = cast[partner].PublicInfo(),
                history = Recent(history, 16, 280),
                memories = Recall(memories, speaker, -1),
                secondsLeft = Mathf.Clamp(Mathf.CeilToInt(secondsLeft), 0, 120)
            };
            string[] reply = null;
            liveRequests++;
            try
            {
                yield return Request("speed-reply", payload, 1, 12, lines => reply = lines);
            }
            finally { liveRequests--; }
            done(reply?[0] ?? LocalDialogue.Reply(actor, other, payload.history, payload.memories));
        }

        public IEnumerator Simulate(int a, int b, IReadOnlyList<AiConversation> memories, Action<AiConversation> done)
        {
            // The relay reserves one batch slot. Human conversations can start while a batch runs.
            float deadline = Time.realtimeSinceStartup + 40f;
            while ((simulating || liveRequests != 0) && Time.realtimeSinceStartup < deadline)
                yield return null;

            var first = cast[a];
            var second = cast[b];
            string[] lines = null;
            if (!simulating && liveRequests == 0)
            {
                simulating = true;
                try
                {
                    var payload = new { speaker = first.Role(), partner = second.Role(), memories = Recall(memories, a, b) };
                    yield return Request("speed-date", payload, 4, 36, result => lines = result);
                }
                finally { simulating = false; }
            }
            lines ??= LocalDialogue.Date(first, second);
            var conversation = new AiConversation
            {
                a = a, b = b, aName = first.Profile.FullName, bName = second.Profile.FullName,
                messages = new List<AiChatMessage>()
            };
            for (int i = 0; i < lines.Length; i++)
                conversation.messages.Add(new AiChatMessage { senderIndex = i % 2 == 0 ? a : b, text = lines[i] });
            done(conversation);
        }

        IEnumerator Request(string operation, object payload, int count, int timeout, Action<string[]> success)
        {
            if (!relay || Time.realtimeSinceStartup < retryAt)
                yield break;

            AiResult<string[]> response = null;
            for (int i = 0; i < 3; i++)
            {
                yield return relay.RequestLines("/v1/" + operation, payload, count, timeout, result => response = result);
                if (response?.Success == true && response.Value.All(line => line.Length <= 280))
                {
                    success(response.Value);
                    fallbackReported = false;
                    retryAt = 0;
                    yield break;
                }
                if (response?.ErrorCode != "busy" || i == 2)
                    break;
                yield return new WaitForSecondsRealtime(1.5f);
            }

            // Avoid six consecutive session timeouts for an offline or older relay.
            if (response?.RelayUnavailable == true && response.ErrorCode != "busy")
                retryAt = Time.realtimeSinceStartup + 30f;
            if (!fallbackReported)
            {
                fallbackReported = true;
                Debug.LogWarning($"Speed Eating uses local lines for {operation} ({response?.ErrorCode}).");
            }
        }

        AiConversation[] Recall(IReadOnlyList<AiConversation> memories, int speaker, int other)
        {
            // Keep at least the last encounter with each date before taking older repeats.
            if (memories == null) return Array.Empty<AiConversation>();
            var seen = new HashSet<(int, int)>();
            var recent = new List<AiConversation>();
            var older = new List<AiConversation>();
            for (int i = memories.Count - 1; i >= 0; i--)
            {
                var m = memories[i];
                if (m?.messages == null || m.messages.Count == 0 || m.a < 0 || m.b < 0 ||
                    (m.a != speaker && m.b != speaker && m.a != other && m.b != other)) continue;
                var list = seen.Add((Math.Min(m.a, m.b), Math.Max(m.a, m.b))) ? recent : older;
                if (list.Count < 10) list.Add(m);
            }
            return recent.Concat(older).Take(10).Reverse()
                .Select(m => new AiConversation
                {
                    a = m.a, b = m.b, aName = cast[m.a].Profile.FullName, bName = cast[m.b].Profile.FullName,
                    messages = Recent(m.messages, 6, 160).ToList()
                }).ToArray();
        }

        static AiChatMessage[] Recent(IReadOnlyList<AiChatMessage> history, int count, int limit)
        {
            if (history == null) return Array.Empty<AiChatMessage>();
            return history.Skip(Math.Max(0, history.Count - count)).Select(m =>
            {
                int length = Math.Min(limit, m.text.Length);
                if (length > 0 && char.IsHighSurrogate(m.text[length - 1])) length--;
                return new AiChatMessage { senderIndex = m.senderIndex, text = m.text.Substring(0, length) };
            }).ToArray();
        }

        // Jones & Bergen, equation 1. Count perceived characters, including emoji, once.
        // The caller subtracts time already spent generating the message.
        public static float TypingSeconds(string reply, string previousMessage)
        {
            int typed = new StringInfo(reply ?? "").LengthInTextElements;
            int read = new StringInfo(previousMessage ?? "").LengthInTextElements;
            float delay = 1f + typed * (.3f + .03f * Normal()) + read * (.03f + .003f * Normal());
            // Gamma(2.5, scale .25) equals one eighth of a chi-square with five degrees of freedom.
            for (int i = 0; i < 5; i++)
            {
                float sample = Normal();
                delay += sample * sample * .125f;
            }
            return Mathf.Max(1f, delay);
        }
    }
}
