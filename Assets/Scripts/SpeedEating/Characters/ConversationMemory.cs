using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace CannibalCafe.SpeedEating
{
    internal static class ConversationMemory
    {
        static readonly Regex Greeting = new(@"^(?:hi+|he+y+|hello+|yo|hiya|sup|good evening)(?: there| again)?(?:\W|_)*$",
            RegexOptions.IgnoreCase);
        static readonly Regex CheckingIn = new(@"^(?:(?:hi|hey|hello|yo)[,\s!]+)?(?:how(?:'s| is) it going|how are (?:you|u)|how (?:r|are) u|how have you been|what(?:'s| is) up|how are things)\W*$",
            RegexOptions.IgnoreCase);
        static readonly Regex SmallTalk = new(@"^(?:thanks?|thx|cool|nice|ok(?:ay)?|good|sure|bye|night|fine|yes|no|yeah|haha+|lol|same|you too|see you|how are you|how was your day|and you|me too|great|not much|what about you)(?:\W|_)*$",
            RegexOptions.IgnoreCase);
        static readonly Regex RecallQuestion = new(@"^(?:(?:hey|hi)[, ]+)?(?:(?:do |did |you |u |still )*remember (?:me|us|our (?:date|chat|conversation))|remember me from last time|what (?:do you remember about me|did (?:i (?:say|tell you)|we talk about))(?: last time)?|we meet again|back again|round (?:two|2))\W*$",
            RegexOptions.IgnoreCase);
        static readonly Regex Personal = new(@"\b(?:my|mine|i(?:'m|’m| am| have| play| left| love| work| live| lost| miss| want| keep| hate| once| went)|we could|we should|let's)\b",
            RegexOptions.IgnoreCase);

        internal static bool IsHello(string text) => Greeting.IsMatch(text.Trim());
        internal static bool IsCheckIn(string text) => CheckingIn.IsMatch(text.Trim());
        internal static bool AsksAboutUs(string text) => RecallQuestion.IsMatch(text.Trim());
        internal static bool Pair(AiConversation m, int a, int b) =>
            (m.a == a && m.b == b) || (m.a == b && m.b == a);

        internal static string Normal(string text) => Regex.Replace(text.ToLowerInvariant(), @"[^\p{L}\d]+", " ").Trim();

        static int Value(string text)
        {
            if (text.Length < 4 || IsHello(text) || IsCheckIn(text) || SmallTalk.IsMatch(text) || AsksAboutUs(text) ||
                text.Contains('“') || !Regex.IsMatch(text, @"\p{L}{3}")) return 0;
            int score = 1 + Math.Min(6, text.Length / 9);
            if (Personal.IsMatch(text)) score += 12;
            if (Regex.IsMatch(text, @"\b\d+[a-z]*\b|\b[A-Z][a-z]+ [A-Z][a-z]+\b")) score += 3;
            if (text.EndsWith("?")) score -= 2;
            if (text.Length > 90) score -= 3;
            return Math.Max(1, score);
        }

        static readonly Regex SearchTerm = new(@"\b\p{L}{4,}\b");
        static readonly HashSet<string> Ignore = new(StringComparer.OrdinalIgnoreCase)
        {
            "what", "about", "when", "where", "what's", "which", "tell", "your", "said", "told",
            "remember", "recall", "last", "time", "have", "that", "were", "does", "just", "earlier"
        };

        // Preserve the opening and a concrete remark from each writer even
        // after many short texts. Return them in chronological order.
        internal static IEnumerable<AiChatMessage> Excerpts(AiConversation date, string request = null)
        {
            var rows = date.messages;
            if (rows.Count <= 6) return rows;
            var keep = new HashSet<int> { 0 };
            foreach (int id in new[] { date.a, date.b })
            {
                int best = -1, score = 0;
                for (int i = 0; i < rows.Count; i++)
                {
                    if (rows[i].senderIndex != id) continue;
                    int rank = Value(rows[i].text);
                    if (rank > score) { best = i; score = rank; }
                }
                if (best >= 0) keep.Add(best);
            }
            // A question can refer to an older, less prominent detail. Keep
            // that line and its immediate answer in the same six-line budget.
            if (!string.IsNullOrWhiteSpace(request))
            {
                var words = new HashSet<string>(SearchTerm.Matches(request).Cast<System.Text.RegularExpressions.Match>()
                    .Select(m => m.Value).Where(w => !Ignore.Contains(w)), StringComparer.OrdinalIgnoreCase);
                int hits = 0, at = -1;
                for (int i = rows.Count - 1; i >= 0 && words.Count != 0; i--)
                {
                    int score = SearchTerm.Matches(rows[i].text).Cast<System.Text.RegularExpressions.Match>()
                        .Select(m => m.Value).Distinct(StringComparer.OrdinalIgnoreCase).Count(words.Contains);
                    if (score > hits) { hits = score; at = i; }
                }
                if (at >= 0)
                {
                    keep.Add(at);
                    if (at + 1 < rows.Count) keep.Add(at + 1);
                }
            }
            for (int i = rows.Count - 1; keep.Count < 6; --i) keep.Add(i);
            return keep.OrderBy(i => i).Select(i => rows[i]);
        }

        internal static bool Repeated(string text, int speaker, IEnumerable<AiChatMessage> history,
            IEnumerable<AiConversation> dates)
        {
            string key = Normal(text);
            if (key.Length < 4) return false;
            return history.Concat(dates.SelectMany(m => m.messages))
                .Any(m => m.senderIndex == speaker && Normal(m.text) == key);
        }
    }
}
