using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using static UnityEngine.Object;

namespace CannibalCafe.SpeedEating
{
    internal sealed class DiningMenu
    {
        private static readonly Color Ink = new Color32(33, 1, 36, 255);
        private static readonly Color Red = new Color32(217, 42, 64, 255);
        private static readonly string[] Tabs = { "Host", "Menu", "Orders", "Profile" };
        private readonly Transform root, host, menu, grid, choice;
        private readonly GameObject template, joinOverlay;
        private readonly TMP_Text joinName, notice, empty;
        private readonly Button confirm, logout, create;
        private readonly Dictionary<string, GameObject> cards = new();
        private string tabKey, selected;
        private bool busy;
        private float hideNotice;
        private int currentTab = -1;

        public DiningMenu(Transform canvas, Action hostRoom, Action<string> joinRoom, Action signOut)
        {
            root = canvas.Find("MainMenuPanel");
            host = root.Find("HostTabPanel");
            menu = root.Find("MenuTabPanel");
            choice = root.Find("TabChoicePanel");

            Bind(choice, "HostTabButton", () => Select(0));
            Bind(choice, "JoinTabButton", () => Select(1));
            for (int i = 0; i < Tabs.Length; i++)
            {
                int index = i;
                Bind(root, "TabsPanel/" + Tabs[i] + "TabButton", () => Select(index));
            }

            ConfigureOption("DiningOptions/ButtonPanel/SpeedEatingRoomButton", () => Dinner(true));
            ConfigureOption("DiningOptions/ButtonPanel/MatchwaiterCutRoomButton", null);
            create = ConfigureOption("DinnerCreation/ButtonPanel/CreateTwoPlayerRoomButton", () => hostRoom());
            ConfigureOption("DinnerCreation/ButtonPanel/CreateThreePlayerRoomButton", null);
            ConfigureOption("DinnerCreation/ButtonPanel/CreateFourPlayerRoomButton", null);
            Bind(host, "DinnerCreation/BackButton", () => Dinner(false));
            Bind(menu, "SearchChoicePanel/SpeedEatingChoiceButton", () => Browse(true));
            Bind(menu, "LookingForBanner/MenuSettingsButton", () => Browse(false));
            menu.Find("LookingForBanner/BannerText/GameModeText").GetComponent<TMP_Text>().color = Red;
            var unavailable = menu.Find("SearchChoicePanel/MatchwaiterChoiceButton").gameObject.AddComponent<CanvasGroup>();
            unavailable.alpha = .5f;
            unavailable.blocksRaycasts = false;
            unavailable.interactable = false;
            grid = menu.Find("SpeedEatingMenu/Scroll View/Viewport/Content");
            template = grid.Find("SpeedEatingJoinButton").gameObject;
            template.SetActive(false);
            // Some text boxes extend into the next grid row. Only the tile should receive taps.
            foreach (var graphic in template.GetComponentsInChildren<Graphic>(true))
                graphic.raycastTarget = graphic.gameObject == template;

            // The supplied scene has a join tile but no confirmation window. Reuse its
            // order dialog and the very same tile here, before the order view binds it.
            joinOverlay = new GameObject("JoinPanel", typeof(RectTransform), typeof(Image));
            canvas.GetComponent<CafeNavigation>().Back += Back;
            var overlay = (RectTransform)joinOverlay.transform;
            overlay.SetParent(root, false);
            overlay.anchorMin = Vector2.zero;
            overlay.anchorMax = Vector2.one;
            canvas.GetComponent<CafeLobby>().FitJoinShade(overlay);
            joinOverlay.GetComponent<Image>().color = new Color(0, 0, 0, .6f);
            var dialog = (RectTransform)Instantiate(canvas.Find("SpeedEatingPanel/OrderPanel/OrderPopUp"), overlay);
            dialog.gameObject.SetActive(true);
            Center(dialog, 680, 720, 0);
            dialog.Find("Title").GetComponent<TMP_Text>().text = "Join this dinner?";
            dialog.Find("Text").gameObject.SetActive(false);
            Center((RectTransform)dialog.Find("BackButton"), 80, 80, 300, -285);
            Bind(dialog, "BackButton", CloseJoin);
            confirm = Bind(dialog, "ContinueButton", () => { if (!busy && selected != null) joinRoom(selected); });
            confirm.GetComponentInChildren<TMP_Text>(true).text = "Join";
            Center((RectTransform)confirm.transform, 375, 75, -280);
            var preview = Instantiate(template, dialog);
            preview.SetActive(true);
            Center((RectTransform)preview.transform, 215, 340, 0);
            preview.GetComponent<Image>().color = new Color32(242, 242, 230, 255);
            preview.GetComponent<Image>().raycastTarget = false;
            preview.GetComponent<Button>().enabled = false;
            joinName = Username(preview);
            CloseJoin();

            var profile = root.Find("ProfileTabPanel");
            logout = Instantiate(canvas.Find("SpeedEatingPanel/OrderPanel/SkipButton").GetComponent<Button>(), profile);
            logout.name = "LogOutButton";
            logout.GetComponentInChildren<TMP_Text>(true).text = "Log out";
            Center((RectTransform)logout.transform, 480, 90, -260);
            logout.onClick.AddListener(() => signOut());
            void Preference(string name, float y, Func<string> caption, Action toggle)
            {
                var button = Instantiate(logout, profile);
                button.name = name;
                Center((RectTransform)button.transform, 480, 90, y);
                var text = button.GetComponentInChildren<TMP_Text>(true);
                text.text = caption();
                button.onClick.AddListener(() =>
                {
                    toggle();
                    text.text = caption();
                });
            }
            Preference("AudioButton", 8, () => CafeMotion.Muted ? "Sound off" : "Sound on", CafeMotion.ToggleSound);
            Preference("MotionButton", -116, () => CafeMotion.Reduced ? "Reduced motion" : "Full motion", CafeMotion.ToggleMotion);
            profile.Find("Placeholder").gameObject.SetActive(false);
            var profileLabel = profile.Find("Title").GetComponent<TMP_Text>();
            profileLabel.text = "Preferences";
            Center(profileLabel.rectTransform, 650, 114, 165);
            var label = root.Find("OrdersTabPanel/Placeholder").GetComponent<TMP_Text>();
            empty = Instantiate(label, menu.Find("SpeedEatingMenu"));
            empty.name = "EmptyList";
            Center(empty.rectTransform, 650, 200, 80);
            empty.text = "No dinners available yet";
            empty.fontSize = 42;
            notice = Instantiate(label, root);
            notice.name = "Status";
            notice.raycastTarget = false;
            notice.color = Red;
            notice.alignment = TextAlignmentOptions.Center;
            notice.enableAutoSizing = true;
            notice.fontSizeMax = 32;
            notice.fontSizeMin = 22;
            notice.rectTransform.anchorMin = notice.rectTransform.anchorMax = new Vector2(.5f, 0);
            notice.rectTransform.pivot = new Vector2(.5f, .5f);
            notice.rectTransform.sizeDelta = new Vector2(730, 78);
            notice.rectTransform.anchoredPosition = new Vector2(0, 185);
            notice.gameObject.SetActive(false);
        }

        private static void Center(RectTransform rect, float width, float height, float y, float x = 0)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one * .5f;
            rect.sizeDelta = new Vector2(width, height);
            rect.anchoredPosition = new Vector2(x, y);
        }

        private static Button Bind(Transform parent, string path, UnityAction action)
        {
            var button = parent.Find(path).GetComponent<Button>();
            button.onClick.AddListener(action);
            return button;
        }

        private Button ConfigureOption(string path, UnityAction action)
        {
            var dropdown = host.Find(path).GetComponent<DropdownButton>();
            // Old serialized callbacks point at Matchwaiter's disabled LobbyFlowManager.
            dropdown.onValidate = new UnityEvent();
            if (action != null) dropdown.onValidate.AddListener(action);
            var button = dropdown.transform.Find("DropdownPanel/ConfirmButton");
            if (action == null)
            {
                foreach (var b in dropdown.transform.Find("DropdownPanel").GetComponentsInChildren<Button>(true))
                    b.interactable = false;
                if (button != null) button.GetComponentInChildren<TMP_Text>(true).text = "Currently off Menu";
            }
            return button != null ? button.GetComponent<Button>() : null;
        }

        public void Show(string accountId)
        {
            SetBusy(false);
            root.gameObject.SetActive(true);
            currentTab = -1;
            CafeMotion.Turn();
            tabKey = "SpeedEating.Tab." + accountId;
            Select(PlayerPrefs.GetInt(tabKey, -1));
        }

        public void Hide()
        {
            CloseJoin();
            root.gameObject.SetActive(false);
            Rooms(new Dictionary<string, string>());
        }

        private void Select(int index)
        {
            if (busy) return;
            CloseJoin();
            bool valid = index >= 0 && index < Tabs.Length;
            int previous = currentTab;
            currentTab = index;
            choice.gameObject.SetActive(!valid);
            root.Find("TabsPanel").gameObject.SetActive(valid);
            for (int i = 0; i < Tabs.Length; i++)
            {
                string tab = Tabs[i] + "Tab";
                root.Find(tab + "Panel").gameObject.SetActive(i == index);
                var button = root.Find("TabsPanel/" + tab + "Button");
                button.Find(tab + "Icon").GetComponent<Image>().color =
                    button.Find(tab + "Name").GetComponent<TMP_Text>().color = i == index ? Red : Ink;
            }
            if (!valid)
            {
                CafeMotion.Rise(choice.Find("HostTabButton"), .08f, -55);
                CafeMotion.Rise(choice.Find("JoinTabButton"), .16f, -55);
                return;
            }
            if (index == 0) Dinner(false, false);
            if (index == 1) Browse(false, false);
            if (index != previous)
            {
                if (previous != -1) CafeMotion.Sound(Cue.Page, .7f);
                CafeMotion.Rise(root.Find(Tabs[index] + "TabPanel"), 0, 0, 1, .3f, index > previous ? 85 : -85);
                CafeMotion.Pop(root.Find("TabsPanel/" + Tabs[index] + "TabButton/" + Tabs[index] + "TabIcon"));
            }
            PlayerPrefs.SetInt(tabKey, index);
            PlayerPrefs.Save();
        }

        private void Dinner(bool creating, bool animate = true)
        {
            host.Find("DiningOptions").gameObject.SetActive(!creating);
            host.Find("DinnerCreation").gameObject.SetActive(creating);
            if (!animate) return;
            CafeMotion.Sound(Cue.Paper, .75f);
            var page = host.Find(creating ? "DinnerCreation" : "DiningOptions");
            CafeMotion.Rise(page, 0, 0, 1, .32f, creating ? 100 : -100);
            float delay = .04f;
            foreach (Transform item in page.Find("ButtonPanel"))
                CafeMotion.Rise(item, delay += .055f, 0, .93f);
        }

        private void Browse(bool browsing, bool animate = true)
        {
            menu.Find("SpeedEatingMenu").gameObject.SetActive(browsing);
            menu.Find("LookingForBanner").gameObject.SetActive(browsing);
            menu.Find("SearchChoicePanel").gameObject.SetActive(!browsing);
            if (!animate) return;
            CafeMotion.Sound(Cue.Page);
            CafeMotion.Rise(menu.Find(browsing ? "SpeedEatingMenu" : "SearchChoicePanel"), 0, -48);
            if (browsing) CafeMotion.Rise(menu.Find("LookingForBanner"), .035f, 48);
        }

        private static TMP_Text Username(GameObject card)
        {
            var label = card.transform.Find("Username").GetComponent<TMP_Text>();
            label.richText = false;
            label.enableAutoSizing = true;
            label.fontSizeMin = 18;
            label.fontSizeMax = 36;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Ellipsis;
            label.rectTransform.sizeDelta = new Vector2(190, 48);
            return label;
        }

        public void Rooms(Dictionary<string, string> rooms)
        {
            foreach (string key in cards.Keys.Except(rooms.Keys).ToArray())
            {
                Destroy(cards[key]);
                cards.Remove(key);
            }
            foreach (var entry in rooms)
            {
                string id = entry.Key;
                if (!cards.TryGetValue(id, out GameObject card))
                {
                    cards[id] = card = Instantiate(template, grid);
                    card.GetComponent<Button>().onClick.AddListener(() =>
                    {
                        if (busy || !cards.ContainsKey(id)) return;
                        selected = id;
                        joinName.text = Username(card).text;
                        joinOverlay.SetActive(true);
                        CafeMotion.Sound(Cue.Paper);
                        CafeMotion.Rise(joinOverlay.transform.GetChild(0), 0, -66, .89f, .34f, bounce: true);
                    });
                    card.SetActive(true);
                    CafeMotion.Bind(card.transform);
                    CafeMotion.Rise(card.transform, .035f * Mathf.Min(cards.Count, 6), 0, .81f, .35f, bounce: true);
                }
                Username(card).text = entry.Value;
                if (selected == id) joinName.text = entry.Value;
            }
            if (selected != null && !rooms.ContainsKey(selected) && !busy)
            {
                CloseJoin();
                Notice("This dinner is no longer available.");
            }
            empty.gameObject.SetActive(cards.Count == 0);
        }

        private void CloseJoin()
        {
            selected = null;
            joinOverlay.SetActive(false);
        }

        void Back()
        {
            if (busy || !root.gameObject.activeInHierarchy) return;
            if (joinOverlay.activeInHierarchy) { CloseJoin(); return; }
            if (currentTab == 1 && menu.Find("SpeedEatingMenu").gameObject.activeInHierarchy)
            {
                Browse(false);
                return;
            }
            if (currentTab != 0) return;
            foreach (var dropdown in host.GetComponentsInChildren<DropdownButton>())
            {
                var group = dropdown.transform.Find("DropdownPanel").GetComponent<CanvasGroup>();
                if (!group || !group.interactable) continue;
                dropdown.ForceClose();
                return;
            }
            if (host.Find("DinnerCreation").gameObject.activeInHierarchy) Dinner(false);
        }

        public void SetBusy(bool waiting)
        {
            busy = waiting;
            confirm.interactable = create.interactable = logout.interactable = !busy;
            if (!busy) CloseJoin();
        }

        public void Notice(string text)
        {
            notice.text = text;
            notice.gameObject.SetActive(true);
            CafeMotion.Rise(notice.transform, 0, -18);
            hideNotice = Time.unscaledTime + 4f;
        }

        public void Tick()
        {
            if (notice.gameObject.activeSelf && Time.unscaledTime >= hideNotice)
                notice.gameObject.SetActive(false);
        }
    }
}
