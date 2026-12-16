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
        readonly int[] openingSequence = new int[DinnerMatch.Population];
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
                for (int i = 0; i < cast.Length; i++) openingSequence[i] = UnityEngine.Random.Range(0, 4);
            }
            catch (Exception e) when (e is NullReferenceException or ArgumentException or
                                      IndexOutOfRangeException or FormatException or OverflowException)
            {
                throw new InvalidOperationException("Check the Speed Eating dating catalog and portrait assets.", e);
            }
        }

        internal string Voice(int person) => TextingVoice.Cue(cast[person]);

        public IEnumerator Generate(Action<DatingProfile> completed)
        {
            foreach (var character in cast)
            {
                var payload = new { speaker = character.Role(drafting: true) };
                string[] answers = null;
                yield return Request("speed-profile", payload, 3, 45, lines => answers = lines);
                var profile = character.Profile;
                profile.answers = LocalDialogue.Answers(character, answers);
                completed(profile);
                yield return null;
            }
        }

        public IEnumerator Reply(int speaker, int partner, IReadOnlyList<AiChatMessage> history,
            IReadOnlyList<AiConversation> memories, Action<string> done, float secondsLeft = DinnerMatch.ChatSeconds)
        {
            yield return Draft(speaker, partner, history, memories, lines => done(lines[0]), secondsLeft, 1);
        }

        internal IEnumerator Draft(int speaker, int partner, IReadOnlyList<AiChatMessage> history,
            IReadOnlyList<AiConversation> memories, Action<string[]> done, float secondsLeft, double chance)
        {
            var actor = cast[speaker];
            var other = cast[partner].Profile;
            var payload = new
            {
                speaker = actor.Role(),
                partner = cast[partner].PublicInfo(),
                history = Recent(history, 16, 280),
                memories = Recall(memories, speaker, -1, history?.LastOrDefault()?.text),
                secondsLeft = Mathf.Clamp(Mathf.CeilToInt(secondsLeft), 0, DinnerMatch.ChatSeconds)
            };
            var rows = payload.history;
            var dates = payload.memories;
            int turn = rows.Count(m => m.senderIndex == speaker);
            string last = rows.LastOrDefault()?.text ?? "";
            bool greeting = rows.Length == 0 || (turn == 0 && rows.All(m => ConversationMemory.IsHello(m.text)));
            bool checkIn = turn == 0 && ConversationMemory.IsCheckIn(last);
            bool recall = ConversationMemory.AsksAboutUs(last);
            string raw = ConversationMemory.SpecificAnswer(speaker, partner, last, rows, memories);
            if (greeting || recall || checkIn)
            {
                raw = ConversationMemory.ReturnTo(actor, other, dates, recall, rows);
                if (raw == null && recall) raw = $"First time at my table, I think, {other.name}";
                if (raw == null)
                {
                    int topic = openingSequence[partner]++ % 4;
                    raw = LocalDialogue.Open(actor, other, cast[partner].Topic, topic);
                }
            }
            if (checkIn)
            {
                string reply = LocalDialogue.Bold(actor) ? "Better now. " :
                    (speaker % 2 == 0 ? "A little nervous. " : "Doing well. ");
                raw = reply + raw;
            }
            else if (actor.Topic != null && ConversationMemory.Normal(last) == ConversationMemory.Normal(actor.Topic.Question)
                     && !ConversationMemory.Repeated(actor.Topic.Answer, speaker, rows, dates))
            {
                raw = actor.Topic.Answer;
            }
            if (raw == null)
            {
                liveRequests++;
                try
                {
                    int budget = Mathf.Clamp(Mathf.FloorToInt(secondsLeft - .8f), 1, 4);
                    yield return Request("speed-reply", payload, 1, budget, lines => raw = lines[0]);
                }
                finally { liveRequests--; }
                if (LocalDialogue.MissedQuestion(last, raw) || ConversationMemory.Repeated(raw, speaker, rows, dates))
                    raw = LocalDialogue.Reply(actor, other, rows, dates);
            }
            int meetings = dates.Count(m => ConversationMemory.Pair(m, speaker, partner));
            done(ConversationRhythm.Compose(actor, raw, rows, payload.secondsLeft, chance, turn, meetings));
        }

        public IEnumerator Simulate(int a, int b, IReadOnlyList<AiConversation> memories, Action<AiConversation> done)
        {
            // The relay reserves one batch slot. Human conversations can start while a batch runs.
            float deadline = Time.realtimeSinceStartup + 40f;
            while ((simulating || liveRequests != 0) && Time.realtimeSinceStartup < deadline)
                yield return null;

            var first = cast[a];
            var second = cast[b];
            var dates = Recall(memories, a, b);
            string[] lines = null;
            if (!simulating && liveRequests == 0)
            {
                simulating = true;
                try
                {
                    var payload = new { speaker = first.Role(), partner = second.Role(), memories = dates };
                    yield return Request("speed-date", payload, 4, 36, result => lines = result);
                }
                finally { simulating = false; }
            }
            if (lines == null || ConversationMemory.Repeated(lines[0], a, Array.Empty<AiChatMessage>(), dates))
                lines = LocalDialogue.Date(first, second, dates);
            else for (int i = 0; i < lines.Length; i++)
                lines[i] = TextingVoice.Apply(i % 2 == 0 ? first : second, lines[i], i, i < 2);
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
            bool live = operation == "speed-reply";
            float deadline = Time.realtimeSinceStartup + timeout;
            for (int i = 0; i < 3; i++)
            {
                int remaining = live ? Mathf.CeilToInt(deadline - Time.realtimeSinceStartup) : timeout;
                if (remaining <= 0) break;
                yield return relay.RequestLines("/v1/" + operation, payload, count, remaining, result => response = result);
                if (response?.Success == true && response.Value.All(line => line.Length <= 280))
                {
                    success(response.Value);
                    fallbackReported = false;
                    retryAt = 0;
                    yield break;
                }
                // A model can occasionally echo the supplied subject verbatim.
                // Give a rejected profile one fresh attempt while still in the lobby.
                if (i == 0 && operation == "speed-profile" && response?.ErrorCode == "invalid_model_response")
                    continue;
                if (response?.ErrorCode != "busy" || i == 2) break;
                yield return new WaitForSecondsRealtime(live ? .24f : 1.5f);
            }

            // Avoid six consecutive session timeouts for an offline or older relay.
            if (response?.RelayUnavailable == true && response.ErrorCode != "busy")
                retryAt = Time.realtimeSinceStartup + (live ? 6f : 30f);
            if (!fallbackReported)
            {
                fallbackReported = true;
                Debug.LogWarning($"Speed Eating uses local lines for {operation} ({response?.ErrorCode}).");
            }
        }

        AiConversation[] Recall(IReadOnlyList<AiConversation> memories, int speaker, int other, string request = null)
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
                    m.a >= cast.Length || m.b >= cast.Length || m.a == m.b ||
                    (m.a != speaker && m.b != speaker && m.a != other && m.b != other)) continue;
                var list = seen.Add((Math.Min(m.a, m.b), Math.Max(m.a, m.b))) ? recent : older;
                if (list.Count < 10) list.Add(m);
            }
            return recent.Concat(older).Take(10).Reverse()
                .Select(m => new AiConversation
                {
                    a = m.a, b = m.b, aName = cast[m.a].Profile.FullName, bName = cast[m.b].Profile.FullName,
                    messages = Recent(ConversationMemory.Excerpts(m, request).ToArray(), 6, 160).ToList()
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

        // Adapted from Jones & Bergen for 60 s rounds. Reading and the variable pause
        // stay separate from the faster mobile typing cadence.
        public static float TypingSeconds(string reply, string previousMessage)
        {
            int typed = new StringInfo(reply ?? "").LengthInTextElements;
            int read = new StringInfo(previousMessage ?? "").LengthInTextElements;
            float delay = .7f + typed * Mathf.Clamp(.128f + .025f * Normal(), .085f, .185f)
                                + Mathf.Min(1.75f, read * .021f);
            // Gamma(2.5, scale .25) equals one eighth of a chi-square with five degrees of freedom.
            for (int i = 0; i < 5; i++)
            {
                float sample = Normal();
                delay += sample * sample * .125f;
            }
            return Mathf.Clamp(delay, 1.55f, 8.6f);
        }
    }
}
