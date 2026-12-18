using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CannibalCafe.SpeedEating
{
    // Available even on keyboards without an emoji key. Each face is in the bundled EmojiOne sheet.
    internal sealed class DinnerReactions
    {
        static readonly string[] Faces = { "😊", "😂", "😍", "😎", "😉", "😋", "😅", "😁", "😃", "😆", "🤣", "😀" };
        readonly TMP_InputField input;
        readonly RectTransform tray;
        readonly Button toggle;
        readonly Vector2 inset;
        int caret;

        internal DinnerReactions(TMP_InputField input)
        {
            this.input = input;
            inset = input.textViewport.offsetMax - Vector2.right * 82;
            input.textViewport.offsetMax = inset;
            // Keep the picker outside the TMP parent so a tap cannot reopen the native keyboard.
            var parent = input.transform.parent;
            var button = CafeMotion.Paper(parent, "EmojiButton", Color.clear);
            button.anchorMin = button.anchorMax = new Vector2(.5f, 0);
            button.sizeDelta = new Vector2(90, 100);
            button.anchoredPosition = new Vector2(192, 140);
            toggle = Face(button, "😊", 46);
            tray = CafeMotion.Paper(parent, "EmojiTray", DinnerUI.Ink);
            tray.anchorMin = tray.anchorMax = new Vector2(.5f, 0);
            tray.sizeDelta = new Vector2(612, 204);
            tray.anchoredPosition = new Vector2(-60, 315);
            var trayImage = tray.GetComponent<Image>();
            trayImage.sprite = input.image.sprite;
            trayImage.type = Image.Type.Sliced;
            trayImage.pixelsPerUnitMultiplier = 10;
            trayImage.raycastTarget = true;
            var grid = tray.gameObject.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(94, 88);
            grid.childAlignment = TextAnchor.MiddleCenter;
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 6;
            foreach (string value in Faces)
            {
                var cell = CafeMotion.Paper(tray, "Face", Color.clear);
                Face(cell, value, 50).onClick.AddListener(() => Insert(value));
            }
            toggle.onClick.AddListener(() =>
            {
                if (tray.gameObject.activeSelf) { Close(); return; }
                input.DeactivateInputField();
                if (caret < 0 || caret > input.text.Length) caret = input.text.Length;
                tray.gameObject.SetActive(true);
                CafeMotion.Rise(tray, 0, -25, .92f, .22f);
            });
            input.onSelect.AddListener(_ => Close());
            input.onValueChanged.AddListener(s => caret = s.Length);
            Close();
        }

        internal void Track()
        {
            if (input.isFocused) caret = input.stringPosition;
        }

        Button Face(RectTransform parent, string value, float size)
        {
            var label = Object.Instantiate(input.textComponent, parent);
            label.rectTransform.anchorMin = Vector2.zero;
            label.rectTransform.anchorMax = Vector2.one;
            label.rectTransform.offsetMin = label.rectTransform.offsetMax = Vector2.zero;
            label.margin = Vector4.zero;
            label.enabled = true;
            label.raycastTarget = false;
            label.enableAutoSizing = false;
            label.fontSize = size;
            label.overflowMode = TextOverflowModes.Overflow;
            label.alignment = TextAlignmentOptions.Center;
            label.color = Color.white;
            label.text = value;
            var button = parent.gameObject.AddComponent<Button>();
            var image = parent.GetComponent<Image>();
            image.raycastTarget = true;
            button.targetGraphic = image;
            return button;
        }

        void Insert(string value)
        {
            var text = input.text;
            if (text.Length + value.Length > input.characterLimit) return;
            int at = Mathf.Clamp(caret, 0, text.Length);
            if (at < text.Length && char.IsLowSurrogate(text[at])) at++;
            input.text = text.Insert(at, value);
            caret = at + value.Length;
            input.stringPosition = caret;
            CafeMotion.Pop(toggle.transform);
            Close();
            input.GetComponentInParent<CafeNavigation>().Focus(input);
        }

        internal void Enable(bool writing, bool sending)
        {
            toggle.gameObject.SetActive(writing);
            var position = new Vector2(sending ? 103 : 192, 140);
            var rect = (RectTransform)toggle.transform;
            if (rect.anchoredPosition != position)
            {
                rect.anchoredPosition = position;
                input.textViewport.offsetMax = inset - Vector2.right * (sending ? 89 : 0);
                input.ForceLabelUpdate();
            }
            if (!writing) Close();
        }

        internal void Close() => tray.gameObject.SetActive(false);
    }
}
