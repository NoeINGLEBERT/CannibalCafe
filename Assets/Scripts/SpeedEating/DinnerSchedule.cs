using System;
using System.Collections.Generic;

namespace CannibalCafe.SpeedEating
{
    // One playable time slot. AI-only pairs can be simulated independently.
    public sealed class DinnerCycle
    {
        public readonly int[] Partners = new int[2];
        public readonly List<(int a, int b)> Background = new List<(int, int)>();
    }

    public static class DinnerSchedule
    {
        // With at most six characters there are only six unordered one-factorizations
        // of K6. Try every order of each one, sampling uniformly among equal scores.
        public static DinnerCycle[] Build(int[] people, int[,] preferences, Random random)
        {
            if (people.Length < 2 || people.Length > 6)
                throw new ArgumentOutOfRangeException(nameof(people));

            int count = people.Length + people.Length % 2;
            var used = new bool[count, count];
            var rounds = new int[count - 1][];
            var order = new int[count - 1];
            for (int i = 0; i < rounds.Length; i++)
            {
                rounds[i] = new int[count];
                order[i] = i;
            }

            int best = int.MinValue, ties = 0;
            DinnerCycle[] result = null;
            Pair(0, 0);
            return result;

            // Seats 0 and 1 are human. A final dummy for an odd table is never shown.
            void Pair(int row, int mask)
            {
                if (row == rounds.Length)
                {
                    Permute(0);
                    return;
                }
                int left = 0;
                while (left < count && (mask & (1 << left)) != 0) left++;
                if (left == count)
                {
                    Pair(row + 1, 0);
                    return;
                }
                for (int right = left + 1; right < count; right++)
                {
                    // Canonical row order before permutation avoids counting a table twice.
                    if (left == 0 && right != row + 1) continue;
                    if ((mask & (1 << right)) != 0 || used[left, right]) continue;
                    used[left, right] = true;
                    rounds[row][left] = right;
                    rounds[row][right] = left;
                    Pair(row, mask | (1 << left) | (1 << right));
                    used[left, right] = false;
                }
            }

            void Permute(int start)
            {
                if (start == order.Length)
                {
                    Score();
                    return;
                }
                for (int i = start; i < order.Length; i++)
                {
                    Swap(i, start);
                    Permute(start + 1);
                    Swap(i, start);
                }
            }

            void Swap(int i, int j)
            {
                int t = order[i];
                order[i] = order[j];
                order[j] = t;
            }

            void Score()
            {
                // Place the two byes together, on the same side of the human date.
                // Compress those two rows without dropping their background pairs.
                int bye = -1, score = 0;
                for (int i = 0; i < order.Length; i++)
                {
                    int[] row = rounds[order[i]];
                    bool waiting = row[0] == people.Length || row[1] == people.Length;
                    if (waiting && bye >= 0 && i != bye + 1) return;
                    int slot = i - (bye >= 0 ? 1 : 0);
                    if (waiting && bye < 0) bye = i;
                    for (int seat = 0; seat < 2; seat++)
                        if (row[seat] < people.Length)
                            score -= slot * preferences[seat, people[row[seat]]];
                }
                if (score < best) return;
                if (score > best) { best = score; ties = 0; }
                if (random.Next(++ties) != 0) return;

                result = new DinnerCycle[people.Length - 1];
                for (int i = 0; i < order.Length; i++)
                {
                    int[] row = rounds[order[i]];
                    int slot = bye >= 0 && i > bye ? i - 1 : i;
                    var cycle = result[slot] ?? (result[slot] = new DinnerCycle());
                    for (int seat = 0; seat < 2; seat++)
                        if (row[seat] < people.Length)
                            cycle.Partners[seat] = people[row[seat]];
                    for (int a = 2; a < people.Length; a++)
                        if (a < row[a] && row[a] < people.Length)
                            cycle.Background.Add((people[a], people[row[a]]));
                }
            }
        }
    }
}
