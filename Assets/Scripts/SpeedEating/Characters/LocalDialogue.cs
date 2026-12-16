using System;
using System.Linq;
using System.Text.RegularExpressions;
using static CannibalCafe.SpeedEating.DatingCatalog;
using static CannibalCafe.SpeedEating.TextingVoice;
using static CannibalCafe.SpeedEating.ConversationMemory;

namespace CannibalCafe.SpeedEating
{
    // Offline continuity when the relay is unavailable. Use the same traits, prompts and
    // histories as the model, with a different rhythm for each person at the table.
    internal static class LocalDialogue
    {
        static readonly Regex BreaksRole = new(
            @"\b(?:a[n]? (?:bot|robot|ai|artificial intelligence|language model|chatbot)|as (?:a[n]? )?(?:ai|chatgpt)|i am human|i['’]?m human|system prompt|player character)\b",
            RegexOptions.IgnoreCase);

        internal static bool Fits(string prompt, string proposal)
        {
            if (string.IsNullOrWhiteSpace(proposal) || proposal.Length < 9 || proposal.Length > 92 ||
                proposal.Contains("___") || proposal.EndsWith("...") || proposal.EndsWith("…") ||
                proposal.StartsWith(prompt, StringComparison.OrdinalIgnoreCase) || BreaksRole.IsMatch(proposal))
                return false;
            string words = ConversationMemory.Normal(proposal);
            // A one-word completion can meet the character budget yet give
            // the other player nothing concrete to pick up on.
            if (words.Split(' ').Length < 3) return false;
            if (Regex.IsMatch(words, @"\b(?:the|but|that|an|and|because|will|could|would|should|of|my|their|your|it should|they are|you are)$"))
                return false;
            if (Regex.IsMatch(words, @"^(?:and|i (?:totally |completely )?(?:agree|disagree)|(?:totally |strongly |completely )?(?:agree|disagree)|yes i do|no i don t|it depends|i don t know|no idea)\b"))
                return false;
            if (prompt.EndsWith(" that", StringComparison.OrdinalIgnoreCase) && words.StartsWith("that ")) return false;
            // Keep the heading and completion readable as a single thought.
            if (prompt is "I'm looking for" or "I'm weirdly attracted to" or "My ideal date involves")
                return !Regex.IsMatch(words, @"^(?:when|if|who|that|to|is)\b");
            if (prompt is "I want someone who" or "I'm the type of texter who")
                return !Regex.IsMatch(words, @"^(?:you|i|someone|who|that|a|an)\b");
            if (prompt is "Together, we could" or "Instead of drinks, let's")
                return !Regex.IsMatch(words, @"^(?:i|we|you|to|let s|a|an)\b") && !words.EndsWith(" together");
            if (prompt is "Two truths and a lie")
                return Regex.Split(proposal, @"[,|;\n]").Count(piece => !string.IsNullOrWhiteSpace(piece)) >= 3;
            return true;
        }

        public static string[] Answers(DatingCharacter actor, string[] generated = null)
        {
            var p = actor.Profile;
            string Answer(int slot)
            {
                string subject = actor.Subjects[slot];
                string prompt = p.prompts[slot];
                if (prompt is "I'm the type of texter who" or "My texting style is best described as")
                    return TextingAnswer(actor, prompt.StartsWith("I'm"));
                // Leave enough room to read a complete thought in the 30-second
                // reveal. Never cut the model off in the middle of a sentence.
                string proposal = generated?[slot]?.Trim();
                if (prompt == "My love language is") return Gesture(actor);
                // A debate needs a proposition. A model sometimes takes
                // "Do you agree..." as a request to answer the question.
                bool proposition = subject.EndsWith(".", StringComparison.Ordinal) &&
                                   prompt.EndsWith(" that", StringComparison.OrdinalIgnoreCase);
                if (!proposition && Fits(prompt, proposal)) return proposal;
                if (slot == 2) return DatePreference(prompt, subject);
                if (subject.Length == 0)
                    return prompt switch
                    {
                        "Two truths and a lie" => ((p.age + p.index) % 4) switch
                        {
                            0 => "I can juggle, I've slept on a roof, I hate chocolate",
                            1 => "I've won a pie, I speak Welsh, I once dated a twin",
                            2 => "I cut my own hair, I sing bass, I own a canoe",
                            _ => "I can waltz, my first job was a clown, I never nap"
                        },
                        "I have the same energy as" => Bold(actor) ? "the last song at a wedding" : "a cat in a sunbeam",
                        _ => TextingAnswer(actor, false)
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
            return Enumerable.Range(0, 3).Select(i => i == actor.StorySlot && actor.Topic != null
                ? Story(actor) : Apply(actor, Answer(i), i)).ToArray();
        }

        internal static bool Bold(DatingCharacter actor) => Regex.IsMatch(actor.Profile.trait,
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
                "a playlist for the ride home", "walking you to the bus in the rain",
                "saving you the crispy corner of the lasagne", "warming your gloves on the radiator",
                "bringing the book you mentioned three weeks ago", "peeling you an orange in one piece" });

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

        // A nonempty reply can still dodge a request for a concrete example.
        internal static bool MissedQuestion(string question, string answer)
        {
            if (string.IsNullOrWhiteSpace(answer) || BreaksRole.IsMatch(answer)) return true;
            if (question.Contains('?') && Regex.IsMatch(answer,
                    @"^(?:(?:oh no|oh|wow)[,.! ]+)?(?:that(?:'s| is) (?:actually |really |so |very )*(?:bad|good|nice|interesting|cool)|good question|i see|i get it|sure thing)\W*$",
                    RegexOptions.IgnoreCase)) return true;
            if (Regex.IsMatch(question, @"\b(?:cello|instrument|piano|guitar|violin|music)\b.*\bwhat do you play\b",
                    RegexOptions.IgnoreCase) &&
                Regex.IsMatch(answer, @"^(?:painting|drawing|cooking|reading|writing|baking)\b", RegexOptions.IgnoreCase))
                return true;
            if (!Regex.IsMatch(question, @"\b(?:(?:favo[u]?rite|which|a good|recommend a) (?:book|novel))\b",
                    RegexOptions.IgnoreCase)) return false;
            return Regex.IsMatch(answer.Trim(), @"^(?:(?:the |that |this )?[\p{L}'-]+ one|the one (?:about|with) .+|a good one|it depends|too many|you tell me)\W*$",
                RegexOptions.IgnoreCase);
        }

        public static string Reply(DatingCharacter actor, DatingProfile partner, AiChatMessage[] history,
            AiConversation[] memories)
        {
            var p = actor.Profile;
            int turn = history.Count(m => m.senderIndex == p.index);
            string last = history.LastOrDefault()?.text ?? "";
            bool Has(string words) => Regex.IsMatch(last, @"\b(?:" + words + @")\b", RegexOptions.IgnoreCase);
            string Choose(params string[] options)
            {
                for (int i = 0; i < options.Length; i++)
                {
                    string candidate = options[(i + turn + p.index) % options.Length];
                    if (!Repeated(Apply(actor, candidate, turn + 3), p.index, history, memories))
                        return candidate;
                }
                return $"What about you, {partner.name}?";
            }

            var previous = memories.LastOrDefault(m => Pair(m, p.index, partner.index));
            if (previous != null && Has("remember|last time|earlier"))
                return ReturnTo(actor, partner, memories, true, history);
            if (history.Length == 0) return Open(actor, partner, null, 2);
            foreach (var m in memories.Reverse())
            {
                int id = m.a == p.index ? m.b : m.a;
                string name = (m.a == p.index ? m.bName : m.aName).Split(' ')[0];
                if (id == partner.index || !Has(Regex.Escape(name))) continue;
                var detail = m.messages.LastOrDefault(t => t.senderIndex == id);
                if (detail != null) return $"{name} said “{Excerpt(detail.text)}”";
            }

            var passion = actor.Topic?.Interest;
            if (Has("how old|age")) return Choose($"I'm {p.age}. You?", $"{p.age}, as of my last birthday");
            if (Has("what's your name|who are you|your name")) return Choose($"It's {p.name}", $"{p.FullName}. Hi!");
            // Stable preferences across both rounds when the model is unavailable.
            int preference = (p.index + p.age) % 4;
            if (Has("pets?|any animals|have a cat|have a dog"))
            {
                string[] pets = { "A greyhound called Socks. Terrible at fetch", "No pets. My neighbour's cat disagrees",
                    "Just a very loud parrot", "I share a sleepy terrier with my brother" };
                return pets[preference];
            }
            if (Has("what do you play|play an instrument|which instrument"))
            {
                if (passion?.StartsWith("Playing ") == true) return $"{passion.Substring(8)}. Fancy a duet?";
                if (passion == "Jazz Music") return "A little trumpet. My neighbours would prefer less";
                return Bold(actor) ? "Drums, badly. Want to start a terrible band?" : "Piano, mostly by ear";
            }
            if (Has("lost (?:something|anything)|ever (?:lose|lost)|misplaced"))
                return Choose("A photo of my gran. I'd give anything to get it back",
                    "My keys. Someone posted them back in a birthday card",
                    "A suitcase in Nice. I still miss that coat");
            if (Has("favourite book|favorite book|books?|novels?|what do you read") && !Has("book a table|book a room|book us"))
                return Choose("The Hobbit. I reread it every winter", "Rebecca. I love a haunted house",
                    "The Little Prince. My copy is mostly notes", "Dracula, for the travel tips");
            if (actor.Topic != null && actor.Topic.Mentions(last) && !Has("recommend|music|any songs") &&
                !Repeated(Apply(actor, actor.Topic.Answer, turn + 3), p.index, history, memories))
                return actor.Topic.Answer;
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

        // Rotate the subject for the person receiving the opening. Four
        // different dates should notice different things about the same card.
        internal static string Open(DatingCharacter actor, DatingProfile partner, ConversationTopic story, int subject)
        {
            bool direct = Bold(actor);
            bool polite = actor.Primary == "Overly formal";
            string job = partner.occupation.ToLowerInvariant();
            if (subject == 0 && story != null) return story.Question;
            if (subject == 1 && actor.Topic != null)
            {
                string detail = actor.Topic.Detail;
                if (polite) return $"May I tell you about {detail}?";
                if (direct) return $"Pick a story. Yours first or the one about {detail}?";
                return (actor.Profile.index % 2 == 0) ? $"Can I tell you about {detail}?"
                    : $"Did you see the bit about {detail}?";
            }
            if (subject == 2)
            {
                if (job.Contains("retired")) return "What's the first thing you quit doing when you retired?";
                if (job.Contains("unemployed")) return "You get tomorrow to yourself. What do you do first?";
                if (Regex.IsMatch(job, "baker|chef|butcher|bartender|waiter|cook"))
                    return "What's the one thing you wish people would stop ordering?";
                if (Regex.IsMatch(job, "teacher|professor|librarian"))
                    return "What book do you wish someone had handed you at fifteen?";
                if (Regex.IsMatch(job, "driver|cabin crew|postman|pilot"))
                    return $"Ever fallen in love with a place on your route, {partner.name}?";
                if (Regex.IsMatch(job, "nurse|doctor|surgeon|pharmacist|dentist"))
                    return "I bet you get asked for free medical advice on dates. Do you?";
                string work = WithArticle(job);
                if (polite) return $"How did you decide to become {work}?";
                return direct ? $"What's the weirdest perk of being {work}?"
                    : $"Did you always want to be {work}, {partner.name}?";
            }
            if (partner.prompts.Contains("Two truths and a lie"))
                return "I think I've spotted your lie. Do I get a clue first?";
            if (partner.prompts.Contains("My love language is"))
                return direct ? "Your love language sounds good. Can I put it to the test?"
                    : "Who taught you to show affection like that?";
            if (partner.prompts.Contains("I have the same energy as"))
                return "That energy on your card. Even first thing in the morning?";
            if (partner.prompts.Any(p => p.Contains("texting") || p.Contains("texter")))
                return "Is your texting style the same when you have a crush?";
            if (partner.prompts[2] == "Dinner at mine means")
                return "If you're cooking, can I pick the music?";
            return direct ? $"Are you as {partner.trait.ToLowerInvariant()} as your card says?"
                : $"Did you pick “{partner.trait.ToLowerInvariant()}” or did your friends?";
        }

        public static string[] Date(DatingCharacter a, DatingCharacter b, AiConversation[] memories)
        {
            string back = ReturnTo(a, b.Profile, memories, false, Array.Empty<AiChatMessage>());
            string[] exchange = back != null
                ? new[] { back, "I thought you'd forgotten", "Not a chance. Walk me out later?", "I'll wait by the door" }
                : new[] { b.Topic.Question, b.Topic.Answer,
                    Bold(a) ? "That story wins. Can I steal it?" : "I'd have loved to see that",
                    Bold(a) ? "Only if you change the names" : "Next time you're coming with me" };
            return exchange.Select((s, i) => Apply(i % 2 == 0 ? a : b, s, i, i < 2)).ToArray();
        }

    }
}
