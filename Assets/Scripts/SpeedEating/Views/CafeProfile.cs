using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static CannibalCafe.SpeedEating.DinnerUI;
using static UnityEngine.Object;

namespace CannibalCafe.SpeedEating
{
    // The local diner's card is separate from the fictional role dealt at each table.
    // No e-mail, chat content, PlayFab ticket or identification number is displayed.
    internal sealed class CafeProfile
    {
        [Serializable]
        sealed class Record
        {
            public int portrait, dinners, meatKg, wins;
        }

        const int Portraits = 16;
        readonly RectTransform panel;
        readonly PortraitRenderer portrait;
        readonly TMP_Text nickname, dinners, meat, wins;
        readonly TMP_FontAsset heading, body, display;
        readonly Sprite solid, thin;
        readonly Button logout;
        readonly Action drawSound, drawMotion;
        readonly Color muted = new Color32(104, 78, 91, 255);
        string key;
        Record record;

        internal CafeProfile(Transform canvas, Action leave)
        {
            var root = canvas.Find("MainMenuPanel");
            panel = (RectTransform)root.Find("ProfileTabPanel");
            Place(panel, 0, 68, 724, 1340);
            foreach (Transform child in panel) child.gameObject.SetActive(false);
            heading = At<TMP_Text>(panel, "Title").font;
            display = At<TMP_Text>(panel, "Placeholder").font;
            body = At<TMP_Text>(canvas, "AccountPanel/WelcomePanel/UserConditionsText").font;
            solid = At<Image>(root, "TabsPanel").sprite;
            thin = At<Image>(root, "MenuTabPanel/LookingForBanner/MenuSettingsButton").sprite;
            var arrow = At<Image>(canvas, "SpeedEatingPanel/OrderPanel/OrderPopUp/BackButton").sprite;

            Header("My profile", 622, 47, 300);
            var border = Shape(panel, "Portrait rim", 0, 414, 282, 282, Red, 141);
            var plate = Shape(border, "Mount", 0, 0, 272, 272, Cream, 136);
            portrait = Instantiate(At<PortraitRenderer>(canvas, "SpeedEatingPanel/ChatPanel/ProfileButton/Portrait"), plate);
            portrait.name = "Portrait";
            // The art layers in a portrait use a 500-unit canvas. Scale that
            // canvas as a whole instead of inheriting the tiny chat icon scale.
            Place((RectTransform)portrait.transform, 0, 0, 500, 500);
            portrait.transform.localScale = Vector3.one * .508f;
            portrait.gameObject.SetActive(true);
            foreach (int side in new[] { -1, 1 })
            {
                var control = ActionButton(side < 0 ? "PreviousPortrait" : "NextPortrait",
                    side * 251, 414, 92, 92, Color.white, 46, () => Choose(side));
                var icon = CafeMotion.Paper(control.transform, "Arrow", Red);
                icon.GetComponent<Image>().sprite = arrow;
                Place(icon, 0, 0, 55, 55);
                if (side > 0) icon.localScale = new Vector3(-1, 1, 1);
            }
            nickname = Text(panel, "DisplayName", "", display, 65, Ink, 0, 213, 657, 84);

            var stats = Shape(panel, "Dinner history", 0, 63, 650, 172, Ink, 36);
            TMP_Text Score(int x, string label)
            {
                var counter = Text(stats, label, "0", display, 62, Cream, x, 30, x == 0 ? 216 : 174, 76);
                Text(stats, label + " label", label, body, 32, Cream, x, -40, 184, 48);
                return counter;
            }
            dinners = Score(-220, "Dinners");
            meat = Score(0, "Meat");
            wins = Score(220, "Wins");
            foreach (int x in new[] { -118, 118 })
                Rule(stats, x, 0, 2, 94, new Color32(152, 100, 120, 255));
            Text(panel, "Meat rule", "Gain what you order. Lose your weight if eaten.", body, 27, muted, 0, -60, 654, 38);
            Text(panel, "Local", "Saved on this device", body, 23, muted, 0, -95, 550, 35);
            Header("Preferences", -153, 39, 344);
            drawSound = Toggle("AudioButton", "Sound", -232, () => !CafeMotion.Muted, CafeMotion.ToggleSound);
            Volume("Music", -322, true);
            Volume("Effects", -412, false);
            drawMotion = Toggle("MotionButton", "Reduced motion", -502, () => CafeMotion.Reduced, CafeMotion.ToggleMotion);
            logout = ActionButton("LogOutButton", 0, -608, 416, 86, Red, 23, leave, outline: true);
            Text(logout.transform, "Label", "Log out", display, 50, Red, 0, 0, 375, 78);
        }

        internal void Load(string account, string displayName)
        {
            key = "SpeedEating.Profile." + account;
            nickname.text = string.IsNullOrWhiteSpace(displayName) ? "Guest" : displayName;
            string saved = PlayerPrefs.GetString(key, "");
            record = null;
            if (saved.Length != 0)
            {
                try { record = JsonUtility.FromJson<Record>(saved); }
                catch (ArgumentException) { /* A damaged local card must not block login. */ }
            }
            record ??= new Record();
            record.portrait = Mathf.Clamp(record.portrait, 0, Portraits - 1);
        }

        internal void Open()
        {
            ShowPortrait();
            dinners.text = record.dinners.ToString();
            meat.text = $"{record.meatKg} kg";
            meat.color = record.meatKg < 0 ? new Color32(255, 156, 162, 255) : Cream;
            wins.text = record.wins.ToString();
            drawSound();
            drawMotion();
            CafeMotion.Rise(nickname.transform, .05f, -12, 1);
            CafeMotion.Rise(dinners.transform.parent, .09f, -20, .97f);
        }

        internal void SetBusy(bool waiting) => logout.interactable = !waiting;

        internal void Completed(int meatDelta, bool won)
        {
            if (record == null) return;
            record.dinners++;
            record.meatKg += meatDelta;
            if (won) record.wins++;
            Save();
        }

        void Save()
        {
            PlayerPrefs.SetString(key, JsonUtility.ToJson(record));
            PlayerPrefs.Save();
        }

        void Choose(int direction)
        {
            record.portrait = (record.portrait + direction + Portraits) % Portraits;
            ShowPortrait();
            Save();
            CafeMotion.Sound(Cue.Paper, .55f);
        }

        void ShowPortrait()
        {
            // Stable options across launches without affecting the random deal.
            var state = UnityEngine.Random.state;
            PortraitData face;
            try
            {
                UnityEngine.Random.InitState(18607 + record.portrait * 739);
                face = PortraitGenerator.Generate(portrait.database, record.portrait % 2 == 0);
            }
            finally { UnityEngine.Random.state = state; }
            face.hasEyes = face.hasMouth = true;
            face.backgroundRedness = .78f;
            portrait.RenderFull(face);
            CafeThumbnail.Bind(portrait);
            CafeMotion.Pop(portrait.transform, .91f);
        }

        void Volume(string name, int y, bool music)
        {
            var row = Shape(panel, name, 0, y, 650, 80, Color.white, 22);
            var caption = Text(row, "Label", name, body, 34, Ink, -228, 0, 134, 64);
            caption.alignment = TextAlignmentOptions.MidlineLeft;
            var value = Text(row, "Value", "", body, 31, muted, 244, 0, 108, 64);
            value.alignment = TextAlignmentOptions.MidlineRight;

            var hit = CafeMotion.Paper(row, "Volume", Color.clear);
            Place(hit, 6, 0, 352, 80);
            hit.GetComponent<Image>().raycastTarget = true;
            var track = Shape(hit, "Track", 0, 0, 302, 12, new Color32(232, 220, 223, 255), 6);
            var fill = Shape(track, "Fill", 0, 0, 0, 0, Red, 6);
            var knob = Shape(track, "Knob", 0, 0, 42, 30, Red, 21);
            Shape(knob, "Centre", 0, 0, 19, 19, Color.white, 10);
            var slider = hit.gameObject.AddComponent<CafeVolumeSlider>();
            slider.targetGraphic = knob.GetComponent<Image>();
            slider.navigation = new Navigation { mode = Navigation.Mode.Explicit };
            slider.transition = Selectable.Transition.None;
            slider.minValue = 0;
            slider.maxValue = 100;
            slider.wholeNumbers = true;
            slider.fillRect = fill;
            slider.handleRect = knob;
            slider.previewEffect = !music;
            slider.SetValueWithoutNotify(music ? CafeMotion.Music : CafeMotion.Effects);
            value.text = $"{(int)slider.value}%";
            slider.onValueChanged.AddListener(v =>
            {
                CafeMotion.SetVolume(music, (int)v);
                value.text = $"{(int)v}%";
            });
        }

        Action Toggle(string name, string label, int y, Func<bool> enabled, Action toggle)
        {
            Action refresh = null;
            var button = ActionButton(name, 0, y, 650, 80, Color.white, 22, () =>
            {
                toggle();
                refresh();
            });
            var caption = Text(button.transform, "Label", label, body, 36, Ink, -87, 0, 416, 68);
            caption.alignment = TextAlignmentOptions.MidlineLeft;
            var value = Text(button.transform, "State", "", body, 32, Red, 131, 0, 86, 62);
            var track = Shape(button.transform, "Switch", 242, 0, 99, 55, Red, 27);
            var dot = Shape(track, "Knob", 0, 0, 41, 41, Color.white, 20);
            refresh = () =>
            {
                bool on = enabled();
                value.text = on ? "On" : "Off";
                value.color = on ? Red : muted;
                track.GetComponent<Image>().color = on ? Red : muted;
                dot.anchoredPosition = Vector2.right * (on ? 22 : -22);
            };
            return refresh;
        }

        Button ActionButton(string name, int x, int y, int w, int h, Color color,
            int r, Action pressed, bool outline = false)
        {
            var rect = Shape(panel, name, x, y, w, h, color, r, outline);
            var button = rect.gameObject.AddComponent<Button>();
            var image = rect.GetComponent<Image>();
            image.raycastTarget = true;
            button.targetGraphic = image;
            button.onClick.AddListener(() => pressed());
            return button;
        }

        RectTransform Shape(Transform parent, string name, float x, float y, float w, float h,
            Color color, float r, bool outline = false)
        {
            var rect = CafeMotion.Paper(parent, name, color);
            Place(rect, x, y, w, h);
            var image = rect.GetComponent<Image>();
            image.sprite = outline ? thin : solid;
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = 256 / r;
            return rect;
        }

        void Header(string title, int y, int size, int width)
        {
            Text(panel, title, title, heading, size, Ink, 0, y, width, 78);
            int length = (650 - width) / 2 - 20;
            foreach (int side in new[] { -1, 1 })
                Rule(panel, side * (325 - length / 2), y, length, 2, Red);
        }

        static void Rule(Transform parent, int x, int y, int w, int h, Color color) =>
            Place(CafeMotion.Paper(parent, "Rule", color), x, y, w, h);

        static TMP_Text Text(Transform parent, string name, string value, TMP_FontAsset font, int size,
            Color color, float x, float y, float width, float height)
        {
            var text = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TMP_Text>();
            text.transform.SetParent(parent, false);
            Place(text.rectTransform, x, y, width, height);
            text.raycastTarget = text.richText = text.parseCtrlCharacters = false;
            text.font = font;
            text.fontSize = text.fontSizeMax = size;
            text.fontSizeMin = Mathf.Min(23, size);
            text.enableAutoSizing = true;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Ellipsis;
            text.alignment = TextAlignmentOptions.Center;
            text.color = color;
            text.text = value;
            return text;
        }

        static void Place(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one * .5f;
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(width, height);
        }
    }
}
