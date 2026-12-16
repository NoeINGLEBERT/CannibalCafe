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
        int current = -1;

        internal DinnerProfile(Transform panel)
        {
            this.panel = panel;
            anchor = panel.Find("Anchor");
            group = Group(panel);
            bio = panel.GetComponent<BioPanel>();
        }

        internal void Show(DatingProfile character)
        {
            group.alpha = 1;
            if (panel.gameObject.activeSelf && current == character.index) return;
            current = character.index;
            panel.gameObject.SetActive(true);
            // Keep the existing Read More and Close Bio animation and event bindings.
            if (bio.didStart) bio.SetStateInstant(false);
            Portrait(anchor, character);

            var namePanel = anchor.Find("NamePanel");
            var name = Label(namePanel, "NameText", character.FullName + ",");
            Label(namePanel, "AgeText", " " + character.age);
            Label(namePanel, "PronounTest", " " + character.pronoun);
            name.textWrappingMode = TextWrappingModes.NoWrap;
            Label(anchor, "PersonalityText", character.trait);
            Label(anchor, "OccupationText", character.occupation);

            for (int i = 0; i < 3; i++)
            {
                var prompt = anchor.Find("BioPanel/Prompts/PromptPanel" + (char)('A' + i));
                Label(prompt, "PromptText", character.prompts[i]);
                Label(prompt, "AnswerText", character.answers[i]);
            }
        }

        internal void SetAlpha(float alpha) => group.alpha = alpha;

        internal void Hide()
        {
            panel.gameObject.SetActive(false);
            current = -1;
        }
    }
}
