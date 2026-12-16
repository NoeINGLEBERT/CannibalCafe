using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;

namespace CannibalCafe.SpeedEating
{
    // One playable detail per interest, a way to ask about it and a possible
    // answer. Only the detail appears on the public card.
    internal sealed class ConversationTopic
    {
        internal readonly string Interest, Detail, Question, Answer;
        static Dictionary<string, ConversationTopic> catalog;
        static readonly HashSet<string> Common = new(StringComparer.OrdinalIgnoreCase)
        {
            "that", "this", "from", "when", "with", "what", "about", "after", "where", "into", "your",
            "before", "which", "time", "took", "first", "last", "only", "still", "every", "ever", "there",
            "have", "like", "just", "want", "than", "over", "doing", "never", "back", "other", "could"
        };

        ConversationTopic(string[] columns)
        {
            Interest = columns[0];
            Detail = columns[1];
            Question = columns[2];
            Answer = columns[3];
        }

        internal static ConversationTopic Find(string interest)
        {
            if (catalog == null)
            {
                var asset = Resources.Load<TextAsset>("ConversationTopics");
                var rows = new Dictionary<string, ConversationTopic>(StringComparer.OrdinalIgnoreCase);
                foreach (string row in asset.text.Split('\n'))
                {
                    if (string.IsNullOrWhiteSpace(row)) continue;
                    var columns = row.Trim().Split('|');
                    if (columns.Length != 4 || columns.Any(string.IsNullOrWhiteSpace))
                        throw new InvalidOperationException("Incomplete conversation topic: " + columns[0]);
                    rows.Add(columns[0], new ConversationTopic(columns));
                }
                catalog = rows;
            }
            return catalog.TryGetValue(interest, out var topic) ? topic : null;
        }

        internal bool Mentions(string text)
        {
            foreach (System.Text.RegularExpressions.Match word in Regex.Matches(Detail + " " + Interest, @"[A-Za-z]{4,}"))
            {
                if (Common.Contains(word.Value)) continue;
                if (Regex.IsMatch(text, @"\b" + word.Value.TrimEnd('s') + @"s?\b", RegexOptions.IgnoreCase))
                    return true;
            }
            return false;
        }
    }
}
