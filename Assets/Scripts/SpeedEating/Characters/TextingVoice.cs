using System;
using System.Linq;
using System.Text.RegularExpressions;

namespace CannibalCafe.SpeedEating
{
    // One small, playable cue goes to the person dealt this role. The other
    // seats only see the public answers and actual messages.
    internal static class TextingVoice
    {
        internal static string Cue(DatingCharacter actor) => actor.Primary switch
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

        internal static string TextingAnswer(DatingCharacter actor, bool verb) => actor.Primary switch
        {
            "Lowercase only" => verb ? "saves capital letters for emergencies" : "lowercase, even when i panic",
            "Overuse capitalisation" => verb ? "gets VERY invested in a tiny detail" : "stage whispers and the occasional SHOUT",
            "No punctuation" => verb ? "runs out of words before finding the full stop" : "one thought per line no full stops",
            "Repeating punctuation" => verb ? "asks for directions twice just in case??" : "a long pause and then WAIT WHAT??",
            "Letter repetition" => verb ? "spells a quick yes with six e's" : "one loooong vowel when I'm nervous",
            "Overuse abreviations" => verb ? "types see u tmrw instead of goodnight" : "omw before I've even found my shoes",
            "Overuse emojis" => verb ? "sends a tiny picture instead of a goodnight" : "the whole evening in three little pictures",
            "Phonetic spelling" => verb ? "asks whatcha doin' instead of saying hi" : "kinda like talkin' through a doorway",
            "Text faces instead of emojis" => verb ? "still turns a bad joke sideways :)" : "old chatroom manners, mostly ;)",
            "Overuse internet slang" => verb ? "calls a minor setback a plot twist" : "half a thought and a very specific meme",
            "Overly formal" => verb ? "writes a thank-you note after a good joke" : "a letter that happens to arrive instantly",
            _ => verb ? "presses send before the second proofread" : "fast thumbs, questionable spelling"
        };

        static readonly Regex Strong = new(@"\b(?!that\b|from\b|your\b|with\b|when\b|this\b|what\b|about\b)[a-z]{5,}\b", RegexOptions.IgnoreCase);
        static readonly Regex Stretch = new(@"\b(so|no|yes|too|really|very|best|good|first|last|only|long|way|like|back|ever|every|still|time|tiny|big|one|never|late|lost|secret|just|need|little|please|even|love|tell|wait)\b", RegexOptions.IgnoreCase);
        static readonly Regex Vowel = new("[aeiou]", RegexOptions.IgnoreCase);
        static readonly Regex Shorten = new(@"\b(you|your|are|before|tomorrow|about|right now|with|please|because|people|probably|someone|tonight|really|picture|favourite|message|today|for)\b", RegexOptions.IgnoreCase);
        static readonly Regex Typos = new(@"\b(the|your|they|just|when|that|with|about|from|what|this|would|could|first|never|last|think|have|only|really|always)\b", RegexOptions.IgnoreCase);
        static readonly string[] Emoji = { "😊", "🤔", "😅", "👀", "😌", "🙃" };
        static readonly string[] Faces = { ":)", ";)", ":D", ":P" };

        static string Abbreviate(System.Text.RegularExpressions.Match match) => match.Value.ToLowerInvariant() switch
        {
            "you" => "u", "your" => "ur", "are" => "r", "before" => "b4", "tomorrow" => "tmrw",
            "about" => "abt", "right now" => "rn", "with" => "w/", "please" => "pls", "because" => "bc",
            "people" => "ppl", "probably" => "prob", "someone" => "some1", "tonight" => "2nite",
            "really" => "rly", "picture" => "pic", "favourite" => "fave", "message" => "msg",
            "today" => "2day", "for" => "4", _ => match.Value
        };

        static string Swap(System.Text.RegularExpressions.Match match)
        {
            char[] chars = match.Value.ToCharArray();
            (chars[1], chars[2]) = (chars[2], chars[1]);
            return new string(chars);
        }

        // Give the card one recognizable sample of the voice even when a
        // short anecdote contains no words that lend themselves to that style.
        internal static string Story(DatingCharacter actor)
        {
            string detail = actor.Topic.Detail;
            string sample = Apply(actor, detail, actor.StorySlot, true);
            if (sample != detail) return sample;
            int choice = (actor.Profile.age + actor.Profile.index) % 3;
            return actor.Primary switch
            {
                "Letter repetition" => new[] { "the loooong story of ", "the biiig reveal behind ",
                    "the veeeery short version of " }[choice] + detail,
                "Overuse internet slang" => detail + new[] { " (yes, for real)", " — wild, I know", " (true story btw)" }[choice],
                "Phonetic spelling" => detail + new[] { " — ask me how it went down", " (ya had to be there)", " — wanna hear it?" }[choice],
                "Overuse abreviations" => detail + " if u have a sec",
                "Frequent misspelling" => detail + " (ask me waht happened next)",
                _ => sample
            };
        }

        // Respect existing cues from the model. A catchphrase appended to every
        // text would turn the person's voice into an identifier for the bots.
        internal static string Apply(DatingCharacter actor, string text, int turn, bool featured = false, bool subtle = false)
        {
            text = text.Trim();
            if (text.Length == 0) return text;
            int beat = (actor.Profile.index + actor.Profile.age + turn) % 4;
            if (beat == 2 && !featured && !text.EndsWith("?") && !text.Contains('“'))
            {
                text = actor.Secondary switch
                {
                    "Adds side comments in parentheses" => text.Replace(", honestly", " (honestly)"),
                    "Puts ordinary words in quotation marks" => text.Replace("good idea", "“good” idea"),
                    "Repeats words for emphasis or by accident" when !text.Contains("really really") =>
                        text.Replace("really ", "really really "),
                    "Uses hyperbole and exaggerations" => text.Replace("a long time", "a thousand years"),
                    _ => text
                };
            }
            if (text.Contains('“')) return text; // Keep quotations verbatim.
            if (actor.Primary == "Lowercase only") return text.ToLowerInvariant();
            bool expressive = !subtle && (featured || beat == 0 || beat == 2);
            switch (actor.Primary)
            {
                case "No punctuation":
                    return Regex.Replace(text, @"(?<!\d)[.,?!;:]+|[.,?!;:]+(?!\d)", "");
                case "Overuse capitalisation" when expressive && !Regex.IsMatch(text, @"\b[A-Z]{2,}\b"):
                    return Strong.Replace(text, m => m.Value.ToUpperInvariant(), 1);
                case "Repeating punctuation" when expressive && !Regex.IsMatch(text, @"[?!]{2}"):
                    return text.TrimEnd('.', '?', '!') + (text.EndsWith("?") ? "??" : "!!");
                case "Letter repetition" when expressive && !Regex.IsMatch(text, @"([aeiou])\1\1", RegexOptions.IgnoreCase):
                    return Stretch.Replace(text, m => Vowel.Replace(m.Value, "$0$0$0", 1), 1);
                case "Overuse abreviations":
                    return Shorten.Replace(text, Abbreviate, 2);
                case "Overuse emojis" when expressive && !text.Any(char.IsSurrogate):
                    return text.TrimEnd('.') + " " + Emoji[(actor.Profile.age + turn) % Emoji.Length];
                case "Phonetic spelling":
                    text = Regex.Replace(text, @"\bgoing to\b", "gonna", RegexOptions.IgnoreCase);
                    return Regex.Replace(text, @"\b([A-Za-z]{3,})ing\b", "$1in'");
                case "Text faces instead of emojis" when expressive && !Regex.IsMatch(text, @"[:;][)DP]"):
                    return text.TrimEnd('.') + " " + Faces[(actor.Profile.age + turn) % Faces.Length];
                case "Overuse internet slang":
                    return text.Replace("Really?", "For real?").Replace("not going to", "not gonna")
                        .Replace("I don't know", "No clue").Replace("I have to", "Gotta");
                case "Overly formal":
                    text = text.Replace("I'm ", "I am ").Replace("I'd ", "I would ").Replace("can't ", "cannot ")
                        .Replace("don't ", "do not ").Replace("you're ", "you are ");
                    return ".!?…".Contains(text.Last()) ? text : text + ".";
                case "Frequent misspelling" when !subtle && (featured || beat == 1):
                    return Typos.Replace(text, Swap, 1);
                default: return text;
            }
        }
    }
}
