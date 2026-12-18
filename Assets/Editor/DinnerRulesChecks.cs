using System;
using System.Collections.Generic;
using System.Linq;

namespace CannibalCafe.SpeedEating
{
    public static class DinnerRulesChecks
    {
        public static void Run()
        {
            for (int seed = 0; seed < 80; seed++)
            {
                for (int size = 2; size <= 6; size++) CheckPairings(size, seed);
                Play(seed, seed % 2 == 0);
            }
        }

        private static void CheckPairings(int size, int seed)
        {
            int[] people = { 5, 2, 4, 1, 0, 3 };
            var votes = new int[2, 6];
            if (size >= 3)
            {
                votes[0, 4] = 1;
                votes[0, 2] = -1;
            }
            var cycles = DinnerSchedule.Build(people.Take(size).ToArray(), votes, new Random(seed));
            Require(cycles.Length == size - 1);
            if (size >= 3)
                Require(cycles[0].Partners[0] == 4 && cycles[size - 2].Partners[0] == 2);

            var seen = new HashSet<(int, int)>();
            void Pair(int a, int b)
            {
                Require(a != b && people.Take(size).Contains(a) && people.Take(size).Contains(b));
                Require(seen.Add((Math.Min(a, b), Math.Max(a, b))));
            }
            foreach (var cycle in cycles)
            {
                int a = cycle.Partners[0], b = cycle.Partners[1];
                Require((a == 2) == (b == 5));
                Require(size == 3 || a != b);
                Pair(5, a);
                if (b != 5) Pair(2, b);
                foreach (var pair in cycle.Background) Pair(pair.a, pair.b);
            }
            Require(seen.Count == size * (size - 1) / 2);
        }

        private static void Play(int seed, bool draw)
        {
            int Kg(int id) => 50 + 10 * id;
            var match = new DinnerMatch(new Random(seed), Kg);
            int now = int.MaxValue - 20000; // exercise rollover of the Photon clock
            void Confirm()
            {
                Require(match.SetReady(0, true, now));
                Require(!match.SetReady(0, true, now));
                Require(match.SetReady(1, true, now));
            }
            void Date(int count)
            {
                for (int i = 0; i < count; i++)
                {
                    Require(DinnerMatch.IntroductionMs == 2600 && match.Phase == Stage.Reveal);
                    Require(!match.Tick(unchecked(now + DinnerMatch.IntroductionMs - 1)));
                    now = unchecked(now + DinnerMatch.IntroductionMs);
                    Require(match.Tick(now) && match.Phase == Stage.Chat);
                    match.Vote(0, 1);
                    match.Vote(1, -1);
                    Require(!match.Tick(unchecked(now + 89999)));
                    now = unchecked(now + 90000);
                    Require(match.Tick(now));
                }
                Require(match.Phase == Stage.Order);
            }
            void SkipBoth()
            {
                Require(match.Order(1, -1) && !match.Order(1, -1));
                Require(match.Order(0, -1) && match.Phase == Stage.Check);
                Confirm();
            }

            match.SetReady(0, true, now);
            Require(!match.Reserve(2, 6));
            match.SetReady(1, true, now);
            Require(!match.Reserve(1, 6) && !match.Reserve(2, 5));
            Require(match.Reserve(2, 6) && match.Humans[0] != match.Humans[1]);
            Require(!match.Ready.Any(r => r));
            Confirm();
            Date(5);
            Require(!match.Order(0, match.Humans[1]));
            SkipBoth();
            Require(match.Receipts.Count == 0 && match.Round == 2);
            Require(match.MeatDelta(0) == 0 && match.MeatDelta(1) == 0);
            Date(5);
            int npc = match.Choices(0).First(n => n != match.Humans[1]);
            Require(!match.Order(0, match.Humans[0]) && !match.Order(1, 17));
            Require(match.Order(0, npc) && !match.Order(0, -1) && match.Order(1, npc));
            Require(match.Receipts.Single().victims.Single() == npc);
            Require(match.MeatDelta(0) == Kg(npc) && match.MeatDelta(1) == Kg(npc));
            Require(match.Receipts.Single().round == 2 && !match.Choices(1).Contains(npc));
            Confirm();
            Date(4);
            Require(match.Cooldown.All(x => x));
            SkipBoth();
            Date(4);
            Require(!match.Order(0, npc));
            Require(match.Order(1, draw ? match.Humans[0] : -1));
            Require(match.MeatDelta(0) == Kg(npc) && match.MeatDelta(1) == Kg(npc));
            Require(match.Order(0, match.Humans[1]));
            Require(match.Receipts.Count == 2 && match.Cooldown[1] == draw);
            Confirm();
            Require(match.Phase == Stage.Victory && match.Winner == (draw ? -1 : match.Humans[0]));
            int first = Kg(match.Humans[0]), second = Kg(match.Humans[1]);
            Require(match.MeatDelta(0) == Kg(npc) + second - (draw ? first : 0));
            Require(match.MeatDelta(1) == Kg(npc) - second + (draw ? first : 0));
        }

        private static void Require(bool ok)
        {
            if (!ok) throw new InvalidOperationException("Speed Eating rule check failed.");
        }
    }
}
