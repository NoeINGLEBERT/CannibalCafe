using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using static CannibalCafe.SpeedEating.DatingCatalog;

namespace CannibalCafe.SpeedEating
{
    internal enum ModelState { Ready, Unavailable, Retrying }

    // One instance per table, owned by the Photon host. All public answers,
    // openers, follow-ups and background conversations come from the relay.
    public sealed class SpeedEatingAI
    {
        readonly OpenRouterChat relay;
        readonly DatingCharacter[] cast;
        readonly int[] openingSequence = new int[DinnerMatch.Population];
        int liveRequests, retry, requests, heldBy;
        bool simulating;

        internal ModelState State { get; private set; }
        internal event Action StateChanged;

#if UNITY_EDITOR || CANNIBALCAFE_TEST_PLAYER
        // Explicit test transport. Never present in either game build.
        public Func<string, int, string[]> TestTransport { get; set; }
#endif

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

        internal void Retry()
        {
            if (State != ModelState.Unavailable) return;
            retry++;
            Change(ModelState.Retrying);
        }

        void Change(ModelState value)
        {
            if (State == value) return;
            State = value;
            StateChanged?.Invoke();
        }

        public IEnumerator Generate(Action<DatingProfile> completed)
        {
            var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            bool Unique(string[] lines)
            {
                var keys = lines.Select(s => new string(s.Where(char.IsLetterOrDigit).ToArray())).ToArray();
                if (keys.Any(k => k.Length == 0 || used.Contains(k)) ||
                    keys.Distinct(used.Comparer).Count() != keys.Length) return false;
                used.UnionWith(keys);
                return true;
            }
            foreach (var character in cast)
            {
                var payload = new { speaker = character.Role() };
                var profile = character.Profile;
                yield return Request("speed-profile", payload, 3, 45, lines => profile.answers =
                    lines.Select((s, i) => TextingVoice.Format(character.Primary, s, profile.prompts[i])).ToArray(),
                    accept: Unique);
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
            IReadOnlyList<AiConversation> memories, Action<string[]> done, float secondsLeft, double chance,
            Func<bool> relevant = null)
        {
            var actor = cast[speaker];
            var rows = Recent(history, 16, 280);
            var dates = Recall(memories, speaker, -1, rows.LastOrDefault()?.text);
            int seconds = Mathf.Clamp(Mathf.CeilToInt(secondsLeft), 0, DinnerMatch.ChatSeconds);
            int count = ConversationRhythm.Count(actor, rows, seconds, chance);
            // Rotate the other person's three answers and occupation among
            // this person's dates. A rematch takes priority over these hints.
            bool opening = rows.Length == 0 || rows.All(m => ConversationMemory.IsHello(m.text));
            int focus = opening ? openingSequence[partner]++ % 4 : 0;
            var payload = new
            {
                speaker = actor.Role(), partner = cast[partner].PublicInfo(),
                history = rows, memories = dates, secondsLeft = seconds, bubbles = count, focus
            };
            liveRequests++;
            try
            {
                int budget = Mathf.Clamp(Mathf.FloorToInt(secondsLeft - .5f), 1, 10);
                yield return Request("speed-reply", payload, count, budget, lines =>
                    done(lines.Select(s => TextingVoice.Format(actor.Primary, s)).ToArray()), relevant);
            }
            finally { liveRequests--; }
        }

        public IEnumerator Simulate(int a, int b, IReadOnlyList<AiConversation> memories, Action<AiConversation> done,
            Func<bool> relevant = null)
        {
            // Reserve the interactive slots for the players.
            while (simulating || liveRequests != 0)
            {
                if (relevant?.Invoke() == false) yield break;
                yield return null;
            }
            var first = cast[a];
            var second = cast[b];
            string[] lines = null;
            simulating = true;
            try
            {
                var payload = new { speaker = first.Role(), partner = second.Role(), memories = Recall(memories, a, b) };
                yield return Request("speed-date", payload, 4, 36, result => lines = result, relevant);
            }
            finally { simulating = false; }
            if (lines == null) yield break;
            var conversation = new AiConversation
            {
                a = a, b = b, aName = first.Profile.FullName, bName = second.Profile.FullName,
                messages = new List<AiChatMessage>()
            };
            for (int i = 0; i < lines.Length; i++)
            {
                int sender = i % 2 == 0 ? a : b;
                conversation.messages.Add(new AiChatMessage
                {
                    senderIndex = sender, text = TextingVoice.Format(cast[sender].Primary, lines[i])
                });
            }
            done(conversation);
        }

        // The relay serializes the non-interactive work. A different table may
        // occupy its slot for the full duration of a six-card deal. Give way
        // between attempts, within the original request's deadline.
        internal static float BusyDelay(bool live, int retries)
        {
            if (live) return retries < 3 ? .28f + .2f * retries : 0;
            return retries < 7 ? .7f + .4f * retries : 0;
        }

        // Failed jobs stay at their exact call site until either player retries.
        // A late response from a different job cannot dismiss the pause.
        IEnumerator Request(string operation, object payload, int count, int timeout, Action<string[]> success,
            Func<bool> relevant = null, Func<string[], bool> accept = null)
        {
            int ticket = ++requests;
            while (true)
            {
                while (State != ModelState.Ready &&
                       (State != ModelState.Retrying || heldBy != ticket)) yield return null;
                if (relevant?.Invoke() == false)
                {
                    if (State == ModelState.Retrying && heldBy == ticket) Change(ModelState.Ready);
                    yield break;
                }
                int attempt = retry;
                bool live = operation == "speed-reply";
                float deadline = Time.realtimeSinceStartup + timeout;
                string problem = null;
                int busy = 0, duplicates = 0;
                bool rejected = false;
                while (true)
                {
                    if (State == ModelState.Unavailable || attempt != retry) break;
                    int remaining = Mathf.CeilToInt(deadline - Time.realtimeSinceStartup);
                    if (remaining <= 0) break;
                    AiResult<string[]> response = null;
#if UNITY_EDITOR || CANNIBALCAFE_TEST_PLAYER
                    if (TestTransport != null)
                    {
                        var sample = TestTransport(operation, count);
                        if (sample != null) response = AiResult<string[]>.Succeeded(sample);
                    }
                    else
#endif
                    if (relay)
                        yield return relay.RequestLines("/v1/" + operation, payload, count, remaining, result => response = result);

                    if (relevant?.Invoke() == false) yield break;
                    if (response?.Success == true && response.Value.Length == count &&
                        response.Value.All(line => !string.IsNullOrWhiteSpace(line) && line.Length <= 280))
                    {
                        if (accept != null && !accept(response.Value))
                        {
                            problem = "duplicate profile answer";
                            if (++duplicates == 3) break;
                            continue;
                        }
                        if (State == ModelState.Retrying && attempt == retry) Change(ModelState.Ready);
                        success(response.Value);
                        yield break;
                    }
                    problem = response?.ErrorCode;
                    float delay;
                    if (problem == "busy") delay = BusyDelay(live, busy++);
                    else if (problem == "invalid_model_response" && !rejected)
                    {
                        rejected = true;
                        delay = live ? .28f : .85f;
                    }
                    else break;
                    if (delay <= 0 || Time.realtimeSinceStartup + delay >= deadline) break;
                    yield return new WaitForSecondsRealtime(delay);
                    if (relevant?.Invoke() == false) yield break;
                }
                if (attempt != retry || State == ModelState.Unavailable) continue;
                Debug.LogWarning($"Speed Eating paused for {operation} ({problem ?? "no response"}).");
                heldBy = ticket;
                Change(ModelState.Unavailable);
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

        // Adapted from Jones & Bergen for 90 s rounds. Reading and the variable pause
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
