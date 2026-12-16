using TMPro;
using UnityEngine;
using static CannibalCafe.SpeedEating.DinnerUI;

namespace CannibalCafe.SpeedEating
{
    internal sealed class DinnerProfile
    {
        readonly Transform panel, anchor;
        readonly CanvasGroup group;
        readonly BioPanel bio;
        readonly DinnerEmoji emoji;
        int current = -1;

        internal DinnerProfile(Transform panel, DinnerEmoji emoji)
        {
            this.panel = panel;
            this.emoji = emoji;
            anchor = panel.Find("Anchor");
            group = Group(panel);
            bio = panel.GetComponent<BioPanel>();
            At<UnityEngine.UI.Button>(anchor, "ReadMoreButton").onClick.AddListener(() =>
            {
                CafeMotion.Sound(Cue.Paper);
                if (CafeMotion.Reduced) bio.SetStateInstant(true);
                int i = 0;
                foreach (Transform item in anchor.Find("BioPanel/Prompts"))
                    CafeMotion.Rise(item, .31f + i++ * .06f, 0, .945f, .31f);
            });
            At<UnityEngine.UI.Button>(anchor, "BioPanel/CloseBioButton").onClick.AddListener(() =>
            {
                if (CafeMotion.Reduced) bio.SetStateInstant(false);
                CafeMotion.Sound(Cue.Page);
            });
        }

        internal void Show(DatingProfile character, string voice = null)
        {
            group.alpha = 1;
            if (panel.gameObject.activeSelf && current == character.index) return;
            current = character.index;
            panel.gameObject.SetActive(true);
            CafeMotion.Rise(panel, .025f, -40, .9f, .38f, bounce: true, fade: false);
            CafeMotion.Rise(anchor.Find("NamePanel"), .13f, -14, 1f);
            CafeMotion.Rise(anchor.Find("PersonalityText"), .17f, -14, 1f);
            CafeMotion.Rise(anchor.Find("OccupationText"), .205f, -14, 1f);
            // Keep the existing Read More and Close Bio animation and event bindings.
            if (bio.didStart) bio.SetStateInstant(false);
            Portrait(anchor, character);

            var namePanel = anchor.Find("NamePanel");
            var name = Label(namePanel, "NameText", character.FullName + ",");
            Label(namePanel, "AgeText", " " + character.age);
            Label(namePanel, "PronounTest", " " + character.pronoun);
            name.textWrappingMode = TextWrappingModes.NoWrap;
            bool own = !string.IsNullOrWhiteSpace(voice);
            var trait = Label(anchor, "PersonalityText", own
                ? $"{character.trait}  ·  {character.occupation}" : character.trait);
            var occupation = Label(anchor, "OccupationText", own ? "Your voice   " + voice : character.occupation);
            trait.textWrappingMode = occupation.textWrappingMode = TextWrappingModes.NoWrap;

            for (int i = 0; i < 3; i++)
            {
                var prompt = anchor.Find("BioPanel/Prompts/PromptPanel" + (char)('A' + i));
                Label(prompt, "PromptText", character.prompts[i]);
                var answer = At<TMP_Text>(prompt, "AnswerText");
                answer.emojiFallbackSupport = true;
                Label(prompt, "AnswerText", emoji.Prepare(answer, character.answers[i]));
            }
        }

        internal void SetAlpha(float alpha) => group.alpha = alpha;

        internal bool Collapse()
        {
            if (!panel.gameObject.activeInHierarchy) return false;
            var close = At<UnityEngine.UI.Button>(anchor, "BioPanel/CloseBioButton");
            if (!close.isActiveAndEnabled || !close.IsInteractable()) return false;
            close.onClick.Invoke();
            return true;
        }

        internal void Hide()
        {
            panel.gameObject.SetActive(false);
            current = -1;
        }
    }
}
