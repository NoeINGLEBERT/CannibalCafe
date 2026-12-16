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
        static readonly Regex Pet = new(
            @"\bmy (cat|dog|pet|puppy|kitten|rabbit|bird|parrot)(?:'s name is|’s name is| is called| is named|'s called|’s called|,? called|,? named) ([\p{L}'-]+)\b",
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

        internal static string SpecificAnswer(int actor, int partner, string request,
            IEnumerable<AiChatMessage> current, IReadOnlyList<AiConversation> dates)
        {
            if (request.Length < 7 || !Regex.IsMatch(request, @"\b(name|named|called)\b", RegexOptions.IgnoreCase))
                return null;
            var question = Regex.Match(request, @"\bmy (cat|dog|pet|puppy|kitten|rabbit|bird|parrot)\b",
                RegexOptions.IgnoreCase);
            if (!question.Success || !Regex.IsMatch(request, @"\b(what|tell|remember|recall|know|forgot)\b",
                RegexOptions.IgnoreCase)) return null;
            string animal = question.Groups[1].Value.ToLowerInvariant();
            var candidates = dates?.Where(m => m != null && m.messages != null && Pair(m, actor, partner))
                .SelectMany(m => m.messages) ?? Enumerable.Empty<AiChatMessage>();
            foreach (var line in candidates.Concat(current).Reverse().Where(m => m.senderIndex == partner && m.text != request))
            {
                var pet = Pet.Match(line.text);
                if (pet.Success && (animal == "pet" || pet.Groups[1].Value.ToLowerInvariant() == animal))
                    return pet.Groups[2].Value + ". Hard to forget a name like that";
            }
            return null;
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

        internal static string Excerpt(string text, int limit = 54)
        {
            text = Regex.Replace(text, @"\s+", " ").Trim();
            if (text.Length <= limit) return text;
            int cut = text.LastIndexOf(' ', limit - 1);
            if (cut < limit / 2) cut = char.IsHighSurrogate(text[limit - 2]) ? limit - 2 : limit - 1;
            return text.Substring(0, cut) + "…";
        }

        // Use the writer's exact words for the subject. Avoid assigning an
        // invented name, destination, job or pet when the sentence is ambiguous.
        static IEnumerable<string> FollowUps(string text, bool asked, int speaker, string said)
        {
            text = Regex.Replace(text.Trim(), @"^(?:hi|hey|hello)[,! ]+", "", RegexOptions.IgnoreCase);
            int variant = speaker % 4;
            System.Text.RegularExpressions.Match match = Regex.Match(text,
                @"^I (?:lost|left|forgot) (?:my |a |an |the )?([\p{L}'-]+(?: [\p{L}'-]+){0,3}?)(?: (?:at|in|on|by|near|when|somewhere|yesterday)\b|[.!?]|$)",
                RegexOptions.IgnoreCase);
            if (match.Success)
            {
                string item = match.Groups[1].Value;
                // Do not turn a bereavement, job loss or an abstract phrase
                // into a question about lost property.
                if (Regex.IsMatch(item, @"\b(mum|mom|mother|dad|father|brother|sister|friend|wife|husband|partner|baby|child|son|daughter|family|someone|cat|dog|pet|job|work|life|hope|patience|temper|mind|interest|touch|faith|way|heart|sleep|game|bet|match)\b",
                    RegexOptions.IgnoreCase)) yield break;
                if (asked && said.Contains(Normal(item)))
                    yield return $"That {item} stuck in my head. What made it special?";
                if (asked) yield return $"You were looking for your {item}. Did it turn up?";
                yield return variant switch
                {
                    0 => $"Any luck finding your {item}?",
                    1 => $"Did you ever find your {item}?",
                    2 => $"I'm still hoping someone handed in your {item}",
                    _ => $"Tell me there's good news about your missing {item}"
                };
            }
            match = Pet.Match(text);
            if (match.Success)
            {
                string pet = match.Groups[1].Value, name = match.Groups[2].Value;
                if (asked && said.Contains(Normal(name)))
                    yield return $"I even remembered {name}'s name. How could I forget you?";
                if (asked) yield return $"You told me about {name}, your {pet}. Got a photo?";
                yield return variant switch
                {
                    0 => $"I forgot to ask how you picked the name {name}",
                    1 => $"How's {name}, your {pet}?",
                    2 => $"I still want to see a photo of {name}",
                    _ => $"Is {name} the kind of {pet} who'd approve of me?"
                };
            }
            match = Regex.Match(text, @"^I (?:play|practise|practice) (?:the )?([\p{L}'-]+(?: [\p{L}'-]+){0,2}?)(?: (?:on|at|with|for|in|every|after|when)\b|[.!?]|$)",
                RegexOptions.IgnoreCase);
            if (match.Success)
            {
                string activity = match.Groups[1].Value;
                if (asked && said.Contains(Normal(activity))) yield return $"Yes. You're my {activity} date";
                if (asked) yield return $"You're the one who plays {activity}. Did I get that right?";
                yield return variant % 2 == 0 ? $"What got you into {activity} in the first place?"
                    : $"How long have you been playing {activity}?";
            }
            match = Regex.Match(text, @"^I (?:really )?(love|miss) ([\p{L}'-]+(?: [\p{L}'-]+){0,4})(?:[.!]|$)", RegexOptions.IgnoreCase);
            if (match.Success)
            {
                string verb = match.Groups[1].Value, subject = match.Groups[2].Value;
                if (asked) yield return $"You said you {verb} {subject}. That stayed with me";
                yield return $"What do you {verb} most about {subject}?";
            }
        }

        // Only this pair's actual, delivered lines may trigger a callback.
        // Prefer a specific remark over a greeting or a final "see you".
        internal static string ReturnTo(DatingCharacter actor, DatingProfile partner, AiConversation[] dates,
            bool asked, AiChatMessage[] history)
        {
            int speaker = actor.Profile.index;
            var shared = dates.Where(m => Pair(m, speaker, partner.index)).Reverse().ToArray();
            if (shared.Length == 0) return null;
            var previous = shared.SelectMany(m => m.messages).Concat(history).ToArray();
            string said = Normal(string.Join(" ", history.Where(m => m.senderIndex == speaker).Select(m => m.text)));
            var options = new List<string>();
            foreach (var date in shared)
            {
                var best = date.messages.Where(m => Value(m.text) > 0)
                    .OrderByDescending(m => m.senderIndex == partner.index).ThenByDescending(m => Value(m.text));
                foreach (var row in best)
                {
                    string fact = Excerpt(row.text);
                    bool theirs = row.senderIndex == partner.index;
                    if (theirs)
                    {
                        options.AddRange(FollowUps(row.text, asked, speaker, said));
                        if (asked) options.Add($"You said “{fact}” last time. That stuck with me");
                        if (row.text.EndsWith("?")) options.Add($"Still thinking about your question. “{fact}”");
                        else
                        {
                            string[] variants = {
                                $"“{fact}” — I wanted to hear the rest",
                                $"Last time you said “{fact}”. Any updates?",
                                $"I never got to ask about “{fact}”",
                                $"I'm still curious about “{fact}”"
                            };
                            options.Add(variants[(speaker + actor.Profile.age + shared.Length) % variants.Length]);
                        }
                    }
                    else if (!row.text.EndsWith("?") && previous.Length > 1)
                        options.Add($"Remember when I said “{fact}”?");
                }
                if (options.Count > 0) break;
            }
            // Even a silent first meeting shouldn't cause a repeat opener.
            if (asked) options.Add($"Of course, {partner.name}. We got cut off last time");
            options.Add($"Back again, {partner.name}. Can we skip the introductions?");
            options.Add("Same table. Your turn to pick a question");
            options.Add($"I was hoping we'd get another minute, {partner.name}");
            foreach (string choice in options)
            {
                if (!Repeated(choice, speaker, previous, Array.Empty<AiConversation>()) &&
                    !Repeated(TextingVoice.Apply(actor, choice, 3, true), speaker, previous, Array.Empty<AiConversation>()))
                    return choice;
            }
            return $"Round {shared.Length + 1} already? I owe you a better question";
        }
    }
}
