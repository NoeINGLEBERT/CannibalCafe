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
        public int version, deadline, completed, seat;
        public bool[] ready;
        public bool cooldown;
        public int[] choices;
        public DatingProfile[] roster;
        public int profile = -1;
        public Receipt[] receipts;
        public bool sync, waiting;
        public int vote;
        public ChatNote[] recent;
    }

    internal enum Intent { Ready, Vote, Message, Order, Continue, Typing }

    internal sealed class DinnerHost
    {
        private readonly MonoBehaviour runner;
        private readonly SpeedEatingAI ai;
        private readonly Random random = new Random();
        private readonly DinnerMatch match;
        private readonly DatingProfile[] profiles = new DatingProfile[DinnerMatch.Population];
        private readonly List<AiConversation> memory = new List<AiConversation>();
        private readonly AiConversation[] live = new AiConversation[2];
        private readonly bool[] typing = new bool[2];
        private readonly List<ChatNote>[] recent = { new(), new() };
        private readonly Func<int> server;
        private readonly Action<int, int, bool> indicate;
        private int pausedAt, elapsedPause;
        private bool paused;
        private readonly Func<int> time;
        private readonly Action lockRoom;
        private readonly Action<int, SeatUpdate> publish;
        private readonly Action<int, int, string, bool> deliver;
        private int completed, seats;

        public Stage Phase => match.Phase;
#if CANNIBALCAFE_TEST_PLAYER
        internal int GuestProfile => match.Humans[1];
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
            match = new DinnerMatch(random);
        }

        public void Pause(bool value)
        {
            if (value == paused) return;
            if (value) pausedAt = server();
            else elapsedPause = unchecked(elapsedPause + server() - pausedAt);
            paused = value;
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
            if (paused || version != match.Version || seat < 0 || seat >= seats) return;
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
                case Intent.Typing when Phase == Stage.Chat && live[seat] == null:
                    indicate?.Invoke(1 - seat, version, value == 1);
                    break;
            }
        }

        public void Tick()
        {
            if (match.Tick(time())) Refresh();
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
                    typing[i] = false;
                    recent[i].Clear();
                }
            }

            PublishState(false);
            // Run background exchanges during the profile reveal, leaving both model
            // slots available for the two phones as soon as the chat opens.
            if (Phase == Stage.Reveal)
                foreach (var pair in match.Cycle.Background)
                    runner.StartCoroutine(ai.Simulate(pair.a, pair.b, memory.ToArray(), Remember));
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
                if (random.Next(2) == 0) runner.StartCoroutine(Reply(i, match.Version));
            }
        }

        private void PublishState(bool sync)
        {
            for (int i = 0; i < seats; i++)
            {
                var update = new SeatUpdate
                {
                    version = match.Version, phase = Phase, seat = i, deadline = unchecked(match.Deadline + elapsedPause),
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
            Line(seat, text, true);
            if (live[seat] == null)
            {
                Line(1 - seat, text, false);
                return;
            }
            live[seat].messages.Add(new AiChatMessage { senderIndex = match.Humans[seat], text = text });
            if (!typing[seat]) runner.StartCoroutine(Reply(seat, match.Version));
        }

        private IEnumerator Reply(int seat, int version)
        {
            typing[seat] = true;
            AiConversation chat = live[seat];
            do
            {
                int started = time();
                var history = chat.messages.ToArray();
                // Allow small bursts of texts to arrive before asking for a single reply.
                int quiet = history.Length == 0 ? random.Next(500, 1400) : random.Next(270, 510);
                while (match.Version == version && unchecked(time() - started) < quiet) yield return null;
                if (match.Version != version) yield break;
                if (chat.messages.Count != history.Length) continue;
                if (unchecked(match.Deadline - time()) < 950) break;
                string answer = null;
                yield return ai.Reply(chat.b, chat.a, history, memory.ToArray(), result => answer = result,
                    unchecked(match.Deadline - time()) / 1000f);

                if (match.Version != version) yield break;
                if (string.IsNullOrWhiteSpace(answer)) break;

                if (chat.messages.Count != history.Length) continue;
                string previous = history.LastOrDefault()?.text ?? "";
                int read = quiet + random.Next(240, 680) + Math.Min(previous.Length * 19, 1700);
                int total = (int)(1000 * SpeedEatingAI.TypingSeconds(answer, previous));
                int finish = Math.Min(unchecked(match.Deadline - started) - 120,
                    Math.Max(total, Math.Max(read, unchecked(time() - started)) + 690));
                int pulse = read;
                while (match.Version == version && unchecked(time() - started) < finish)
                {
                    if (chat.messages.Count != history.Length) break;
                    int elapsed = unchecked(time() - started);
                    if (!paused && elapsed >= pulse)
                    {
                        indicate?.Invoke(seat, version, true);
                        pulse = elapsed + 1650;
                    }
                    yield return null;
                }
                if (match.Version != version || unchecked(time() - match.Deadline) >= 0) yield break;

                // A new message, including one racing an opener, supersedes the pending draft.
                indicate?.Invoke(seat, version, false);
                if (chat.messages.Count != history.Length) continue;
                chat.messages.Add(new AiChatMessage { senderIndex = chat.b, text = answer });
                Line(seat, answer, false);
                break;
            } while (true);
            typing[seat] = false;
        }

        private void Remember(AiConversation conversation)
        {
            if (conversation == null) return;
            memory.Add(conversation);
            if (memory.Count > 60) memory.RemoveAt(0);
        }
    }
}
