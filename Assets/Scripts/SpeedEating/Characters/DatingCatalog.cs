using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = UnityEngine.Random;

namespace CannibalCafe.SpeedEating
{
    public sealed class DatingCatalog : ScriptableObject
    {
        public PortraitDatabase portraits;
        public TextAsset maleNames, femaleNames, surnames, traits, occupations;
        public TextAsset primary, secondary;
        public TextAsset passionPrompts, opinionPrompts, jokerPrompts, lookingForPrompts;
        public TextAsset passions, opinions, lookingFor;

        internal DatingCharacter[] CreateTable()
        {
            var result = new DatingCharacter[6];
            var familyNames = Lines(surnames).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            var adjectives = Lines(traits).Skip(1).SelectMany(line => line.Split(',').Skip(1))
                .Select(s => s.Trim()).Where(s => s.Length > 0).Distinct().ToArray();
            var jobs = Lines(occupations).Skip(1).Select(line => line.Split(','))
                .Select(row => (title: row[0].Trim(), min: int.Parse(row[1]), max: int.Parse(row[2]))).ToList();
            var questions = new[] { Lines(passionPrompts), Lines(opinionPrompts), Lines(jokerPrompts), Lines(lookingForPrompts) };
            var subjects = new[] { Lines(passions), Lines(opinions), new[] { "" }, Lines(lookingFor) };
            var men = Lines(maleNames);
            var women = Lines(femaleNames);
            var voices = Lines(primary).Distinct().ToList();
            var accents = Lines(secondary).Distinct().ToList();
            var interests = subjects[0].Distinct().ToList();
            var wishes = questions[3].Distinct().ToList();
            var preferences = subjects[3].Distinct().ToList();
            var otherTopics = subjects[1].Distinct().ToList();
            var personal = questions[2].Distinct().ToList();
            int offset = Random.Range(0, 2);
            var leads = questions[0].Where(q => q.EndsWith(" about", StringComparison.Ordinal) ||
                q.EndsWith(" explain", StringComparison.Ordinal) || q == "I owe you the story of").Distinct().ToList();
            var debates = questions[1].Except(leads).Distinct().ToList();

            for (int i = 0; i < result.Length; i++)
            {
                var c = result[i] = new DatingCharacter();
                var p = c.Profile;
                p.index = i;
                int roll = Random.Range(0, 100);
                p.pronoun = roll < 49 ? "He" : roll < 98 ? "She" : "They";
                // Rejection sampling avoids a spike at the minimum age.
                do p.age = Mathf.RoundToInt(32f + 13f * Normal());
                while (p.age < 18 || p.age > 81);
                p.trait = Pick(adjectives);
                bool male = p.pronoun == "He" || (p.pronoun == "They" && Random.value < .5f);
                p.portrait = PortraitGenerator.Generate(portraits, male);
                p.name = Pick(male ? men : women);
                p.surname = Pick(familyNames);
                familyNames.Remove(p.surname);
                var job = Pick(jobs.Where(j => j.min <= p.age).ToList());
                p.occupation = p.age > job.max ? "Retired " + job.title.ToLowerInvariant() : job.title;
                c.Primary = Draw(voices);
                c.Secondary = Draw(accents);

                // Everyone needs something another person can actually ask
                // about. Rotate its position and keep the six voices distinct.
                int story = c.StorySlot = Random.Range(0, 2);
                string interest = c.Subjects[story] = Draw(interests);
                c.Topic = ConversationTopic.Find(interest);
                p.prompts[story] = Draw(leads);
                bool wildcard = (i + offset) % 2 == 0;
                p.prompts[1 - story] = wildcard ? Draw(personal) : Draw(debates);
                c.Subjects[1 - story] = wildcard ? "" : Draw(otherTopics);
                p.prompts[2] = Draw(wishes);
                c.Subjects[2] = Draw(preferences);
            }
            return result;
        }

        static string[] Lines(TextAsset asset) => asset.text.Split('\n').Select(s => s.Trim())
            .Where(s => s.Length > 0).ToArray();

        internal static T Pick<T>(IReadOnlyList<T> items) => items[Random.Range(0, items.Count)];

        static string Draw(List<string> items)
        {
            int index = Random.Range(0, items.Count);
            string value = items[index];
            items.RemoveAt(index);
            return value;
        }

        internal static float Normal() => Mathf.Sqrt(-2f * Mathf.Log(Mathf.Max(.000001f, Random.value))) *
            Mathf.Cos(2f * Mathf.PI * Random.value);
    }
}
