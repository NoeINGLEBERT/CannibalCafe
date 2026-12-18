using System;
using System.Collections.Generic;
using System.Linq;

namespace CannibalCafe.SpeedEating
{
    public enum Stage { Lobby, Reservation, Reveal, Chat, Order, Check, Victory }

    [Serializable]
    public sealed class Receipt
    {
        public int round;
        public int[] victims;
    }

    // Only the master client mutates a match. Profile IDs are stable, including after elimination.
    public sealed class DinnerMatch
    {
        public const int Population = 6;
        // Presentation and conversation have separate deadlines on the host clock.
        public const int IntroductionMs = 2600;
        public const int ChatSeconds = 90;
        public const int Skip = -1;
        private const int Pending = -2;
        private readonly Random random;
        private readonly Func<int, int> kilos;
        private readonly int[] meat = new int[2];
        private readonly int[] orders = { Pending, Pending };
        private readonly int[,] preferences = new int[2, Population];
        private readonly List<int> alive = Enumerable.Range(0, Population).ToList();
        private DinnerCycle[] schedule;
        private int cycleIndex;

        public readonly List<Receipt> Receipts = new List<Receipt>();
        public readonly bool[] Cooldown = { true, true };
        public readonly bool[] Ready = new bool[2];
        public int[] Humans { get; private set; }
        public int Winner { get; private set; } = -1;
        public Stage Phase { get; private set; }
        public int Version { get; private set; }
        public int Round { get; private set; }
        public int Deadline { get; private set; }
        public DinnerCycle Cycle => schedule[cycleIndex];

        public DinnerMatch(Random random, Func<int, int> kilos)
        {
            this.random = random;
            this.kilos = kilos;
        }

        public int MeatDelta(int seat) => meat[seat];

        public bool SetReady(int seat, bool value, int now)
        {
            if (Phase == Stage.Lobby)
            {
                Ready[seat] = value;
                return true;
            }
            if ((Phase != Stage.Reservation && Phase != Stage.Check) || !value || Ready[seat])
                return false;

            Ready[seat] = true;
            if (Ready[0] && Ready[1])
            {
                if (Phase == Stage.Check && Humans.Count(alive.Contains) <= 1)
                {
                    Winner = Humans.Where(alive.Contains).DefaultIfEmpty(-1).Single();
                    Enter(Stage.Victory);
                }
                else StartRound(now);
            }
            return true;
        }

        public bool Reserve(int players, int completed)
        {
            if (Phase != Stage.Lobby || players != 2 || completed != Population || !Ready[0] || !Ready[1])
                return false;
            int first = random.Next(Population), second = random.Next(Population - 1);
            Humans = new[] { first, second >= first ? second + 1 : second };
            Enter(Stage.Reservation);
            return true;
        }

        private void StartRound(int now)
        {
            ++Round;
            cycleIndex = 0;
            schedule = DinnerSchedule.Build(Humans.Concat(alive.Except(Humans)).ToArray(), preferences, random);
            Array.Clear(preferences, 0, preferences.Length);
            Enter(Stage.Reveal, unchecked(now + IntroductionMs));
        }

        public bool Tick(int now)
        {
            if ((Phase != Stage.Chat && Phase != Stage.Reveal) || unchecked(now - Deadline) < 0)
                return false;
            if (Phase == Stage.Reveal)
                Enter(Stage.Chat, unchecked(now + ChatSeconds * 1000));
            else if (++cycleIndex < schedule.Length)
                Enter(Stage.Reveal, unchecked(now + IntroductionMs));
            else
                Enter(Stage.Order);
            return true;
        }

        public void Vote(int seat, int value)
        {
            if (Phase == Stage.Chat && value >= -1 && value <= 1)
                preferences[seat, Cycle.Partners[seat]] = value;
        }

        public int[] Choices(int seat) => alive.Where(i => i != Humans[seat]).ToArray();

        internal int CurrentVote(int seat) => Phase == Stage.Chat ? preferences[seat, Cycle.Partners[seat]] : 0;
        internal bool HasOrdered(int seat) => Phase == Stage.Order && orders[seat] != Pending;

        public bool Order(int seat, int target)
        {
            if (Phase != Stage.Order || orders[seat] != Pending) return false;
            if (target != Skip && (Cooldown[seat] || target == Humans[seat] || !alive.Contains(target)))
                return false;
            orders[seat] = target;
            if (orders.Contains(Pending)) return true;

            // Both choices refer to the same roster, regardless of arrival order.
            int[] victims = orders.Where(i => i != Skip).Distinct().ToArray();
            if (victims.Length > 0)
            {
                Receipts.Add(new Receipt { round = Round, victims = victims });
                alive.RemoveAll(victims.Contains);
            }
            for (int i = 0; i < orders.Length; i++)
            {
                // A shared order is one line on the bill, but each diner ordered it.
                // Settle all credits and debts together, even on a mutual elimination.
                if (orders[i] != Skip) meat[i] += kilos(orders[i]);
                if (victims.Contains(Humans[i])) meat[i] -= kilos(Humans[i]);
                Cooldown[i] = orders[i] != Skip;
                orders[i] = Pending;
            }
            Enter(Stage.Check);
            return true;
        }

        private void Enter(Stage next, int deadline = 0)
        {
            Phase = next;
            ++Version;
            Deadline = deadline;
            Array.Clear(Ready, 0, Ready.Length);
        }
    }
}
