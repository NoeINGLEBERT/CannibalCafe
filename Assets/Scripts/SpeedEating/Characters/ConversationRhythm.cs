using System;
using System.Linq;
using System.Text.RegularExpressions;

namespace CannibalCafe.SpeedEating
{
    // One inference may contain two thoughts. Send them independently so
    // someone can answer the first one before the second has even been typed.
    internal static class ConversationRhythm
    {
        static readonly Regex Ending = new(@"(?:[:;][-']?[)DPp]|\p{So}[\uFE0F]?|[\uD83C-\uD83E][\uDC00-\uDFFF][\uFE0F]?)$");
        static readonly Regex Break = new(@"(?<=[.!?…])\s+|\s+[—–]\s+|,\s+(?=(?:but|and|so|then|though|you|what|how)\b)",
            RegexOptions.IgnoreCase);
        static readonly Regex Abbreviation = new(@"(?:\b(?:mr|ms|mrs|dr|prof|st|jr|sr|e\.g|i\.e|etc)|\b[A-Z])\.$",
            RegexOptions.IgnoreCase);

        internal static int WaitBeforeOpening(Random dice) => dice.Next(3300, 6851);

        internal static string[] Split(string text)
        {
            if (text.Length < 10 || text.IndexOfAny(new[] { '“', '”', '"', '(', ')', '[', ']' }) >= 0 ||
                text.Contains("://") || text.Contains("www.")) return null;
            foreach (System.Text.RegularExpressions.Match cut in Break.Matches(text).Cast<System.Text.RegularExpressions.Match>().OrderBy(c => Math.Abs(text.Length / 2 - c.Index)))
            {
                string a = text.Substring(0, cut.Index).Trim();
                string b = text.Substring(cut.Index + cut.Length).Trim();
                if (a.Length < 3 || b.Length < 3 || Abbreviation.IsMatch(a) ||
                    !Regex.IsMatch(a, @"\p{L}{2}") || !Regex.IsMatch(b, @"\p{L}{2}")) continue;
                return new[] { a, b };
            }
            return null;
        }

        static string AskBack(string message, string answer, DatingCharacter actor)
        {
            if (answer.Contains('?') || answer.Contains('“') || answer.Length > 75 ||
                Regex.IsMatch(answer, @"^(?:what|who|why|which|how|where|when|are|can|did|do|is|would|will|have|could|wanna|any)\b", RegexOptions.IgnoreCase))
                return null;
            bool Asked(string words) => Regex.IsMatch(message, @"\b(?:" + words + @")\b", RegexOptions.IgnoreCase);
            bool bold = LocalDialogue.Bold(actor);
            if (Asked("songs?|bands?|albums?|music|playlist|tracks?")) return bold
                ? "Your turn. What song gets you dancing?" : "What's on your walk home playlist?";
            if (Asked("coffee|drinks|meet up|tomorrow") && !Asked("no|never|can't") &&
                !Regex.IsMatch(answer, @"\b(no|can't|busy|sorry|never)\b", RegexOptions.IgnoreCase))
                return bold ? "I get to pick the place, right?" : "Do you have a favourite spot?";
            if (Asked("weekends?|hobbies|hobby|free time|days? off|after work"))
                return bold ? "What could you teach me in a day?" : "How do you spend a free Sunday?";
            if (Asked("pets?|cats?|dogs?")) return "Did you grow up with pets?";
            if (Asked("job|do for a living|occupation|career")) return "Did you end up in the job you wanted as a kid?";
            if (Asked("dessert|favorite food|favourite food|cook")) return "What's your signature dish?";
            if (Asked("trip|vacation|travel|holiday")) return "Where would you go back to in a heartbeat?";
            if (Asked("dating|date|looking for")) return bold ? "Think we'd last past dessert?" : "What about you?";
            return null;
        }

        internal static string[] Compose(DatingCharacter actor, string raw, AiChatMessage[] history, int seconds,
            double chance, int turn, int reunion = 0)
        {
            int id = actor.Profile.index;
            int last = Array.FindLastIndex(history, m => m.senderIndex == id);
            string Style(string text, int offset, string preceding = null)
            {
                string prior = preceding ?? (last < 0 ? "" : history[last].text);
                string ending = Ending.Match(prior).Value;
                string result = TextingVoice.Apply(actor, text, turn + 3 + offset + reunion, turn == 0 && offset == 0,
                    offset > 0 || ending.Length > 0);
                if (ending.Length != 0 && result.EndsWith(ending, StringComparison.Ordinal) && result.Length > ending.Length)
                    result = result.Substring(0, result.Length - ending.Length).TrimEnd();
                return result;
            }
            double splitChance = actor.Primary switch
            {
                "Overly formal" => .24,
                "No punctuation" or "Overuse abreviations" or "Repeating punctuation" => .65,
                _ => .49
            };
            bool justDoubled = last > 0 && history[last - 1].senderIndex == id;
            if (history.Length > 0 && seconds >= 12 && !justDoubled && chance < splitChance)
            {
                var parts = Split(raw);
                if (parts == null)
                {
                    string more = AskBack(history.Last().text, raw, actor);
                    if (more != null) parts = new[] { raw, more };
                }
                if (parts != null)
                {
                    string first = Style(parts[0], 0);
                    string second = Style(parts[1], 1, first);
                    if (first.Length > 0 && second.Length > 0 && first.Length <= 280 && second.Length <= 280 &&
                        ConversationMemory.Normal(first) != ConversationMemory.Normal(second) &&
                        !ConversationMemory.Repeated(second, id, history, Array.Empty<AiConversation>()))
                        return new[] { first, second };
                }
            }

            string single = Style(raw, 0);
            return new[] { string.IsNullOrWhiteSpace(single) || single.Length > 280 ? raw : single };
        }
    }
}
