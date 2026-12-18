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
            const string plain = "No punctuation";
            Require(TextingVoice.Format(plain, "1.5! 2.5? 3.") == "1.5 2.5 3" &&
                TextingVoice.Format(plain, "A; B; C.", "Two truths and a lie") == "A; B; C" &&
                TextingVoice.Format(plain, "don't, stop!!") == "don't stop" &&
                TextingVoice.Format("Repeating punctuation", "a!!") == "a!!", "consistent punctuation");
            Require(Enumerable.Range(0, 7).Sum(i => SpeedEatingAI.BusyDelay(false, i)) >= 12f &&
                SpeedEatingAI.BusyDelay(false, 7) == 0 && SpeedEatingAI.BusyDelay(true, 3) == 0,
                "bounded wait while another table is dealing");
            var cast = catalog.CreateTable();
            HashSet<string> Pool(UnityEngine.TextAsset asset) => new(asset.text.Split('\n').Select(s => s.Trim()).Where(s => s != ""));
            var passions = Pool(catalog.passionPrompts);
            var wishes = Pool(catalog.lookingForPrompts);
            var opinions = Pool(catalog.opinions);
            var preferences = Pool(catalog.lookingFor);
            var jokers = Pool(catalog.jokerPrompts);
            Require(passions.Count == 12 && wishes.Count == 12 && jokers.Count == 5 && preferences.Count == 20,
                "original prompts and menu preferences");
            foreach (var actor in cast)
            {
                int first = Array.FindIndex(actor.Profile.prompts, passions.Contains);
                Require(first == 0 || first == 1, "one passion");
                string other = actor.Profile.prompts[1 - first];
                Require(wishes.Contains(actor.Profile.prompts[2]) && preferences.Contains(actor.Subjects[2]),
                    "both meanings from lookingfors");
                if (other == "Two truths and a lie")
                    Require(TextingVoice.Cue(actor).Contains("Lie #" + actor.Subjects[1 - first]), "bluff cue");
                else Require(jokers.Contains(other) ? actor.Subjects[1 - first] == "" : opinions.Contains(actor.Subjects[1 - first]),
                    "dedicated joker or database opinion");
            }
            var topics = new HashSet<string>(catalog.passions.text.Split('\n').Select(row => row.Trim()));
            Require(cast.SelectMany(a => a.Subjects).Where(topics.Contains).Where(s => s != "").Distinct().Count() == 6 &&
                cast.SelectMany(a => a.Profile.prompts).Distinct().Count() == 18 &&
                cast.Select(a => a.Primary).Distinct().Count() == 6 &&
                cast.Select(a => a.Secondary).Distinct().Count() == 6, "six different roles");
            var speaker = cast[1];
            var voices = catalog.primary.text.Split('\n').Select(row => row.Trim()).Where(s => s != "").ToArray();
            var cues = new HashSet<string>();
            foreach (string voice in voices)
            {
                speaker.Primary = voice;
                Require(cues.Add(TextingVoice.Cue(speaker)) && !TextingVoice.Cue(speaker).Contains("Stay in character"),
                        "specific cue " + voice);
            }
            var date = new AiConversation { a = 0, b = 1, messages = new List<AiChatMessage>
            {
                Line(1, "Ever been to Rome?"), Line(0, "I lost a red notebook on the train"),
                Line(1, "Was the cover leather?"), Line(0, "Green suitcase"),
                Line(1, "Nice"), Line(0, "thanks"), Line(1, "cool"), Line(0, "bye"), Line(1, "bye")
            }};
            var saved = Excerpts(date).ToList();
            Require(saved.Count == 6 && saved.First() == date.messages.First() && saved.Contains(date.messages[1]) &&
                saved.Last() == date.messages.Last(), "early detail and conversation tail");
            Require(Excerpts(date, "What color was my suitcase?").Any(m => m.text.Contains("suitcase")), "requested detail");
            Require(Pair(date, 1, 0) && !Pair(date, 0, 3), "correct participants");
            Require(AsksAboutUs("What did we talk about last time?") && IsCheckIn("Hi! How are you?"), "return greetings");

            var ask = Line(0, "Any music?");
            int Count(int seconds, double roll, params AiChatMessage[] rows) =>
                ConversationRhythm.Count(speaker, rows, seconds, roll);
            Require(Count(60, 0, ask) == 2 && Count(60, 1, ask) == 1 && Count(8, 0, ask) == 1, "pace and budget");
            Require(Count(60, 0) == 1 && Count(60, 0, Line(0, "hey!")) == 1, "single opening");
            Require(Count(60, 0, Line(1, "First"), Line(1, "Second"), ask) == 1, "no back-to-back doubles");
            var random = new Random(109);
            var delays = Enumerable.Range(0, 200).Select(i => ConversationRhythm.WaitBeforeOpening(random)).ToArray();
            Require(delays.Min() >= 3600 && delays.Max() <= 7250 && delays.Max() - delays.Min() > 3000, "hesitation");
            CheckTyping(random);
        }

        static void CheckTyping(Random random)
        {
            var brief = new List<int>();
            var longText = new List<int>();
            int breaks = 0, concurrent = 0, crosses = 0;
            for (int i = 0; i < 500; ++i)
            {
                var pace = new ConversationRhythm(i % 2 == 0 ? "Overly formal" : "Overuse abreviations", random);
                var shortReply = pace.Compose("1234567890", false);
                var lengthy = pace.Compose(new string('x', 90), false);
                brief.Add(shortReply.Duration);
                longText.Add(lengthy.Duration);
                Require(shortReply.Duration >= 1050 && lengthy.Duration > shortReply.Duration * 2 &&
                    lengthy.Duration > 10500, "no long answer in a few seconds");
                var cutoff = pace.OverlapWindow();
                Require(!lengthy.CanCross(500, cutoff), "discard unfinished thought");
                if (lengthy.CanCross(lengthy.Duration - 700, cutoff)) ++crosses;
                if (pace.WaitForWriter() == 0) ++concurrent;
                if (lengthy.PauseMs == 0) continue;
                ++breaks;
                Require(lengthy.Writing(lengthy.PauseAt - 1) && !lengthy.Writing(lengthy.PauseAt) &&
                    lengthy.Writing(lengthy.PauseAt + lengthy.PauseMs) && !lengthy.Writing(lengthy.Duration),
                    "dots pause and resume");
            }
            Require(breaks > 120 && breaks < 490 && concurrent > 70 && concurrent < 470 &&
                crosses > 70 && crosses < 470, "distinct timing behaviours");
            Require(brief.Distinct().Count() > 190 && longText.Distinct().Count() > 190, "variable timing");
            var log = new List<AiChatMessage> { Line(0, "a"), Line(0, "b"), Line(1, "c") };
            var context = ConversationRhythm.DraftContext(log, 1);
            Require(context[1] == log[2] && context[2] == log[1] &&
                log[1].text == "b" && log[2].text == "c", "reply to crossed line, preserve real order");
            var emoji = new ConversationRhythm("Lowercase only", new Random(9));
            var plain = new ConversationRhythm("Lowercase only", new Random(9));
            Require(emoji.Compose("😊😊😊😊😊😊😊😊😊", false).Duration ==
                plain.Compose("abcdefghi", false).Duration, "UTF-16 pairs are not two keystrokes");
            UnityEngine.Debug.Log($"Café typing, 500 samples. 10 chars {brief.Average():F0} ms, 90 chars {longText.Average():F0} ms, pauses {breaks}, overlap {crosses}.");
        }

        static AiChatMessage Line(int id, string text) => new() { senderIndex = id, text = text };

        static void Require(bool ok, string step)
        {
            if (!ok) throw new InvalidOperationException("Speed Eating conversation check failed: " + step);
        }
    }
}
#endif
