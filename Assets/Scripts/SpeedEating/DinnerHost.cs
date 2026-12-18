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
        public int profile = -1, opponent = -1;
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
        internal Action<AiChatMessage[]> TestContext;
        internal Action<int, int, ConversationRhythm.DraftTime> TestTiming;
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
            // A match between two non-player characters can outlast the short
            // introduction. Keep it valid through this date, without delaying chat.
            if (Phase == Stage.Reveal)
            {
                int version = match.Version;
                foreach (var pair in match.Cycle.Background)
                    runner.StartCoroutine(ai.Simulate(pair.a, pair.b, memory.ToArray(), Remember,
                        () => match.Version == version || (match.Version == version + 1 && Phase == Stage.Chat)));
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
                        // Never disclose the other human's role until both receipts are closed.
                        update.opponent = match.Humans[1 - i];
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
            var rhythm = ai.Rhythm(chat.b);
#if CANNIBALCAFE_TEST_PLAYER
            if (Rehearse) rhythm = new ConversationRhythm("Lowercase only", new Random(239));
#endif
            int Left() => unchecked(match.Deadline - time());
            bool Active() => match.Version == version && Left() > 0;
            bool signaled = false;
            void Signal(bool value)
            {
                if (value || signaled) indicate?.Invoke(seat, version, value);
                signaled = value;
            }
            try
            {
                while (Active())
                {
                    int count = chat.messages.Count;
                    bool opening = count == 0;
                    bool crossed = !opening && chat.messages[count - 1].senderIndex == chat.b;
                    var history = ConversationRhythm.DraftContext(chat.messages, chat.b);
                    int started = time();
                    int quiet = rhythm.Read(history, chat.a);
                    int patience = rhythm.WaitForWriter();
                    // Briefly group a burst of messages. Continuous keystrokes
                    // alone never hold the other participant indefinitely.
                    while (Active() && chat.messages.Count == count)
                    {
                        int elapsed = unchecked(time() - started);
                        if (!paused && elapsed >= quiet && (elapsed >= quiet + patience || !Writing(seat))) break;
                        yield return null;
                    }
                    if (!Active() || Left() < 1500) yield break;
                    if (chat.messages.Count != count) continue;

                    string[] answers = null;
                    double chance = random.NextDouble();
#if CANNIBALCAFE_TEST_PLAYER
                    if (Rehearse) chance = 0;
                    if (seat == 0) TestContext?.Invoke(history);
#endif
                    yield return ai.Draft(chat.b, chat.a, history, memory.ToArray(), lines => answers = lines,
                        Left() / 1000f, crossed ? 1 : chance,
                        () => Active() && count == chat.messages.Count);
                    while (paused && Active()) yield return null;
                    if (!Active()) yield break;
                    if (chat.messages.Count != count) continue;
                    if (answers == null) yield break;

                    for (int part = 0; part < answers.Length; ++part)
                    {
                        bool followUp = part != 0;
                        if (followUp && Writing(seat)) yield break;
                        string answer = answers[part];
                        if (string.IsNullOrWhiteSpace(answer)) yield break;
                        var timing = rhythm.Compose(answer, followUp);
                        int gap = followUp ? random.Next(365, 1190) : 0;
                        // Never accelerate a long message into the last second.
                        if (Left() <= gap + timing.Duration) yield break;
                        int window = rhythm.OverlapWindow();
#if CANNIBALCAFE_TEST_PLAYER
                        if (Rehearse) window = 2300;
                        if (seat == 0) TestTiming?.Invoke(Left(), gap, timing);
#endif
                        if (opening || followUp || crossed) window = 0;
                        int reconsider = rhythm.WaitForWriter();
                        int begin = time(), pulse = 0, held = 0;
                        bool finished = false;
                        while (Active())
                        {
                            if (paused) { yield return null; continue; }
                            int elapsed = unchecked(time() - begin) - gap;
                            // A finished thought can be sent while another message
                            // is arriving. Abort an early draft or a stale follow-up.
                            int extra = chat.messages.Count - count;
                            if (extra > 0 && (extra != 1 || !timing.CanCross(
                                Math.Min(elapsed, timing.Duration - 1), window))) break;
                            if (elapsed >= timing.Duration) { finished = true; break; }
                            if (followUp && Writing(seat)) break;
                            if (reconsider > 0 && !followUp && extra == 0 && elapsed >= 0 &&
                                timing.Duration - elapsed > 1200 && Writing(seat))
                            {
                                held = reconsider;
                                reconsider = 0;
                            }
                            if (held > 0)
                            {
                                // Dots disappear while rereading. Move the start
                                // forward by the time actually spent waiting.
                                Signal(false);
                                int start = time();
                                while (Active() && chat.messages.Count == count &&
                                       (paused || unchecked(time() - start) < held)) yield return null;
                                begin = unchecked(begin + time() - start);
                                held = 0;
                                if (chat.messages.Count != count) break;
                                continue;
                            }
                            if (!timing.Writing(elapsed)) Signal(false);
                            else if (!signaled || elapsed >= pulse)
                            {
                                Signal(true);
                                pulse = elapsed + 1550;
                            }
                            yield return null;
                        }
                        if (!Active()) yield break;
                        Signal(false);
                        if (!finished) break;

                        // Memory and resync use actual delivery order, including
                        // the human's message just before a crossed response.
                        chat.messages.Add(new AiChatMessage { senderIndex = chat.b, text = answer });
                        count++;
#if CANNIBALCAFE_TEST_PLAYER
                        bool recalled = answer.IndexOf(seat == 0 ? "notebook" : "Hazel", StringComparison.OrdinalIgnoreCase) >= 0;
                        int elapsedMs = DinnerMatch.ChatSeconds * 1000 - Left();
                        Debug.Log($"DINNER PROBE AI seat={seat} partner={chat.b} opener={opening} ms={elapsedMs} part={part + 1} recall={recalled} keys={answer.Length} compose={timing.Duration} break={timing.PauseMs} crossed={chat.messages.Count != count}");
#endif
                        Line(seat, answer, false);
                        if (chat.messages.Count != count) break;
                    }
                    // A crossed message is still owed a response. On the next
                    // iteration present it to the model as the outstanding turn.
                    if (chat.messages.Count == count) yield break;
                }
            }
            finally
            {
                if (match.Version == version)
                {
                    Signal(false);
                    typing[seat] = false;
                }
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
