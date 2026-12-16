#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using static CannibalCafe.SpeedEating.ConversationMemory;

namespace CannibalCafe.SpeedEating
{
    // In the runtime assembly so no private role fields need to be made
    // public to the editor assembly or to clients over the network.
    public static class ConversationChecks
    {
        public static void Run(DatingCatalog catalog)
        {
            string[] interests = catalog.passions.text.Split('\n').Select(row => row.Trim()).Where(s => s != "").ToArray();
            var topics = interests.Select(ConversationTopic.Find).ToArray();
            Require(topics.Length >= 100 && topics.All(t => t != null && t.Detail.Length <= 80 &&
                t.Question.Length + t.Answer.Length + t.Interest.Length < 203), "conversation catalog");
            Require(topics.Select(t => t.Detail).Distinct().Count() == topics.Length, "distinct stories");
            Require(topics.Select(t => t.Question).Distinct().Count() == topics.Length, "distinct questions");
            var cast = catalog.CreateTable();
            Require(cast.Select(a => a.Topic).Distinct().Count() == 6 &&
                cast.SelectMany(a => a.Profile.prompts).Distinct().Count() == 18 &&
                cast.Select(a => a.Primary).Distinct().Count() == 6 &&
                cast.Select(a => a.Secondary).Distinct().Count() == 6, "six different roles");
            foreach (var actor in cast)
            {
                var answers = LocalDialogue.Answers(actor, new[] { "and unfinished", "and unfinished", new string('x', 97) });
                Require(answers[actor.StorySlot] == TextingVoice.Story(actor)
                        && answers.All(s => !s.Contains("unfinished") && !s.Contains("xxxxxxxx")), "playable story");
                Require(TextingVoice.Cue(actor).Length < 64, "player cue");
            }
            var speaker = cast[1];
            var partner = cast[0].Profile;
            var intros = Enumerable.Range(0, 4).Select(k => LocalDialogue.Open(speaker, partner, cast[0].Topic, k));
            Require(intros.Distinct().Count() == 4, "varied approaches to the same person");
            var voices = catalog.primary.text.Split('\n').Select(row => row.Trim()).Where(s => s != "").ToArray();
            var cues = new HashSet<string>();
            foreach (string voice in voices)
            {
                speaker.Primary = voice;
                Require(cues.Add(TextingVoice.Cue(speaker)) && !TextingVoice.Cue(speaker).Contains("Stay in character"),
                    "specific cue " + voice);
                string one = TextingVoice.Apply(speaker, "I really like that song. Are you coming?", 1, true);
                Require(!string.IsNullOrWhiteSpace(one) && one.Length < 85, "style bounds " + voice);
                if (voice == "No punctuation") Require(!one.Contains('?') && !one.Contains('.'), "no punctuation");
                if (voice == "Lowercase only") Require(one == one.ToLowerInvariant(), "lowercase");
                if (voice == "Overuse abreviations") Require(one.Contains("rly"), "abbreviations");
                if (voice == "Letter repetition") Require(one.Contains("reee"), "vowel stretch");
            }

            var past = new AiConversation { a = 0, b = 1, messages = new List<AiChatMessage>
            {
                Line(1, "Ever been to Rome?"), Line(0, "I lost a red notebook on the train"),
                Line(1, "Was the cover leather?"), Line(0, "yes"), Line(1, "Nice"),
                Line(0, "thanks"), Line(1, "cool"), Line(0, "bye"), Line(1, "bye")
            }};
            var other = new AiConversation { a = 1, b = 3, messages = new List<AiChatMessage>
                { Line(3, "My cat is called Hazel") } };
            var saved = Excerpts(past).ToList();
            Require(saved.Count == 6 && saved.First() == past.messages.First() && saved.Contains(past.messages[1]) &&
                saved.Last() == past.messages.Last(), "early detail and conversation tail");
            past.messages[3].text = "Green suitcase";
            Require(Excerpts(past, "What color was my suitcase?").Any(m => m.text.Contains("suitcase")), "requested detail");
            past.messages = saved;
            string back = ReturnTo(speaker, partner, new[] { past, other }, false, Array.Empty<AiChatMessage>());
            Require(back.Contains("red notebook") && !back.Contains("Hazel") && !back.Contains("bye"), "pair memory");
            Require(ReturnTo(speaker, partner, new[] { other }, true, Array.Empty<AiChatMessage>()) == null, "wrong partner");
            Require(ReturnTo(speaker, cast[3].Profile, new[] { other }, false, Array.Empty<AiChatMessage>()).Contains("Hazel"),
                "reversed pair");
            var returned = new[] { Line(1, "How's Hazel, your cat? :P"), Line(3, "Do you remember me?") };
            string second = ReturnTo(speaker, cast[3].Profile, new[] { other }, true, returned);
            Require(second.Contains("Hazel") && !second.Contains("How's Hazel"), "do not ask the same thing twice");
            Require(SpecificAnswer(1, 3, "What was my cat's name?", Array.Empty<AiChatMessage>(), new[] { other }).Contains("Hazel")
                && SpecificAnswer(1, 0, "What's my cat called?", Array.Empty<AiChatMessage>(), new[] { other }) == null
                && SpecificAnswer(1, 3, "What is my dog's name?", Array.Empty<AiChatMessage>(), new[] { other }) == null, "specific recall");
            Require(AsksAboutUs("What did we talk about last time?") && IsCheckIn("Hi! How are you?"), "returning greetings");
            Require(AsksAboutUs("Do you remember me?") && !AsksAboutUs("Do you remember what Alex said?"),
                "recall intent");
            Require(Repeated("ever BEEN to Rome!!", 1, Array.Empty<AiChatMessage>(), new[] { past }) &&
                !Repeated("ever BEEN to Rome!!", 0, Array.Empty<AiChatMessage>(), new[] { past }), "correct author");

            foreach (string single in new[] { "Dr. Jones goes first", "No, thanks", "See you at 8.15", "“I know. Right?”",
                "https://example.test/one. Two", "Text me 👩‍🍳" })
                Require(ConversationRhythm.Split(single) == null, "keep whole " + single);
            Require(!LocalDialogue.Fits("Two truths and a lie", "I like soup, I sing, I'm not a robot") &&
                !LocalDialogue.Fits("Do you agree or disagree that", "totally agree and I mean that") &&
                !LocalDialogue.Fits("Do you agree or disagree that", "that it should") &&
                !LocalDialogue.Fits("I'm weirdly attracted to", "when you laugh") &&
                !LocalDialogue.Fits("I'm weirdly attracted to", "betraying") &&
                LocalDialogue.Fits("My love language is", "warming your gloves on the radiator"), "profile completions");
            Require(LocalDialogue.MissedQuestion("What's your favourite book?", "The goat one") &&
                !LocalDialogue.MissedQuestion("Which book?", "Dune"), "give an identifiable example");
            string answer = "Sade on the way home. I love that voice";
            var question = Line(0, "Any music?");
            var history = new[] { question };
            string[] Plan(int time, double roll) => ConversationRhythm.Compose(speaker, answer, history, time, roll, 1);
            Require(Plan(60, 0).Length == 2 && Plan(60, 1).Length == 1 && Plan(8, 0).Length == 1, "pace and budget");
            history = new[] { Line(1, "First"), Line(1, "Second"), question };
            Require(Plan(60, 0).Length == 1, "no back-to-back doubles");
            speaker.Primary = "Text faces instead of emojis";
            var faces = ConversationRhythm.Compose(speaker, "I have one cat :)", new[] { Line(0, "Any pets?") }, 33, 0, 0);
            Require(faces.Length == 2 && faces[0].EndsWith(":)") && !faces[1].Contains(':'), "one face per turn");
            var random = new Random(109);
            var delays = Enumerable.Range(0, 200).Select(i => ConversationRhythm.WaitBeforeOpening(random)).ToArray();
            Require(delays.Min() >= 3300 && delays.Max() <= 6850 && delays.Max() - delays.Min() > 2700, "hesitation");
        }

        static AiChatMessage Line(int id, string text) => new() { senderIndex = id, text = text };

        static void Require(bool ok, string step)
        {
            if (!ok) throw new InvalidOperationException("Speed Eating conversation check failed: " + step);
        }
    }
}
#endif
