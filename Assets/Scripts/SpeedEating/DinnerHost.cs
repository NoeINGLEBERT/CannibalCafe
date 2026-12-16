using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = System.Random;

namespace CannibalCafe.SpeedEating
{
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
    }

    internal enum Intent { Ready, Vote, Message, Order, Continue }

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
        private readonly Func<int> time;
        private readonly Action lockRoom;
        private readonly Action<int, SeatUpdate> publish;
        private readonly Action<int, int, string, bool> deliver;
        private int completed, seats;

        public Stage Phase => match.Phase;

        public DinnerHost(MonoBehaviour runner, OpenRouterChat relay, Func<int> time, Action lockRoom,
            Action<int, SeatUpdate> publish, Action<int, int, string, bool> deliver)
        {
            this.runner = runner;
            this.time = time;
            this.lockRoom = lockRoom;
            this.publish = publish;
            this.deliver = deliver;
            ai = new SpeedEatingAI(relay);
            match = new DinnerMatch(random);
        }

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
            if (version != match.Version || seat < 0 || seat >= seats) return;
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
                }
            }

            for (int i = 0; i < seats; i++)
            {
                var update = new SeatUpdate
                {
                    version = match.Version, phase = Phase, seat = i, deadline = match.Deadline,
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

            if (Phase == Stage.Chat)
            {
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
                foreach (var pair in match.Cycle.Background)
                    runner.StartCoroutine(ai.Simulate(pair.a, pair.b, memory.ToArray(), Remember));
            }
        }

        private void Speak(int seat, string text)
        {
            deliver(seat, match.Version, text, true);
            if (live[seat] == null)
            {
                deliver(1 - seat, match.Version, text, false);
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
                string answer = null;
                yield return ai.Reply(chat.b, chat.a, history, memory.ToArray(), result => answer = result,
                    unchecked(match.Deadline - started) / 1000f);

                if (match.Version != version) yield break;
                if (string.IsNullOrWhiteSpace(answer)) break;

                float seconds = SpeedEatingAI.TypingSeconds(answer, history.LastOrDefault()?.text ?? "");
                while (match.Version == version && unchecked(time() - started) < seconds * 1000)
                    yield return null;
                if (match.Version != version || unchecked(time() - match.Deadline) >= 0) yield break;

                // A new message, including one racing an opener, supersedes the pending draft.
                if (chat.messages.Count != history.Length) continue;
                chat.messages.Add(new AiChatMessage { senderIndex = chat.b, text = answer });
                deliver(seat, version, answer, false);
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
