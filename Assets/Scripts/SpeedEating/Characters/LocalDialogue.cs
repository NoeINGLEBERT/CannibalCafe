using System;
using System.Linq;
using System.Text.RegularExpressions;
using static CannibalCafe.SpeedEating.DatingCatalog;

namespace CannibalCafe.SpeedEating
{
    // Keep an offline table playable without showing a private subject or an HTTP error as a message.
    internal static class LocalDialogue
    {
        public static string[] Answers(DatingCharacter actor)
        {
            string Answer(int slot)
            {
                string subject = actor.Subjects[slot];
                var p = actor.Profile;
                if (slot == 2)
                {
                    // The database provides both a menu metaphor and its dating meaning.
                    string taste = subject.Split('(')[0].Trim().ToLowerInvariant();
                    return "I keep coming back for " + taste;
                }
                if (subject.Length == 0)
                    return p.prompts[slot] switch
                    {
                        "Two truths and a lie" => $"I'm {p.age}, I'm {p.trait.ToLowerInvariant()}, I never get hungry",
                        "My love language is" => "Saving you the last bite even when I'm starving",
                        "I have the same energy as" => $"A very {p.trait.ToLowerInvariant()} cat at dinner time",
                        _ => $"A {p.trait.ToLowerInvariant()} streak and a terrible habit of texting over dinner"
                    };
                if (subject.EndsWith(".", StringComparison.Ordinal))
                    return "I'd argue " + char.ToLowerInvariant(subject[0]) + subject.Substring(1).TrimEnd('.');
                return Pick(new[] { "My weakness? ", "Give me a whole evening of ", "Save me a spot for " })
                       + subject.ToLowerInvariant();
            }
            return Enumerable.Range(0, 3).Select(i => Style(actor, Answer(i))).ToArray();
        }

        public static string Reply(DatingCharacter actor, DatingProfile partner, AiChatMessage[] history,
            AiConversation[] memories)
        {
            var p = actor.Profile;
            if (history.Length == 0)
                return Style(actor, Pick(new[] { $"Hey {partner.name}, what's your order?",
                    $"A {partner.trait.ToLowerInvariant()} date? Lucky me", $"Hey {partner.name}, first impressions?" }));
            string last = history[history.Length - 1].text;
            foreach (var m in memories.Reverse())
            {
                string name = (m.a == p.index ? m.bName : m.aName).Split(' ')[0];
                if (!Regex.IsMatch(last, @"\b" + Regex.Escape(name) + @"\b", RegexOptions.IgnoreCase)) continue;
                var detail = m.messages.FirstOrDefault(turn => turn.senderIndex != p.index);
                if (detail != null) return Style(actor, $"{name} said \"{detail.text}\"");
            }
            if (Regex.IsMatch(last, @"\b(work|job|occupation)\b", RegexOptions.IgnoreCase))
                return Style(actor, $"My job? {p.occupation}. What gave me away?");
            if (Regex.IsMatch(last, @"\b(date|type|looking for)\b", RegexOptions.IgnoreCase))
                return p.answers[2];
            if (Regex.IsMatch(last, @"\b(hobbies|hobby|passion|enjoy|opinion|love)\b", RegexOptions.IgnoreCase))
                return p.answers[UnityEngine.Random.Range(0, 2)];
            if (Regex.IsMatch(last, @"\b(timer|time|seconds)\b", RegexOptions.IgnoreCase))
                return Style(actor, Pick(new[] { "Don't look at the clock", "Quick, one last question?" }));
            if (Regex.IsMatch(last, @"\b(hi|hello|hey|hiya)\b", RegexOptions.IgnoreCase))
                return Style(actor, Pick(new[] { $"Hey {partner.name}. Sweet or savoury?", "How's your night going?",
                    "You got here just in time", "Are you always this charming?" }));
            string[] replies = { "Now I'm curious. Go on?", "What would you pick for dessert?", "I'm still deciding",
                "I almost told you my order", "Just between us?", "I should probably keep that to myself" };
            int turn = history.Count(m => m.senderIndex == p.index);
            return Style(actor, replies[(turn + p.index) % replies.Length]);
        }

        public static string[] Date(DatingCharacter a, DatingCharacter b)
        {
            string dish = Pick(new[] { "lemon tart", "raspberry pie", "sour cherry sorbet", "chocolate cake" });
            return new[]
            {
                Style(a, $"Hey {b.Profile.name}, want to split a {dish}?"),
                Style(b, "Only if I get the first bite"),
                Style(a, "I was hoping you'd say that"),
                Style(b, "You're on the menu next time")
            };
        }

        static string Style(DatingCharacter actor, string text)
        {
            if (UnityEngine.Random.value < .25f)
                text += actor.Secondary switch
                {
                    "Repeats words for emphasis or by accident" => " trust me, trust me",
                    "Puts ordinary words in quotation marks" => " between \"friends\"",
                    "Adds hashtags to end messages" => " #dinner",
                    "Incorporates laughter into messages" => " haha",
                    "Uses rhetorical questions" => ", who wouldn't?",
                    "Adds side comments in parentheses" => " (just saying)",
                    "Uses hyperbole and exaggerations" => ", a million times over",
                    "Uses negations and oppositions" => ", not that I'd admit it",
                    "Uses metaphors and figurative expressions" => " - food for thought",
                    "Uses understatement" => ", more or less",
                    _ => ""
                };
            return actor.Primary switch
            {
                "Lowercase only" => text.ToLowerInvariant(),
                "Overuse capitalisation" => text.ToUpperInvariant(),
                "No punctuation" => Regex.Replace(text, @"\p{P}", ""),
                "Repeating punctuation" => text.TrimEnd('?', '!') + (text.EndsWith("?") ? "???" : "!!!"),
                "Letter repetition" => "Sooo " + text,
                "Overuse abreviations" => "tbh " + text.Replace("you", "u") + " imo",
                "Overuse emojis" => text + " 😋😉",
                "Phonetic spelling" => "Ya kno, " + text.Replace("you", "u"),
                "Text faces instead of emojis" => text + " ;)",
                "Overuse internet slang" => "ngl " + text + " lol",
                "Overly formal" => "If I may, " + text + ".",
                "Frequent misspelling" => "Honeslty " + text.Replace("the", "teh"),
                _ => text
            };
        }
    }
}
