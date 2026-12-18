using System;
using System.Collections.Generic;
using System.Globalization;

namespace CannibalCafe.SpeedEating
{
    // Character habits survive the next round. The clock gets a fresh reading,
    // hesitation and typing pattern for every actual string returned by Mater-IA.
    internal sealed class ConversationRhythm
    {
        readonly Random dice;
        readonly int keyMs;
        readonly double hesitation, interrupt;

        internal ConversationRhythm(string style, Random random)
        {
            dice = random;
            int bias = style switch
            {
                "Overuse abreviations" or "Frequent misspelling" => -21,
                "Overly formal" => 22,
                _ => 0
            };
            keyMs = dice.Next(160, 207) + bias;
            hesitation = .14 + dice.NextDouble() * .28 + bias * .003;
            interrupt = .35 + dice.NextDouble() * .46 - bias * .004;
        }

        // The relay answers the last line. After two people hit Send together
        // the human's new message is still unanswered. Swap the pair only in
        // this request, without rewriting the transcript or its authors.
        internal static AiChatMessage[] DraftContext(List<AiChatMessage> log, int speaker)
        {
            var copy = log.ToArray();
            int last = copy.Length - 1;
            if (last > 0 && copy[last].senderIndex == speaker && copy[last - 1].senderIndex != speaker)
                (copy[last - 1], copy[last]) = (copy[last], copy[last - 1]);
            return copy;
        }

        static int Length(string text) => new StringInfo(text ?? "").LengthInTextElements;
        internal static int WaitBeforeOpening(Random dice) => dice.Next(3600, 7251);

        // A quick burst reads as a unit. Occasionally spend a little time
        // thinking or looking at a card before the first typing indication.
        internal int Read(IReadOnlyList<AiChatMessage> messages, int sender)
        {
            if (messages.Count == 0) return WaitBeforeOpening(dice);
            int length = 0;
            for (int i = messages.Count - 1; i >= 0 && messages[i].senderIndex == sender && length < 180; i--)
                length += Length(messages[i].text);
            int think = dice.NextDouble() < hesitation ? dice.Next(950, 3150) : 0;
            return dice.Next(390, 975) + Math.Min(4900, length * dice.Next(21, 41)) + think;
        }

        internal int WaitForWriter() => dice.NextDouble() < interrupt ? 0 : dice.Next(750, 2801);

        // Only a nearly finished answer can cross one incoming message. An
        // opening or optional follow-up must never eclipse a fresh question.
        internal int OverlapWindow() => dice.NextDouble() < interrupt ? dice.Next(1050, 2851) : 0;

        internal readonly struct DraftTime
        {
            internal readonly int Duration, PauseAt, PauseMs;
            internal DraftTime(int typing, int cut, int pause)
            {
                Duration = typing + pause;
                PauseAt = cut;
                PauseMs = pause;
            }

            internal bool Writing(int elapsed) =>
                elapsed >= 0 && elapsed < Duration && (elapsed < PauseAt || elapsed >= PauseAt + PauseMs);

            internal bool CanCross(int elapsed, int window) =>
                window > 0 && elapsed * 3 >= Duration * 2 && elapsed + window >= Duration && Writing(elapsed);
        }

        internal DraftTime Compose(string text, bool followUp)
        {
            int length = Length(text);
            // Jitter for individual turns and short corrections. No fixed cap
            // that would let a paragraph arrive as fast as a few words.
            int speed = keyMs + dice.Next(-21, 22);
            int typing = Math.Max(1050, dice.Next(285, 691) + length * speed);
            if (followUp) typing = Math.Max(980, typing * 9 / 10);
            if (length > 9 && dice.NextDouble() < .43) typing += dice.Next(240, 881);
            if (typing < 2750 || dice.NextDouble() >= Math.Min(.82, hesitation + length * .005))
                return new DraftTime(typing, 0, 0);
            int cut = dice.Next(typing * 3 / 10, typing * 7 / 10);
            return new DraftTime(typing, cut, dice.Next(690, 2231));
        }

        // Every word in both bubbles comes from the same model invocation.
        internal static int Count(DatingCharacter actor, AiChatMessage[] history, int seconds, double roll)
        {
            if (history.Length == 0 || seconds < 18 || history.Length == 1 &&
                ConversationMemory.IsHello(history[0].text)) return 1;
            int id = actor.Profile.index;
            int last = Array.FindLastIndex(history, m => m.senderIndex == id);
            if (last > 0 && history[last - 1].senderIndex == id) return 1;
            double chance = actor.Primary switch
            {
                "Overly formal" => .21,
                "No punctuation" or "Overuse abreviations" or "Repeating punctuation" => .51,
                _ => .36
            };
            return roll < chance ? 2 : 1;
        }
    }
}
