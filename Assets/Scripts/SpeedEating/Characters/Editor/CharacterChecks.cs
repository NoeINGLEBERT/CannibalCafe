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
                var jokers = Lines(catalog.jokerPrompts);
                var wishes = Lines(catalog.lookingForPrompts);
                var jobs = Lines(catalog.occupations).Skip(1).Select(line => line.Split(','))
                    .ToDictionary(row => row[0].Trim(), row => (min: int.Parse(row[1]), max: int.Parse(row[2])),
                        StringComparer.OrdinalIgnoreCase);
                for (int seed = 0; seed < 64; seed++)
                {
                    var table = new SpeedEatingAI(null);
                    var cast = new List<DatingProfile>();
                    Drain(table.Generate(cast.Add));
                    Check(cast.Select(p => p.index).SequenceEqual(Enumerable.Range(0, 6)), "cast");
                    Check(cast.Select(p => p.surname).Distinct().Count() == 6, "duplicate surname");
                    foreach (var p in cast)
                    {
                        Check(p.age >= 18 && p.age <= 81, "age");
                        Check(p.pronoun == "They" || p.pronoun == (p.portrait.isMale ? "He" : "She"), "portrait");
                        var job = jobs[p.occupation.Replace("Retired ", "")];
                        Check(p.age >= job.min && (p.age > job.max) == p.occupation.StartsWith("Retired "), "job");
                        Check(wishes.Contains(p.prompts[2]) && p.prompts.Count(jokers.Contains) <= 1, "prompts");
                        Check(p.answers.Length == 3 && p.answers.All(a => !string.IsNullOrWhiteSpace(a)), "answers");
                        Check(p.answers.All(a => a.Length <= 240 && !a.StartsWith("tbh ") && !a.StartsWith("ngl ")),
                            "no automatic slang prefix");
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
                    var turns = new List<AiChatMessage>();
                    foreach (string question in new[] { "Hi", "What's your job?", "How old are you?", "Any music?" })
                    {
                        turns.Add(new AiChatMessage { senderIndex = 0, text = question });
                        Drain(table.Reply(1, 0, turns, null, line => answer = line));
                        Check(!turns.Any(t => t.text == answer) && answer.Length <= 280, "new contextual answer");
                        turns.Add(new AiChatMessage { senderIndex = 1, text = answer });
                    }
                    Check(turns[5].text.Contains(cast[1].age.ToString()), "remember age");
                    Check(new[] { "Jungle", "Blondie", "Prince", "Nina Simone", "Chet Baker", "Sade" }
                        .Any(name => turns[7].text.IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0),
                        "give a concrete music recommendation");
                    foreach (string prompt in new[] { "What do you like doing after work?", "Coffee after work?" })
                    {
                        var question = new AiChatMessage { senderIndex = 0, text = prompt };
                        Drain(table.Reply(1, 0, new[] { question }, null, line => answer = line));
                        Check(!answer.Contains("Long day today") && !answer.StartsWith(cast[1].occupation + "."),
                              "after work is not a request for a job title");
                    }
                    Check(SpeedEatingAI.TypingSeconds(new string('t', 240), "") <= 8.61f, "typing bound");
                }
            }
            finally { Random.state = state; }
        }

        static string[] Lines(TextAsset asset) => asset.text.Split('\n').Select(s => s.Trim()).Where(s => s != "").ToArray();

        static void Drain(IEnumerator routine)
        {
            while (routine.MoveNext())
                if (routine.Current is IEnumerator nested) Drain(nested);
        }

        static void Check(bool success, string label)
        {
            if (!success) throw new InvalidOperationException("Speed Eating character check failed: " + label);
        }
    }
}
