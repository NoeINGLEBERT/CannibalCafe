namespace CannibalCafe.SpeedEating
{
    // One small, playable cue goes to the person dealt this role. The other
    // seats only see the public answers and actual messages.
    internal static class TextingVoice
    {
        internal static string Cue(DatingCharacter actor)
        {
            string cue = WritingHint(actor.Primary);
            int joker = System.Array.IndexOf(actor.Profile.prompts, "Two truths and a lie");
            return joker < 0 ? cue : $"{cue}  ·  Lie #{actor.Subjects[joker]}";
        }

        static string WritingHint(string primary) => primary switch
        {
            "Lowercase only" => "write in lowercase. even names.",
            "Overuse capitalisation" => "Pick ONE word to emphasise.",
            "No punctuation" => "Keep it short and skip punctuation",
            "Repeating punctuation" => "Double up when excited!!",
            "Letter repetition" => "Stretch a vowel when you reaaally mean it.",
            "Overuse abreviations" => "Keep it short. Use u, rn or tmrw.",
            "Overuse emojis" => "Let an emoji do some of the talking.",
            "Phonetic spelling" => "Write it how you'd say it out loud.",
            "Text faces instead of emojis" => "Try a little sideways smile :)",
            "Overuse internet slang" => "Keep it casual. Slang in small doses.",
            "Overly formal" => "Be courteous. Use complete sentences.",
            "Frequent misspelling" => "Type fast. Let the odd typo slip.",
            _ => "Stay in character."
        };
    }
}
