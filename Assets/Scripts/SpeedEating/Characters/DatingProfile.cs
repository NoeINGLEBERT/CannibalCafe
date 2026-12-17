using System;

namespace CannibalCafe.SpeedEating
{
    // The only part of a character sent to other clients.
    [Serializable]
    public sealed class DatingProfile
    {
        public const int MinKg = 50, MaxKg = 100;
        public int index, age, meatKg;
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

        public object PublicInfo() => new
        {
            Profile.index, name = Profile.FullName, Profile.age, Profile.pronoun,
            Profile.trait, Profile.occupation, Profile.prompts, Profile.answers
        };

        public object Role() => new
        {
            profile = PublicInfo(), primary = Primary, secondary = Secondary, subjects = Subjects
        };
    }
}
