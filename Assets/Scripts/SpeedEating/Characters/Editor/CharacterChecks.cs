using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = UnityEngine.Random;

namespace CannibalCafe.SpeedEating
{
    public static class CharacterChecks
    {
        // Runs against the actual Unity resources without starting Photon or contacting the relay.
        public static void Run()
        {
            var state = Random.state;
            try
            {
                Random.InitState(314159);
                var catalog = Resources.Load<DatingCatalog>("DatingCatalog");
                ConversationChecks.Run(catalog);
                CheckProfileResampling();
                var jokers = Lines(catalog.jokerPrompts);
                var wishes = Lines(catalog.lookingForPrompts);
                var jobs = Lines(catalog.occupations).Skip(1).Select(line => line.Split(','))
                    .ToDictionary(row => row[0].Trim(), row => (min: int.Parse(row[1]), max: int.Parse(row[2])),
                        StringComparer.OrdinalIgnoreCase);
                for (int seed = 0; seed < 64; seed++)
                {
                    int calls = 0;
                    var table = new SpeedEatingAI(null)
                    {
                        TestTransport = (route, count) =>
                        {
                            calls++;
                            return Enumerable.Range(0, count).Select(i => $"{route}-{calls}-{i}").ToArray();
                        }
                    };
                    var cast = new List<DatingProfile>();
                    Drain(table.Generate(cast.Add));
                    Check(cast.Select(p => p.index).SequenceEqual(Enumerable.Range(0, 6)), "cast");
                    Check(cast.Select(p => p.surname).Distinct().Count() == 6, "duplicate surname");
                    Check(cast.SelectMany(p => p.prompts).Distinct().Count() == 18, "duplicate prompt");
                    foreach (var p in cast)
                    {
                        Check(p.age >= 18 && p.age <= 81, "age");
                        Check(p.meatKg >= DatingProfile.MinKg && p.meatKg <= DatingProfile.MaxKg, "weight");
                        Check(p.pronoun == "They" || p.pronoun == (p.portrait.isMale ? "He" : "She"), "portrait");
                        var job = jobs[p.occupation.Replace("Retired ", "")];
                        Check(p.age >= job.min && (p.age > job.max) == p.occupation.StartsWith("Retired "), "job");
                        Check(wishes.Contains(p.prompts[2]) && p.prompts.Count(jokers.Contains) <= 1, "prompts");
                        Check(p.answers.Length == 3 && p.answers.All(a => !string.IsNullOrWhiteSpace(a)), "answers");
                        Check(p.answers.Select((a, i) => a == $"speed-profile-{p.index + 1}-{i}").All(value => value),
                            "all card answers come from the relay");
                        string json = JsonUtility.ToJson(p);
                        Check(!json.Contains("primary") && !json.Contains("subjects") &&
                              JsonUtility.FromJson<DatingProfile>(json).FullName == p.FullName, "public profile");
                    }
                    AiConversation conversation = null;
                    Drain(table.Simulate(1, 2, null, value => conversation = value));
                    Check(conversation.messages.Select(m => m.senderIndex).SequenceEqual(new[] { 1, 2, 1, 2 }), "date");
                    string answer = null;
                    Drain(table.Reply(1, 0, Array.Empty<AiChatMessage>(), new[] { conversation }, line => answer = line));
                    Check(!string.IsNullOrWhiteSpace(answer) && SpeedEatingAI.TypingSeconds(answer, null) >= 1, "opener");
                    Check(answer == "speed-reply-8-0" && conversation.messages[0].text == "speed-date-7-0",
                        "generated opening and background exchange");
                    var turns = new List<AiChatMessage>();
                    foreach (var question in new[] { "Hi", "Tell me more?", "Do you remember me?", "What did I say?" })
                    {
                        turns.Add(new AiChatMessage { senderIndex = 0, text = question });
                        Drain(table.Reply(1, 0, turns, new[] { conversation }, line => answer = line));
                        Check(answer == $"speed-reply-{calls}-0", "never replace model output with a local line");
                        turns.Add(new AiChatMessage { senderIndex = 1, text = answer });
                    }
                    Check(calls == 12, "one request per conversational turn");
                    Check(SpeedEatingAI.TypingSeconds(new string('t', 240), "") <= 8.61f, "typing bound");
                }
            }
            finally { Random.state = state; }
        }

        static void CheckProfileResampling()
        {
            int calls = 0;
            var generator = new SpeedEatingAI(null)
            {
                TestTransport = (_, count) =>
                {
                    ++calls;
                    var lines = Enumerable.Range(0, count).Select(i => $"card-{calls}-{i}").ToArray();
                    if (calls == 2) lines[2] = "CARD 1.1!";
                    if (calls == 3) lines[1] = lines[0];
                    return lines;
                }
            };
            var cards = new List<DatingProfile>();
            Drain(generator.Generate(cards.Add));
            Check(calls == 8 && cards.Count == 6 && cards[0].answers[0] == "card-1-0" &&
                cards[1].answers[0] == "card-4-0", "resample only the repeated card");
        }

        static string[] Lines(TextAsset asset) => asset.text.Split('\n').Select(s => s.Trim()).Where(s => s != "").ToArray();

        static void Drain(IEnumerator routine)
        {
            int steps = 0;
            while (routine.MoveNext())
            {
                Check(++steps < 128, "unexpected model wait");
                if (routine.Current is IEnumerator nested) Drain(nested);
            }
        }

        static void Check(bool success, string label)
        {
            if (!success) throw new InvalidOperationException("Speed Eating character check failed: " + label);
        }
    }
}
