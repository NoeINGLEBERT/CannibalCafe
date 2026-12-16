using System;

namespace CannibalCafe.SpeedEating
{
    // The only part of a character sent to other clients.
    [Serializable]
    public sealed class DatingProfile
    {
        public int index, age;
        public string name, surname, pronoun, trait, occupation;
        public PortraitData portrait;
        public string[] prompts = new string[3];
        public string[] answers = new string[3];
        public string FullName => name + " " + surname;
    }

    internal sealed class DatingCharacter
    {
        public readonly DatingProfile Profile = new();
        public readonly string[] Subjects = new string[3];
        public string Primary, Secondary;
        public ConversationTopic Topic;
        public int StorySlot;

        public object PublicInfo() => new
        {
            Profile.index, name = Profile.FullName, Profile.age, Profile.pronoun,
            Profile.trait, Profile.occupation, Profile.prompts, Profile.answers
        };

        public object Role(bool drafting = false)
        {
            var subjects = Subjects;
            if (Topic != null)
            {
                subjects = (string[])Subjects.Clone();
                subjects[StorySlot] = drafting ? Topic.Interest + " — " + Topic.Detail
                    : Topic.Interest + ". If asked “" + Topic.Question + "” my answer is “" + Topic.Answer + "”";
            }
            return new { profile = PublicInfo(), primary = Primary, secondary = Secondary, subjects };
        }
    }
}
