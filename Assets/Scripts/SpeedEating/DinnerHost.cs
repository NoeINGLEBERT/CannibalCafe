using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = System.Random;

namespace CannibalCafe.SpeedEating
{
    [Serializable]
    internal sealed class ChatNote
    {
        public string text;
        public bool sent;
    }

    // Private orders, affinities, assignments and AI context stay on the host.
    [Serializable]
    internal sealed class SeatUpdate
    {
        public Stage phase;
        public ModelState model;
        public int version, deadline, remaining, completed, seat;
        public bool[] ready;
        public bool cooldown;
        public int[] choices;
        public DatingProfile[] roster;
        public int profile = -1;
        public int meatDelta;
        public string voice;
        public Receipt[] receipts;
        public bool sync, waiting;
        public int vote;
        public ChatNote[] recent;
    }

    internal enum Intent { Ready, Vote, Message, Order, Continue, Typing, RetryModel }

    internal sealed class DinnerHost
    {
        private readonly MonoBehaviour runner;
        private readonly SpeedEatingAI ai;
        private readonly Random random = new Random();
        private readonly DinnerMatch match;
        private readonly DatingProfile[] profiles = new DatingProfile[DinnerMatch.Population];
        private readonly List<AiConversation> memory = new List<AiConversation>();
        private readonly AiConversation[] live = new AiConversation[2];
        private readonly bool[] typing = new bool[2], writing = new bool[2];
        private readonly int[] lastSignal = new int[2];
        private readonly List<ChatNote>[] recent = { new(), new() };
        private readonly Queue<(int seat, string text)> pending = new();
        private readonly Func<int> server;
        private readonly Action<int, int, bool> indicate;
        private int pausedAt, elapsedPause;
        private bool paused, networkPaused;
        private readonly Func<int> time;
        private readonly Action lockRoom;
        private readonly Action<int, SeatUpdate> publish;
        private readonly Action<int, int, string, bool> deliver;
        private int completed, seats;

        public Stage Phase => match.Phase;
#if CANNIBALCAFE_TEST_PLAYER
        internal int GuestProfile => match.Humans[1];
        internal bool Rehearse { get; set; }
        internal bool WithModel => live[0] != null;
        internal Func<string, int, string[]> TestTransport { set => ai.TestTransport = value; }
#endif

        public DinnerHost(MonoBehaviour runner, OpenRouterChat relay, Func<int> time, Action lockRoom,
            Action<int, SeatUpdate> publish, Action<int, int, string, bool> deliver, Action<int, int, bool> indicate = null)
        {
            this.runner = runner;
            server = time;
            this.time = () => unchecked((paused ? pausedAt : server()) - elapsedPause);
            this.lockRoom = lockRoom;
            this.publish = publish;
            this.deliver = deliver;
            this.indicate = indicate;
            ai = new SpeedEatingAI(relay);
            match = new DinnerMatch(random, id => profiles[id].meatKg);
            ai.StateChanged += () =>
            {
                UpdateClock();
                if (!networkPaused) Resync();
            };
        }

        public void Pause(bool value)
        {
            networkPaused = value;
            UpdateClock();
        }

        // A rejoin must not clear an outstanding service pause, or vice versa.
        private void UpdateClock()
        {
            bool value = networkPaused || ai.State != ModelState.Ready;
            if (value == paused) return;
            if (value) pausedAt = server();
            else elapsedPause = unchecked(elapsedPause + server() - pausedAt);
            paused = value;
            if (!paused)
                while (pending.Count != 0)
                {
                    var message = pending.Dequeue();
                    if (Phase == Stage.Chat) Speak(message.seat, message.text);
                }
        }

        // Resume uses the same roles, outstanding orders, messages and clock. Do not start
        // the conversation or the model a second time when a player rejoins.
        public void Resync() => PublishState(true);

        public void Start(int players)
        {
            UpdatePlayers(players);
            runner.StartCoroutine(ai.Generate(profile =>
            {
                if (profiles[profile.index] != null) return;
                profiles[profile.index] = profile;
                completed++;
                Refresh();
            }));
        }

        public void UpdatePlayers(int players)
        {
            if (Phase != Stage.Lobby) return;
            seats = players;
            if (seats == 1) match.SetReady(1, false, time());
            Refresh();
        }

        public void Handle(int seat, int version, Intent intent, int value, string text)
        {
            if (networkPaused || version != match.Version || seat < 0 || seat >= seats) return;
            if (intent == Intent.RetryModel) { ai.Retry(); return; }
            if (paused)
            {
                // A reliable guest message may already be in flight when the
                // pause reaches their screen. Deliver it once the clock resumes.
                if (Phase == Stage.Chat && intent == Intent.Message && pending.Count < 24 &&
                    !string.IsNullOrWhiteSpace(text) && text.Length <= 280)
                    pending.Enqueue((seat, text.Trim()));
                else if (Phase == Stage.Chat && intent == Intent.Vote) match.Vote(seat, value);
                return;
            }
            int now = time();
            if (match.Tick(now)) { Refresh(); return; }
            switch (intent)
            {
                case Intent.Ready when Phase == Stage.Lobby || Phase == Stage.Reservation:
                    if (match.SetReady(seat, value == 1, now)) Refresh();
                    break;
                case Intent.Continue when Phase == Stage.Check:
                    if (match.SetReady(seat, true, now) && Phase != Stage.Check) Refresh();
                    break;
                case Intent.Vote:
                    match.Vote(seat, value);
                    break;
                case Intent.Order:
                    if (match.Order(seat, value) && Phase == Stage.Check) Refresh();
                    break;
                case Intent.Message when Phase == Stage.Chat:
                    if (!string.IsNullOrWhiteSpace(text) && text.Length <= 280)
                        Speak(seat, text.Trim());
                    break;
                case Intent.Typing when Phase == Stage.Chat:
                    if (live[seat] == null) indicate?.Invoke(1 - seat, version, value == 1);
                    else
                    {
                        writing[seat] = value == 1;
                        lastSignal[seat] = now;
                    }
                    break;
            }
        }

        public void Tick()
        {
            if (!paused && match.Tick(time())) Refresh();
        }

        private void Refresh()
        {
            if (match.Reserve(seats, completed)) lockRoom();
            if (Phase == Stage.Reveal || Phase == Stage.Order)
            {
                for (int i = 0; i < seats; i++)
                {
                    if (live[i]?.messages.Count > 0) Remember(live[i]);
                    live[i] = null;
                    typing[i] = writing[i] = false;
                    recent[i].Clear();
                }
            }

            PublishState(false);
            // Run background exchanges during the profile reveal, leaving both model
            // slots available for the two phones as soon as the chat opens.
            if (Phase == Stage.Reveal)
            {
                int version = match.Version;
                foreach (var pair in match.Cycle.Background)
                    runner.StartCoroutine(ai.Simulate(pair.a, pair.b, memory.ToArray(), Remember,
                        () => match.Version == version));
            }
            if (Phase != Stage.Chat) return;
            for (int i = 0; i < seats; i++)
            {
                int a = match.Humans[i], b = match.Cycle.Partners[i];
                if (b == match.Humans[1 - i]) continue;
                live[i] = new AiConversation
                {
                    a = a, b = b, aName = profiles[a].FullName, bName = profiles[b].FullName,
                    messages = new List<AiChatMessage>()
                };
                bool starts = random.Next(2) == 0;
#if CANNIBALCAFE_TEST_PLAYER
                starts |= Rehearse;
#endif
                if (starts) runner.StartCoroutine(Reply(i, match.Version));
            }
        }

        private void PublishState(bool sync)
        {
            for (int i = 0; i < seats; i++)
            {
                var update = new SeatUpdate
                {
                    version = match.Version, phase = Phase, seat = i, model = ai.State,
                    deadline = unchecked(match.Deadline + elapsedPause),
                    remaining = Math.Max(0, unchecked(match.Deadline - time())),
                    sync = sync, roster = sync && Phase != Stage.Lobby ? profiles : null,
                    waiting = match.HasOrdered(i) || (Phase == Stage.Check && match.Ready[i]),
                    vote = match.CurrentVote(i),
                    recent = sync && Phase == Stage.Chat ? recent[i].ToArray() : null,
                    completed = completed, ready = match.Ready.Take(seats).ToArray()
                };
                switch (Phase)
                {
                    case Stage.Reservation:
                        update.profile = match.Humans[i];
                        update.voice = ai.Voice(update.profile);
                        update.roster = profiles;
                        break;
                    case Stage.Reveal:
                    case Stage.Chat:
                        update.profile = match.Cycle.Partners[i];
                        break;
                    case Stage.Order:
                        update.choices = match.Choices(i);
                        update.cooldown = match.Cooldown[i];
                        break;
                    case Stage.Check:
                        update.receipts = match.Receipts.ToArray();
                        break;
                    case Stage.Victory:
                        update.profile = match.Winner;
                        update.meatDelta = match.MeatDelta(i);
                        break;
                }
                publish(i, update);
            }

        }

        private void Line(int seat, string text, bool sent)
        {
            var log = recent[seat];
            log.Add(new ChatNote { text = text, sent = sent });
            if (log.Count > 24) log.RemoveAt(0);
            deliver(seat, match.Version, text, sent);
        }

        private void Speak(int seat, string text)
        {
            writing[seat] = false;
            Line(seat, text, true);
            if (live[seat] == null)
            {
                Line(1 - seat, text, false);
                return;
            }
            live[seat].messages.Add(new AiChatMessage { senderIndex = match.Humans[seat], text = text });
            if (!typing[seat]) runner.StartCoroutine(Reply(seat, match.Version));
        }

        private bool Writing(int seat) => writing[seat] && unchecked(time() - lastSignal[seat]) < 2600;

        private IEnumerator Reply(int seat, int version)
        {
            typing[seat] = true;
            AiConversation chat = live[seat];
            bool Active() => match.Version == version && unchecked(match.Deadline - time()) > 0;
            try
            {
                while (Active())
                {
                    int count = chat.messages.Count;
                    bool opening = count == 0;
                    int started = time();
                    int quiet = opening ? ConversationRhythm.WaitBeforeOpening(random) : random.Next(430, 890);
                    // Give a player the floor. A new burst replaces the draft
                    // immediately, even during the initial silent hesitation.
                    while (Active() && chat.messages.Count == count &&
                           (paused || unchecked(time() - started) < quiet || Writing(seat)))
                        yield return null;
                    if (!Active() || unchecked(match.Deadline - time()) < 1000) yield break;
                    if (chat.messages.Count != count) continue;

                    var history = chat.messages.ToArray();
                    string[] answers = null;
                    int requested = time();
                    double chance = random.NextDouble();
#if CANNIBALCAFE_TEST_PLAYER
                    if (Rehearse) chance = 0;
#endif
                    yield return ai.Draft(chat.b, chat.a, history, memory.ToArray(), lines => answers = lines,
                        unchecked(match.Deadline - time()) / 1000f, chance,
                        () => Active() && count == chat.messages.Count);
                    while (paused && Active()) yield return null;
                    if (!Active()) yield break;
                    if (chat.messages.Count != count) continue;
                    if (answers == null) yield break;

                    for (int part = 0; part < answers.Length; ++part)
                    {
                        string answer = answers[part];
                        int left = unchecked(match.Deadline - time());
                        if (string.IsNullOrWhiteSpace(answer) || left < (part == 0 ? 830 : 2800)) yield break;
                        if (part != 0 && Writing(seat)) yield break;
                        string previous = part == 0 ? history.LastOrDefault()?.text ?? "" : "";
                        int read = part != 0 ? random.Next(390, 820) : opening ? random.Next(170, 500)
                            : random.Next(210, 510) + Math.Min(previous.Length * 17, 1480);
                        int typed = (int)(1000 * SpeedEatingAI.TypingSeconds(answer, previous));
                        int lag = part == 0 ? unchecked(time() - requested) : 0;
                        int compose = Math.Max(opening ? 1950 : 880, Math.Min(opening ? 5650 : 7300,
                            typed - Math.Min(1200, lag) - Math.Min(read, 1000)));
                        // A follow-up is the end of the thought already being
                        // typed. Avoid another full reading/thinking delay.
                        if (part > 0) compose = Math.Min(3150, Math.Max(880, (int)(typed * .49f)));
                        int duration = Math.Min(left - 100, read + compose);
                        int pulse = Math.Min(read, duration - 640);
                        int begin = time();
                        bool signaled = false;
                        while (Active() && chat.messages.Count == count)
                        {
                            if (paused) { yield return null; continue; }
                            if (Writing(seat) && (opening || part > 0)) break;
                            int elapsed = unchecked(time() - begin);
                            if (elapsed >= duration) break;
                            if (elapsed >= pulse)
                            {
                                indicate?.Invoke(seat, version, true);
                                signaled = true;
                                pulse = elapsed + 1650;
                            }
                            yield return null;
                        }
                        if (!Active()) yield break;
                        if (signaled) indicate?.Invoke(seat, version, false);
                        if (chat.messages.Count != count) break;
                        if (Writing(seat) && (opening || part > 0)) yield break;

                        // Only delivered bubbles belong in memory and resync.
                        chat.messages.Add(new AiChatMessage { senderIndex = chat.b, text = answer });
                        count++;
#if CANNIBALCAFE_TEST_PLAYER
                        // Only aggregate timing and known test markers. Don't log a player's text.
                        bool recalled = answer.IndexOf(seat == 0 ? "notebook" : "Hazel", StringComparison.OrdinalIgnoreCase) >= 0;
                        int elapsedMs = DinnerMatch.ChatSeconds * 1000 - unchecked(match.Deadline - time());
                        Debug.Log($"DINNER PROBE AI seat={seat} partner={chat.b} opener={opening} ms={elapsedMs} part={part + 1} recall={recalled}");
#endif
                        Line(seat, answer, false);
                    }
                    if (chat.messages.Count == count) yield break;
                }
            }
            finally
            {
                if (match.Version == version) typing[seat] = false;
            }
        }

        private void Remember(AiConversation conversation)
        {
            if (conversation == null) return;
            memory.Add(conversation);
            if (memory.Count > 60) memory.RemoveAt(0);
        }
    }
}
