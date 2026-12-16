using System;
using System.Linq;
using System.Text.RegularExpressions;
using static CannibalCafe.SpeedEating.DatingCatalog;

namespace CannibalCafe.SpeedEating
{
    // Offline continuity when the relay is unavailable. Use the same traits, prompts and
    // histories as the model, with a different rhythm for each person at the table.
    internal static class LocalDialogue
    {
        public static string[] Answers(DatingCharacter actor)
        {
            var p = actor.Profile;
            string Answer(int slot)
            {
                string subject = actor.Subjects[slot];
                string prompt = p.prompts[slot];
                if (slot == 2) return DatePreference(prompt, subject);
                if (subject.Length == 0)
                    return prompt switch
                    {
                        "Two truths and a lie" => $"I'm {p.age}, I hate naps, I've never burnt toast",
                        "My love language is" => Gesture(actor),
                        "I have the same energy as" => Bold(actor) ? "the last song at a wedding" : "a cat in a sunbeam",
                        "I'm the type of texter who" => Bold(actor) ? "hits send before checking the name" : "rewrites a two-word reply",
                        _ => actor.Primary switch
                        {
                            "Lowercase only" => "a whisper, even on a good day",
                            "Overly formal" => "a handwritten letter with impressive delivery speed",
                            "Text faces instead of emojis" => "an old chatroom with surprisingly good manners :)",
                            "Overuse emojis" => "a tiny picture book with the odd plot twist",
                            "Frequent misspelling" => "typing on a moving bus",
                            _ => Bold(actor) ? "a voice note someone cut into pieces" : "three drafts and a brave little send"
                        }
                    };
                if (subject.EndsWith(".", StringComparison.Ordinal))
                {
                    var idea = char.ToLowerInvariant(subject[0]) + subject.Substring(1).TrimEnd('.');
                    return prompt switch
                    {
                        "Give me your hot take on" or "Change my mind about" or "Let's debate about" =>
                            "the idea that " + idea,
                        "Ask me about" => "why I think " + idea,
                        "Settle a debate" => "a friend thinks " + idea + ". You?",
                        _ => idea
                    };
                }
                string hobby = subject.ToLowerInvariant();
                return prompt switch
                {
                    "My favorite playlist is called" => "One more hour of " + hobby,
                    "The kind of plans I'll always say yes to are" => "a free Saturday and a little " + hobby,
                    "I want to get more into" => hobby + ". I could use a patient teacher",
                    "Ask me about" => "my first disastrous attempt at " + hobby,
                    "Hopefully you're also really into" => hobby + ". I'll handle the snacks",
                    _ => hobby + Detail(actor, slot)
                };
            }
            return Enumerable.Range(0, 3).Select(i => Style(actor, Answer(i), i)).ToArray();
        }

        static bool Bold(DatingCharacter actor) => Regex.IsMatch(actor.Profile.trait,
            "Bold|Smug|Boastful|Flattering|Passionate|Unhinged|Controlling|Sarcastic|Playful|Impulsive|Rude|Brash",
            RegexOptions.IgnoreCase);

        static string Detail(DatingCharacter actor, int index)
        {
            string trait = actor.Profile.trait.ToLowerInvariant();
            if (Regex.IsMatch(trait, "obsessive|organised|rational|meticulous")) return ". I keep a spreadsheet";
            if (Regex.IsMatch(trait, "romantic|tender|sweet|supportive")) return ", especially with company";
            if (Regex.IsMatch(trait, "lazy|laid-back|passive")) return " in small doses on a lazy Sunday";
            if (Bold(actor)) return ". Yes, I'll make it competitive";
            return ((actor.Profile.index + index) % 3) switch
            {
                0 => " on rainy evenings",
                1 => ". Somehow I always lose track of time",
                _ => " before the rest of the city wakes up"
            };
        }

        static string Gesture(DatingCharacter actor) => Bold(actor) ? "stealing a fry and giving you the last one" :
            Pick(new[] { "remembering your coffee order", "a warm plate when you get home late",
                "a playlist for the ride home", "walking you to the bus in the rain" });

        static string DatePreference(string prompt, string subject)
        {
            // Carry the database's culinary double meaning through to an actual invitation.
            string action = subject.Split('(')[0].Trim() switch
            {
                string s when s.Contains("aged cut") => "tell me a story that gets better with age",
                string s when s.Contains("seared exterior") => "bring a bit of heat but save me the last bite",
                string s when s.Contains("lean, firm") => "take the long way home with me after dessert",
                string s when s.Contains("boldly seasoned") => "can take a spicy joke and give one back",
                string s when s.Contains("marbling") => "stay kind when the kitchen gets hot",
                string s when s.Contains("premium cut") => "teach me the one thing you're brilliant at",
                string s when s.Contains("neatly trimmed") => "dress up for a tiny corner café",
                string s when s.Contains("Country-raised") => "pick a picnic over a fancy restaurant",
                string s when s.Contains("delicately spiced") => "look innocent and start all the trouble",
                string s when s.Contains("open fire") => "know how to make campfire coffee",
                string s when s.Contains("slow cooking") => "take your time opening up over a slow dinner",
                string s when s.Contains("melts") => "pull me in for a hug while the kettle boils",
                string s when s.Contains("house seasoning") => "have a signature dish and won't share the recipe",
                string s when s.Contains("glossy glaze") => "notice the tiny details on a plate and on a date",
                string s when s.Contains("traditions") => "show me a recipe you brought home from abroad",
                string s when s.Contains("seasonal") => "grow tomatoes on the windowsill",
                string s when s.Contains("layered") => "save a surprise for the second course",
                string s when s.Contains("competition") => "beat me to the finish line and wait with snacks",
                string s when s.Contains("sweet-salty") => "mix dry jokes with small acts of tenderness",
                _ => "have a secret talent I could never guess"
            };
            int split = action.IndexOf(' ');
            string verb = action.Substring(0, split);
            string third = verb switch
            {
                "can" => "can", "have" => "has", "dress" => "dresses", "mix" => "mixes",
                "teach" => "teaches", _ => verb + "s"
            };
            string person = third + action.Substring(split).Replace("your ", "their ")
                .Replace(" but save ", " but saves ").Replace(" and start ", " and starts ")
                .Replace(" and wait ", " and waits ").Replace("you're brilliant", "they're brilliant")
                .Replace("you brought", "they brought");
            return prompt switch
            {
                "I want someone who" => person,
                "I'll know we're a good match if" or "We'd probably get along if"
                    or "I'll fall for you if" => "you " + action,
                "Instead of drinks, let's" or "Together, we could" => "share a late dinner. Bonus points if you " + action,
                "Dinner at mine means" => "a second helping if you " + action,
                "The best nights are when" => "you " + action,
                _ => "someone who " + person
            };
        }

        public static string Reply(DatingCharacter actor, DatingProfile partner, AiChatMessage[] history,
            AiConversation[] memories)
        {
            var p = actor.Profile;
            int turn = history.Count(m => m.senderIndex == p.index);
            string last = history.LastOrDefault()?.text ?? "";
            bool Has(string words) => Regex.IsMatch(last, @"\b(?:" + words + @")\b", RegexOptions.IgnoreCase);
            bool Said(string line) => history.Any(m => m.senderIndex == p.index &&
                string.Equals(m.text, line, StringComparison.OrdinalIgnoreCase));
            string Choose(params string[] options)
            {
                for (int i = 0; i < options.Length; i++)
                {
                    var candidate = Style(actor, options[(i + turn + p.index) % options.Length], turn + 3);
                    if (!Said(candidate)) return candidate;
                }
                return Style(actor, "I'm starting to repeat myself", turn + 3);
            }

            var previous = memories.LastOrDefault(m => m.a == partner.index || m.b == partner.index);
            var reminder = previous?.messages.LastOrDefault(m => m.senderIndex == partner.index);
            if (reminder != null && (history.Length == 0 || Has("remember|last time|earlier")))
                return Choose($"You said “{Excerpt(reminder.text)}” last time. Still true?",
                    $"I remember you saying “{Excerpt(reminder.text)}”");
            if (history.Length == 0)
                return Choose($"Hey {partner.name}. What made you smile today?",
                    partner.occupation.EndsWith("unemployed", StringComparison.OrdinalIgnoreCase)
                        ? "What would you do with a free afternoon?"
                        : $"What's it like being {WithArticle(partner.occupation)}?",
                    Bold(actor) ? "I'll go first. Best bad decision?" : "I almost let you say hi first",
                    "I liked your answer about “" + Excerpt(partner.answers[0]) + "”");
            foreach (var m in memories.Reverse())
            {
                int id = m.a == p.index ? m.b : m.a;
                string name = (m.a == p.index ? m.bName : m.aName).Split(' ')[0];
                if (id == partner.index || !Has(Regex.Escape(name))) continue;
                var detail = m.messages.LastOrDefault(t => t.senderIndex == id);
                if (detail != null) return $"{name} said “{Excerpt(detail.text)}”";
            }

            var passion = actor.Subjects.Take(2).FirstOrDefault(s => !s.EndsWith(".") && s.Length > 0);
            if (Has("how old|age")) return Choose($"I'm {p.age}. You?", $"{p.age}, as of my last birthday");
            if (Has("what's your name|who are you|your name")) return Choose($"It's {p.name}", $"{p.FullName}. Hi!");
            if (Has("coffee|drinks|tomorrow|meet up|go out"))
                return Choose(Bold(actor) ? "I'll pick the place. Six?" : "I'd like that. When?",
                    "Yes, if you pick the place", "Tomorrow after work?");
            if (Has("music|songs?|listen|bands?|playlist|albums?"))
                return Bold(actor)
                    ? Choose("Try Jungle. I dare you to sit still through Back on 74",
                        "I put on Blondie when I cook. Start with Heart of Glass",
                        "I vote for Prince. Kiss, specifically. Too soon?")
                    : Choose("I love Nina Simone. I keep coming back to Feeling Good",
                        "I like Chet Baker on rainy days. Try I Fall in Love Too Easily",
                        "I had Sade on all the way here. Know Smooth Operator?");
            if (Has("hobbies|hobby|passion|enjoy|weekend|free time|for fun|after work|days? off"))
                return passion != null ? Choose($"Lately? {passion.ToLowerInvariant()}", $"Mostly {passion.ToLowerInvariant()}. You?") :
                    Choose("Late walks and people watching", "I like a long argument over a good meal");
            if (Has("job|occupation|career|work|do for a living"))
                return Choose($"{p.occupation}. What about you?", $"I'm {WithArticle(p.occupation)}. Long day today");
            if (Has("how are you|how's|how is|how was|how do you feel"))
                return Choose("A bit nervous. Is it obvious?", Bold(actor) ? "Better now that you're here" : "Long day. Nice ending though",
                    "Pretty good. How about you?");
            if (Has("favourite food|favorite food|dessert|sweet|savou?ry|eat|order|hungry"))
                return Choose("Lemon tart. The sharper the better", "Something salty first, chocolate later",
                    "I always steal a bite before deciding");
            if (Has("dating|type|looking for|ideal date|love language"))
                return Choose("I'm big on " + Gesture(actor), "A slow dinner and zero small talk", p.answers[2]);
            if (Has("tell me|opinion|love|about you")) return Choose(p.answers[0], p.answers[1], Gesture(actor));
            if (Has("want|would you|do you|can you|are you|will you|is it"))
                return Choose(Bold(actor) ? "Yes. No hesitation" : "Probably. I'm a little shy about it", "I think so. You?");
            if (Has("timer|time|seconds")) return Choose("Quick, one last question?", "That went fast");
            if (Has("hi|hello|hey|hiya|sup"))
                return Choose($"Hey {partner.name}. Long day?", "Hey. How's your night going?", "Hi! I was about to write first");
            if (Has("bye|later|night|see you")) return Choose("See you next round", "Save me a seat", "Till next time");
            if (Has("thanks|thank you")) return Choose("Anytime", "Meant it", "Of course");
            if (Has("why")) return Choose("Mostly curiosity, if I'm honest", "Bad habit. I like having the last word");
            if (last.EndsWith("?")) return Choose("I'm torn. What would you say?", "I need a second to think about that",
                Bold(actor) ? "I'll take a chance on it" : "Ask me again after dessert");
            if (Has("yeah|yes|sure|yep")) return Choose("Good. I was hoping you'd say that", "Then we're agreed");
            if (Has("no|nope|never")) return Choose("Fair enough. How come?", "Okay, I can respect that");
            if (Has("lol|haha|hehe")) return Choose("I got a laugh. I'll take it", "Now I'm laughing too");
            return Choose("What made you say that?", "Go on, I'm listening", "You surprised me there",
                "I hadn't thought of it like that", "Tell me the rest", Bold(actor) ? "That's quite a confession" : "I get it");
        }

        static string WithArticle(string job)
        {
            string text = job.ToLowerInvariant();
            if (text.EndsWith("unemployed")) return "between jobs";
            if (text.EndsWith("cabin crew")) text = text.Replace("cabin crew", "flight attendant");
            return (Regex.IsMatch(text, "^[aeiou]") ? "an " : "a ") + text;
        }

        static string Excerpt(string text)
        {
            if (text.Length <= 54) return text;
            int length = char.IsHighSurrogate(text[52]) ? 52 : 53;
            return text.Substring(0, length) + "…";
        }

        public static string[] Date(DatingCharacter a, DatingCharacter b)
        {
            string dish = Pick(new[] { "lemon tart", "raspberry pie", "sour cherry sorbet", "chocolate cake" });
            string[] exchange = UnityEngine.Random.value < .5f ?
                new[] { $"Hey {b.Profile.name}, want to split a {dish}?", "Only if I get the first bite",
                    "I was hoping you'd say that", "You're on the menu next time" } :
                new[] { "What's your idea of a good surprise?", $"Finding {dish} in my fridge",
                    "What if I brought it over?", "Then I'd have to let you in" };
            return exchange.Select((s, i) => Style(i % 2 == 0 ? a : b, s, i)).ToArray();
        }

        static string Style(DatingCharacter actor, string text, int turn)
        {
            int beat = (actor.Profile.index + actor.Profile.age + turn) % 4;
            if (beat == 2 && !text.EndsWith("?"))
            {
                text = actor.Secondary switch
                {
                    "Adds side comments in parentheses" => text + " (on a good day)",
                    "Uses understatement" => text + ", more or less",
                    "Incorporates laughter into messages" => text + " haha",
                    "Uses hyperbole and exaggerations" => text.Replace("always", "every single time"),
                    "Puts ordinary words in quotation marks" => text.Replace("good", "“good”"),
                    "Repeats words for emphasis or by accident" => text.Replace("really", "really really"),
                    _ => text
                };
            }
            return actor.Primary switch
            {
                "Lowercase only" => text.ToLowerInvariant(),
                "Overuse capitalisation" when beat != 0 =>
                    new Regex(@"\b[A-Za-z]{4,}\b").Replace(text, m => m.Value.ToUpperInvariant(), 1),
                "No punctuation" => Regex.Replace(text, @"[.,?!;]", ""),
                "Repeating punctuation" when beat == 1 => text.TrimEnd('?', '!') + (text.EndsWith("?") ? "??" : "!!"),
                "Letter repetition" when beat == 0 => new Regex("(?i)[aoe]").Replace(text, m => m.Value + m.Value, 1),
                "Overuse abreviations" when beat != 1 => Regex.Replace(text, @"\byou\b", "u", RegexOptions.IgnoreCase)
                    .Replace("tomorrow", "tmrw").Replace("about", "abt"),
                "Overuse emojis" when beat % 2 == 0 => text + (beat == 0 ? " 😊" : " 😉"),
                "Phonetic spelling" => Regex.Replace(text, @"\bgoing to\b", "gonna").Replace("ing ", "in' "),
                "Text faces instead of emojis" when beat == 1 => text + (text.EndsWith("?") ? " ;)" : " :)"),
                "Overuse internet slang" when beat == 1 => text.Replace("Really", "For real").Replace("Mostly", "Lowkey"),
                "Overly formal" => text.Replace("I'm", "I am").Replace("I'd", "I would").TrimEnd('.') +
                    (text.EndsWith("?") || text.EndsWith("!") ? "" : "."),
                "Frequent misspelling" when beat == 0 => text.Replace("the ", "teh ").Replace("your ", "yuor "),
                _ => text
            };
        }
    }
}
