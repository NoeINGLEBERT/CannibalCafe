#if CANNIBALCAFE_TEST_PLAYER
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CannibalCafe.SpeedEating
{
    // Test builds run offline unless started with a unique, explicit network probe ID.
    public sealed class DinnerSmokeTest : MonoBehaviour
    {
        private bool failed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Run()
        {
            var lobby = FindFirstObjectByType<CafeLobby>();
            lobby.gameObject.AddComponent<DinnerSmokeTest>();
        }

        private IEnumerator Start()
        {
            Application.logMessageReceived += OnLog;
            string key = DinnerNetworkProbe.Id();
            var test = key != null ? DinnerNetworkProbe.Play(transform, key) :
                Application.platform == RuntimePlatform.Android ? MobileInput() : Play();
            while (!failed && test.MoveNext()) yield return test.Current;
            if (!failed) Debug.Log("DINNER SMOKE PASSED");
            Application.Quit(failed ? 1 : 0);
        }

        private void OnLog(string message, string trace, LogType type)
        {
            if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert) return;
            // PUN logs a recoverable socket timeout as an error before OnDisconnected.
            // Let the online scenario prove rejoin and finish both rounds.
            if (type == LogType.Error && message.StartsWith("Connection lost. OnStatusChanged to TimeoutDisconnect") &&
                GetComponent<DiningNetwork>()) return;
            failed = true;
            Application.Quit(1);
        }

        private static void Require(bool ok, string step)
        {
            if (!ok) throw new InvalidOperationException("Dinner smoke test: " + step);
        }

        // The Android QA player can exercise the device keyboard without a real
        // PlayFab account. Use only synthetic text. No input values are logged.
        private IEnumerator MobileInput()
        {
            yield return null;
            var view = GetComponent<CafeLobby>().CreateView();
            bool next = false, chat = false;
            var forms = new AccountView(transform, () => next = true, () => {}, () => chat = true);
            forms.Loading(false);
            yield return CafeSplash.Open(transform, false);
            forms.Show(AccountView.Page.Welcome);
            CafeMotion.Bind(transform);
            foreach (var field in transform.GetComponentsInChildren<TMP_InputField>(true))
            {
                string path = field.name;
                field.onSelect.AddListener(_ => Debug.Log($"DINNER INPUT {path} selected"));
                field.onDeselect.AddListener(_ => Debug.Log($"DINNER INPUT {path} deselected"));
                field.onEndEdit.AddListener(_ => Debug.Log($"DINNER INPUT {path} ended"));
                field.onSubmit.AddListener(_ => Debug.Log($"DINNER INPUT {path} submit"));
                field.onTouchScreenKeyboardStatusChanged.AddListener(s => Debug.Log($"DINNER INPUT {path} {s}"));
            }
            Debug.Log($"DINNER INPUT supported={TouchScreenKeyboard.isSupported} inPlace={TouchScreenKeyboard.isInPlaceEditingAllowed}");
            while (!next) yield return null;
            forms.Show(AccountView.Page.Create);
            while (!chat) yield return null;
            forms.Hide();
            var person = Resources.Load<DatingCatalog>("DatingCatalog").CreateTable()[0];
            view.Conversation(person.Profile, false);
            view.Send = s => view.Message(s, true);
            view.Message("Café? 😊 💜 🥐 🌹 🤔 👋🏾 👩‍🍳", false);
            yield return new WaitForSecondsRealtime(1);
            var row = transform.Find("SpeedEatingPanel/ChatPanel/Messages/Viewport/Content").GetChild(0);
            var label = row.Find("Background/Text").GetComponent<TMP_Text>();
            int visible = label.textInfo.characterInfo.Take(label.textInfo.characterCount).Count(glyph =>
                glyph.isVisible && glyph.elementType == TMP_TextElementType.Sprite &&
                glyph.topRight.y - glyph.bottomLeft.y > 10);
            Debug.Log($"DINNER INPUT emoji rendered={visible}/7");
            while (true) yield return null;
        }

        private void Click(string path)
        {
            Canvas.ForceUpdateCanvases();
            var target = transform.Find(path).GetComponent<Button>();
            Require(target.isActiveAndEnabled && target.IsInteractable(), path);
            var rect = (RectTransform)target.transform;
            var hits = new List<RaycastResult>();
            var pointer = new PointerEventData(EventSystem.current)
            {
                position = RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center))
            };
            EventSystem.current.RaycastAll(pointer, hits);
            Require(hits.Any() && hits[0].gameObject.GetComponentInParent<Button>() == target,
                $"Check raycast {path}: {string.Join(", ", hits.Select(h => h.gameObject.name))}");
            target.onClick.Invoke();
        }

        private static void Capture(string name)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            var canvas = FindFirstObjectByType<CafeLobby>().GetComponent<Canvas>();
            var camera = FindFirstObjectByType<Camera>();
            var image = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false);
            var target = RenderTexture.GetTemporary(Screen.width, Screen.height, 24);
            var prev = RenderTexture.active;
            camera.targetTexture = target;
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            Canvas.ForceUpdateCanvases();
            camera.Render();
            RenderTexture.active = target;
            image.ReadPixels(new Rect(0, 0, image.width, image.height), 0, 0);
            File.WriteAllBytes(Path.Combine(Application.dataPath, "..", name + ".png"), image.EncodeToPNG());
            RenderTexture.active = prev;
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.worldCamera = null;
            camera.targetTexture = null;
            RenderTexture.ReleaseTemporary(target);
            if (name == "victory" || name == "create" || name == "welcome")
            {
                var bottom = image.GetPixel(image.width / 2, 1);
                var cream = DinnerUI.Cream;
                Require(Mathf.Abs(bottom.r - cream.r) < .01f && Mathf.Abs(bottom.g - cream.g) < .01f &&
                        Mathf.Abs(bottom.b - cream.b) < .01f, name + " paper must reach the bottom edge");
            }
            if (name == "profile")
            {
                var edge = image.GetPixel(1, 1);
                var center = image.GetPixel(image.width / 2, 1);
                Require(Mathf.Abs(edge.r - center.r) < .01f && Mathf.Abs(edge.g - center.g) < .01f &&
                        Mathf.Abs(edge.b - center.b) < .01f, "profile must cover the chat gradient");
            }
            Destroy(image);
        }

        private IEnumerator Play()
        {
            yield return null;
            var canvas = GetComponent<CafeLobby>();
            bool validated = false;
            var forms = new AccountView(transform, () => validated = true, () => {}, () => validated = true);
            forms.Loading(false);
            StartCoroutine(CafeSplash.Open(transform, false));
            yield return new WaitForSecondsRealtime(1.33f);
            Capture("splash");
            yield return new WaitForSecondsRealtime(.65f);
            forms.Show(AccountView.Page.Welcome);
            yield return new WaitForSecondsRealtime(.66f);
            Capture("welcome");
            var email = transform.Find("AccountPanel/WelcomePanel/EmailInput").GetComponent<TMP_InputField>();
            EventSystem.current.SetSelectedGameObject(email.gameObject);
            email.ActivateInputField();
            yield return new WaitForSecondsRealtime(.28f);
            Require(!email.placeholder.gameObject.activeSelf && email.GetComponent<Outline>().enabled, "focused e-mail");
            Capture("focus");
            email.onSubmit.Invoke("");
            yield return new WaitForSecondsRealtime(.18f);
            Require(!validated && !email.isFocused && email.placeholder.gameObject.activeSelf, "e-mail dismiss");
            forms.Show(AccountView.Page.Create);
            yield return new WaitForSecondsRealtime(.6f);
            Click("AccountPanel/CreateAccountPanel/PasswordInput/Show");
            transform.Find("AccountPanel/CreateAccountPanel/UsernameInput").GetComponent<TMP_InputField>().onSubmit.Invoke("");
            transform.Find("AccountPanel/CreateAccountPanel/PasswordInput").GetComponent<TMP_InputField>().onSubmit.Invoke("");
            Require(!validated, "button-only account validation");
            Capture("create");
            yield return null;
            forms.Hide();

            const string testId = "SpeedEatingSmokeTest";
            PlayerPrefs.DeleteKey("SpeedEating.Tab." + testId);
            bool hosted = false, joined = false, left = false;
            var menu = new DiningMenu(transform, () => hosted = true, id => joined = id == "test", () => {});
            var view = canvas.CreateView();
            CafeMotion.Bind(transform);
            menu.Show(testId);
            yield return new WaitForSecondsRealtime(.55f);
            Capture("choice");
            Click("MainMenuPanel/TabChoicePanel/JoinTabButton");
            yield return null;
            Click("MainMenuPanel/MenuTabPanel/SearchChoicePanel/SpeedEatingChoiceButton");
            menu.Rooms(new Dictionary<string, string> { ["test"] = "Example" });
            yield return new WaitForSecondsRealtime(.52f);
            Capture("browse");
            yield return null;
            Click("MainMenuPanel/MenuTabPanel/SpeedEatingMenu/Scroll View/Viewport/Content/SpeedEatingJoinButton(Clone)");
            yield return new WaitForSecondsRealtime(.4f);
            Capture("join");
            yield return null;
            Click("MainMenuPanel/JoinPanel/OrderPopUp(Clone)/ContinueButton");
            Require(joined, "join");
            menu.SetBusy(false);
            Click("MainMenuPanel/TabsPanel/ProfileTabButton");
            yield return new WaitForSecondsRealtime(.4f);
            Capture("settings");
            Click("MainMenuPanel/TabsPanel/HostTabButton");
            yield return null;
            const string host = "MainMenuPanel/HostTabPanel/";
            const string speed = host + "DiningOptions/ButtonPanel/SpeedEatingRoomButton/";
            const string two = host + "DinnerCreation/ButtonPanel/CreateTwoPlayerRoomButton/";
            Click(speed + "CreateButton");
            yield return new WaitForSecondsRealtime(.4f);
            Capture("host");
            yield return null;
            Click(speed + "DropdownPanel/ConfirmButton");
            yield return null;
            Click(two + "CreateButton");
            yield return new WaitForSecondsRealtime(.4f);
            Capture("two");
            yield return null;
            Click(two + "DropdownPanel/ConfirmButton");
            Require(hosted, "host");
            menu.Hide();

            int now = 0, me = -1;
            int seatHere = Environment.GetCommandLineArgs().Contains("-asGuest") ? 1 : 0;
            int other = 1 - seatHere;
            SeatUpdate local = null, guest = null;
            DinnerHost table = null;
            var client = new DinnerClient(view, () => left = true, (version, intent, value, text) =>
            {
                table.Handle(seatHere, version, intent, value, text);
                return true;
            });
            table = new DinnerHost(this, null, () => now, () => {}, (seat, update) =>
            {
                string json = JsonUtility.ToJson(update);
                var copy = JsonUtility.FromJson<SeatUpdate>(json);
                if (seat == other) guest = copy;
                else
                {
                    local = copy;
                    if (seatHere == 1) Require(client.AcceptRemote(json), "guest snapshot");
                    else client.Accept(copy);
                }
            }, (seat, version, text, sent) =>
            {
                if (seat == seatHere) client.Message(version, text, sent);
            }, (seat, version, writing) =>
            {
                if (seat == seatHere) client.Indicate(version, writing);
            });
            table.Start(1);
            table.UpdatePlayers(2);
            for (int i = 0; i < 80 && local.completed != 6; i++) yield return null;
            Require(local.completed == 6, "profiles");
            const string game = "SpeedEatingPanel/";
            const string ready = game + "LobbyPanel/ReadyButton";
            Click(ready);
            Click(ready);
            Click(ready);
            table.Handle(other, guest.version, Intent.Ready, 1, null);
            Require(local.phase == Stage.Reservation && guest.profile != local.profile, "reservation");
            me = local.profile;
            yield return new WaitForSecondsRealtime(.65f);
            Capture("reservation");
            yield return null;
            Click(game + "SpeedEatingVillagerPanel/Anchor/ReadMoreButton");
            yield return new WaitForSecondsRealtime(.9f);
            Capture("bio");
            yield return null;
            Click(game + "SpeedEatingVillagerPanel/Anchor/BioPanel/CloseBioButton");
            yield return new WaitForSecondsRealtime(.9f);
            Click(ready);
            table.Handle(other, guest.version, Intent.Ready, 1, null);
            for (int round = 0; round < 2; round++)
            {
                for (int i = 0; i < 5; i++)
                {
                    Require(local.phase == Stage.Reveal && guest.phase == Stage.Reveal, "reveal");
                    client.Tick(now);
                    yield return null;
                    now += 30000;
                    table.Tick();
                    client.Tick(now);
                    Require(local.phase == Stage.Chat, "chat");
                    Require(local.deadline - now == 60000, "60 second chat");
                    yield return new WaitForSecondsRealtime(.45f);
                    Click(game + "ChatPanel/LikePanel/LikeButton");
                    Require(!transform.Find(game + "ChatPanel/LikePanel/DislikeButton").gameObject.activeSelf, "hide dislike");
                    if (i == 0)
                    {
                        Click(game + "ChatPanel/LikePanel/LikeButton");
                        Click(game + "ChatPanel/LikePanel/DislikeButton");
                        Require(!transform.Find(game + "ChatPanel/LikePanel/LikeButton").gameObject.activeSelf, "hide like");
                        Click(game + "ChatPanel/ProfileButton");
                        yield return new WaitForSecondsRealtime(.56f);
                        Capture("profile");
                        transform.Find(game + "ChatPanel/RevealPanel").GetComponent<Button>().onClick.Invoke();
                        yield return new WaitForSecondsRealtime(.45f);
                    }
                    transform.Find(game + "ChatPanel/MessageInput").GetComponent<TMP_InputField>().text = "Hello there!";
                    Click(game + "ChatPanel/SendButton");
                    if (guest.profile == me)
                    {
                        var messages = transform.Find(game + "ChatPanel/Messages/Viewport/Content");
                        table.Handle(other, guest.version, Intent.Typing, 1, null);
                        yield return new WaitForSecondsRealtime(.38f);
                        Require(messages.Find("Typing")?.gameObject.activeSelf == true, "incoming typing");
                        Capture("typing");
                        table.Handle(other, guest.version, Intent.Message, 0, "Hi, how is your evening going?");
                        Require(!messages.Find("Typing"), "stop typing on message");
                        var input = transform.Find(game + "ChatPanel/MessageInput").GetComponent<TMP_InputField>();
                        Click(game + "ChatPanel/EmojiButton");
                        yield return new WaitForSecondsRealtime(.27f);
                        Capture("emoji");
                        transform.Find(game + "ChatPanel/EmojiTray").GetChild(0).GetComponent<Button>().onClick.Invoke();
                        Require(input.text == "😊", "emoji in message");
                        input.text = "I was thinking about the menu 😀 " + string.Concat(Enumerable.Repeat("Something sweet? ", 7));
                        Click(game + "ChatPanel/SendButton");
                        Require(messages.childCount == 3 && ((RectTransform)messages.GetChild(2)).rect.height > 155,
                            "message layout");
                        yield return new WaitForSecondsRealtime(.36f);
                        Capture("chat");
                        input.text = "Unsent draft";
                        bool hadLike = transform.Find(game + "ChatPanel/LikePanel/LikeButton").gameObject.activeSelf;
                        table.Pause(true);
                        now += 72000;
                        table.Tick();
                        Require(local.phase == Stage.Chat, "background grace");
                        table.Pause(false);
                        table.Resync();
                        yield return null;
                        Require(local.deadline - now == 60000 && messages.childCount == 3, "resume messages and timer");
                        Require(input.text == "Unsent draft", "preserve draft locally");
                        Require(local.vote == (hadLike ? 1 : -1) &&
                            transform.Find(game + "ChatPanel/LikePanel/LikeButton").gameObject.activeSelf == hadLike &&
                            transform.Find(game + "ChatPanel/LikePanel/DislikeButton").gameObject.activeSelf != hadLike,
                            "resume selected vote");
                        input.text = "";
                        table.Handle(other, guest.version, Intent.Message, 0, "Café? 😊 💜 🥐 🌹 🤔");
                        yield return new WaitForSecondsRealtime(.32f);
                        Capture("more-emoji");
                    }
                    else
                    {
                        for (int step = 0; step < 14; step++)
                        {
                            now += 200;
                            table.Tick();
                            yield return null;
                        }
                    }
                    now = local.deadline - 1;
                    table.Tick();
                    Require(local.phase == Stage.Chat, "chat before boundary");
                    yield return null;
                    now++;
                    table.Tick();
                }
                Require(local.phase == Stage.Order && local.cooldown == (round == 0), "order");
                yield return new WaitForSecondsRealtime(.78f);
                Capture("orders");
                yield return null;
                int opponent = guest.choices.Except(local.choices).Single();
                int target = local.choices.Except(guest.choices).Single();
                Require(opponent == me, "personal contact lists");
                var contacts = transform.Find(game + "OrderPanel/Contacts/Viewport/Content");
                contacts.GetChild(Array.IndexOf(local.choices, target)).GetComponent<Button>().onClick.Invoke();
                yield return new WaitForSecondsRealtime(.45f);
                Capture("popup");
                yield return null;
                if (round == 0)
                {
                    Click(game + "OrderPanel/OrderPopUp/BackButton");
                    Click(game + "OrderPanel/SkipButton");
                }
                else Click(game + "OrderPanel/OrderPopUp/ContinueButton");
                table.Pause(true);
                now += 8000;
                table.Pause(false);
                table.Resync();
                Require(local.phase == Stage.Order && local.waiting && !guest.waiting &&
                    transform.Find(game + "CheckPanel/WaitingText").gameObject.activeInHierarchy,
                    "resume after placing an order");
                table.Handle(other, guest.version, Intent.Order, -1, null);
                Require(local.phase == Stage.Check, "receipt");
                yield return new WaitForSecondsRealtime(1.05f);
                var check = transform.Find(game + "CheckPanel").GetComponent<DinnerCheck>();
                check.OnDrag(new PointerEventData(EventSystem.current) { pressPosition = new Vector2(Screen.width, 0) });
                yield return new WaitForSecondsRealtime(3.1f);
                Capture("check");
                yield return null;
                Click(game + "CheckPanel/ContinueButton");
                yield return new WaitForSecondsRealtime(1f);
                table.Resync();
                Require(local.phase == Stage.Check && local.waiting && !guest.waiting &&
                    transform.Find(game + "CheckPanel/WaitingText").gameObject.activeInHierarchy,
                    "resume after confirming the check");
                table.Handle(other, guest.version, Intent.Continue, 0, null);
            }
            Require(local.phase == Stage.Victory && guest.profile == me, "victory");
            yield return new WaitForSecondsRealtime(.95f);
            Capture("victory");
            yield return null;
            Click(game + "VictoryPanel/SkipButton");
            Require(left, "leave");
            client.Reset();
            menu.Show(testId);
            Require(transform.Find(host + "DiningOptions").gameObject.activeInHierarchy, "remembered tab");
            PlayerPrefs.DeleteKey("SpeedEating.Tab." + testId);
        }
    }
}
#endif
