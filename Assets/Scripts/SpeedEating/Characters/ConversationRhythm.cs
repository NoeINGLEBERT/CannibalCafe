using System;

namespace CannibalCafe.SpeedEating
{
    // Decide how many bubbles to request. Every word in each bubble
    // comes from the same model invocation, including the follow-up.
    internal static class ConversationRhythm
    {
        internal static int WaitBeforeOpening(Random dice) => dice.Next(3300, 6851);

        internal static int Count(DatingCharacter actor, AiChatMessage[] history, int seconds, double roll)
        {
            if (history.Length == 0 || seconds < 12 || history.Length == 1 &&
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
