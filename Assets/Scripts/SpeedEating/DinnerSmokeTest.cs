#if CANNIBALCAFE_TEST_PLAYER
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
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
            // Diagnostic players can run alongside each other on a developer's
            // desktop. Keep them silent without changing any saved preferences.
            AudioListener.volume = 0f;
            AudioListener.pause = true;
            var lobby = FindFirstObjectByType<CafeLobby>();
            lobby.gameObject.AddComponent<DinnerSmokeTest>();
        }

        private IEnumerator Start()
        {
            Application.logMessageReceived += OnLog;
            string key = DinnerNetworkProbe.Id();
            var test = key != null ? DinnerNetworkProbe.Play(transform, key) :
                Environment.GetCommandLineArgs().Contains("-cafeLoop") ? MusicLoop() :
                Environment.GetCommandLineArgs().Contains("-cafeDates") ? DinnerConversationProbe.Run(this) :
                Application.platform == RuntimePlatform.Android ? MobileInput() :
                Environment.GetCommandLineArgs().Contains("-cafeGoogleUi") ? GooglePanel() : Play();
            while (!failed && test.MoveNext()) yield return test.Current;
            if (!failed) Debug.Log("DINNER SMOKE PASSED");
            Application.Quit(failed ? 1 : 0);
        }

        IEnumerator MusicLoop()
        {
            yield return null;
            var source = GetComponents<AudioSource>().Single(s => s.loop);
            Require(source.clip && source.clip.channels == 2 && source.clip.frequency == 48000, "stereo soundtrack");
            // Advance this source's sample cursor silently, leaving every other source paused.
            Require(AudioListener.pause && AudioListener.volume == 0, "test listener muted");
            source.mute = true;
            source.ignoreListenerPause = true;
            source.timeSamples = source.clip.samples - source.clip.frequency;
            source.Play();
            float stop = Time.realtimeSinceStartup + 4;
            int last = 0;
            while (Time.realtimeSinceStartup < stop)
            {
                int current = source.timeSamples;
                Require(source.mute && AudioListener.volume == 0, "muted mixer");
                if (last > source.clip.samples - source.clip.frequency && current < source.clip.frequency && current > 0)
                {
                    Require(source.isPlaying, "music still playing");
                    source.Stop();
                    Debug.Log($"DINNER MUSIC LOOP PASSED {last} -> {current} of {source.clip.samples}");
                    yield break;
                }
                if (current > 0) last = current;
                yield return null;
            }
            throw new InvalidOperationException("No music loop detected, last frame " + last);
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
            bool next = false, create = false, chat = false;
            var forms = new AccountView(transform, signup => { create = signup; next = true; }, null, () => chat = true);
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
            forms.Show(create ? AccountView.Page.Create : AccountView.Page.Login);
            while (!chat) yield return null;
            forms.Hide();
            var people = Resources.Load<DatingCatalog>("DatingCatalog").CreateTable();
            view.Conversation(people[0].Profile, people[1].Profile, TextingVoice.Cue(people[1]), false);
            view.Send = s => { view.Message(s, true); return true; };
            CheckEmojiDraft(transform.Find("SpeedEatingPanel/ChatPanel/MessageInput").GetComponent<TMP_InputField>());
            view.Message("Café? 😊 💜 🥐 🌹 🤔 👋🏾 👩‍🍳 ☕️ ❤️ 😊️", false);
            yield return new WaitForSecondsRealtime(1);
            var row = transform.Find("SpeedEatingPanel/ChatPanel/Messages/Viewport/Content").GetChild(0);
            var label = row.Find("Background/Text").GetComponent<TMP_Text>();
            int visible = label.textInfo.characterInfo.Take(label.textInfo.characterCount).Count(glyph =>
                glyph.isVisible && glyph.elementType == TMP_TextElementType.Sprite &&
                glyph.topRight.y - glyph.bottomLeft.y > 10);
            CheckEmojiLabel(label);
            Debug.Log($"DINNER INPUT emoji rendered={visible}/10");
            while (true) yield return null;
        }

        static void CheckEmojiLabel(TMP_Text label)
        {
            label.ForceMeshUpdate();
            var glyphs = label.textInfo.characterInfo.Take(label.textInfo.characterCount);
            Require(!glyphs.Any(g => g.character == '\u25a1' || g.character == '\ufffd'), "emoji replacement glyph");
            Require(glyphs.Count(g => g.isVisible) >= 3, "emoji visible");
        }

        static void CheckEmojiDraft(TMP_InputField input)
        {
            const string sample = "☕️ ❤️ 😊️";
            var previous = input.text;
            input.text = sample;
            input.ForceLabelUpdate();
            CheckEmojiLabel(input.textComponent);
            var display = input.textComponent.textPreprocessor.PreprocessText(sample);
            Require(display.Length == sample.Length && input.text == sample, "preserve emoji draft and caret offsets");
            input.text = previous;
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

        internal static void Capture(string name)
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
            if (name == "splash") Require(image.GetPixel(2, 2).maxColorComponent < .01f, "black splash");
            if (name == "create" || name == "welcome")
            {
                var bottom = image.GetPixel(image.width / 2, 1);
                var cream = DinnerUI.Cream;
                Require(Mathf.Abs(bottom.r - cream.r) < .01f && Mathf.Abs(bottom.g - cream.g) < .01f &&
                        Mathf.Abs(bottom.b - cream.b) < .01f, name + " paper must reach the bottom edge");
            }
            if (name == "victory" || name == "defeat" || name == "draw")
            {
                var edge = image.GetPixel(1, 1);
                var center = image.GetPixel(image.width / 2, 1);
                Require(center.r > .08f && center.g < .08f && center.b > .1f &&
                    Mathf.Abs(edge.r - center.r) < .02f && Mathf.Abs(edge.b - center.b) < .02f,
                    "wine gradient must reach both bottom corners");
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

        Keyboard keys;

        // Check the optional file next to the executable and both cancellation
        // paths. No browser opens and no request is sent to Google.
        IEnumerator GooglePanel()
        {
            yield return null;
            Require(GoogleIdentity.Load() != null, "desktop settings file");
            int calls = 0;
            AccountView forms = null;
            forms = new AccountView(transform, _ => calls++, () =>
                forms.WaitingForGoogle(() => forms.WaitingForGoogle(null)), () => calls++);
            forms.Loading(false);
            forms.Show(AccountView.Page.Welcome);
            CafeMotion.Bind(transform);
            yield return new WaitForSecondsRealtime(.55f);
            Capture("google-configured");
            const string page = "AccountPanel/WelcomePanel/";
            var button = transform.Find(page + "ContinueGoogleButton");
            var email = transform.Find(page + "EmailInput").GetComponent<TMP_InputField>();
            email.text = "demo@example.invalid";
            Click(page + "ContinueGoogleButton");
            yield return new WaitForSecondsRealtime(.37f);
            Require(!button.gameObject.activeInHierarchy && !email.gameObject.activeInHierarchy, "Google pending");
            Capture("google-pending");
            Click(page + "CancelGoogleButton");
            Require(button.gameObject.activeInHierarchy && email.gameObject.activeInHierarchy, "cancel by button");
            yield return null; // Unity registers the re-enabled graphics before the next input frame.
            Click(page + "ContinueGoogleButton");
            yield return Hit(Key.Escape);
            Require(button.gameObject.activeInHierarchy && email.text == "demo@example.invalid" && calls == 0,
                "Google cancellation preserved e-mail");
            if (keys != null) InputSystem.RemoveDevice(keys);
            Debug.Log("DINNER DESKTOP GOOGLE PANEL PASSED");
        }

        IEnumerator Hit(Key key, bool shift = false)
        {
            if (keys == null) keys = InputSystem.AddDevice<Keyboard>();
            var down = shift ? new KeyboardState(key, Key.LeftShift) : new KeyboardState(key);
            InputSystem.QueueStateEvent(keys, down);
            yield return null;
            yield return null;
            InputSystem.QueueStateEvent(keys, new KeyboardState());
            yield return new WaitForSecondsRealtime(.18f);
        }

        private IEnumerator Play()
        {
            yield return null;
            var canvas = GetComponent<CafeLobby>();
            int advanced = 0, submissions = 0;
            AccountView forms = null;
            forms = new AccountView(transform, signup =>
            {
                advanced++;
                if (!AccountRules.ValidEmail(forms.Email)) forms.Error("Enter a valid e-mail address", badEmail: true);
                else forms.Show(signup ? AccountView.Page.Create : AccountView.Page.Login);
            }, null, () => submissions++);
            forms.Loading(false);
            CafeMotion.Bind(transform);
            StartCoroutine(CafeSplash.Open(transform, false));
            yield return new WaitForSecondsRealtime(1.33f);
            Capture("splash");
            yield return new WaitForSecondsRealtime(.65f);
            forms.Show(AccountView.Page.Welcome);
            yield return new WaitForSecondsRealtime(.66f);
            Require(canvas.Surface || SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null,
                "rounded surface shader supported");
            Capture("welcome");
            const string welcome = "AccountPanel/WelcomePanel/";
            const string signup = "AccountPanel/CreateAccountPanel/";
            var email = transform.Find(welcome + "EmailInput").GetComponent<TMP_InputField>();
            Require(!transform.Find(welcome + "ContinueGoogleButton").gameObject.activeSelf &&
                transform.Find(welcome + "CreateByEmailButton").gameObject.activeInHierarchy, "fallback account buttons");
            yield return new WaitForSecondsRealtime(.8f);
            Capture("still");
            EventSystem.current.SetSelectedGameObject(email.gameObject);
            email.ActivateInputField();
            yield return new WaitForSecondsRealtime(.095f);
            Capture("focus-in");
            yield return new WaitForSecondsRealtime(.22f);
            Require(!email.placeholder.gameObject.activeSelf && (!canvas.Surface ||
                email.GetComponent<CafeContour>().Focus > .99f), "focused e-mail");
            Capture("focus");
            yield return Hit(Key.Tab);
            Require(advanced == 0 && !email.isFocused && email.placeholder.gameObject.activeSelf &&
                EventSystem.current.currentSelectedGameObject == transform.Find(welcome + "ContinueEmailButton").gameObject,
                "Tab moves without submitting");
            Capture("tab");
            yield return Hit(Key.Tab, true);
            Require(email.isFocused, "Shift+Tab goes back");
            email.text = "incomplete";
            yield return Hit(Key.Enter);
            Require(advanced == 1 && email.isFocused && email.GetComponent<CafeField>().Invalid, "invalid e-mail refocused");
            Capture("invalid");
            email.text = "demo@example.invalid";
            yield return Hit(Key.Enter);
            var password = transform.Find("AccountPanel/LoginPanel/PasswordInput").GetComponent<TMP_InputField>();
            Require(advanced == 2 && forms.Current == AccountView.Page.Login && password.isFocused &&
                submissions == 0, "Enter goes to login once");
            yield return new WaitForSecondsRealtime(.32f);
            Capture("login");
            password.text = "dummy value";
            yield return Hit(Key.NumpadEnter);
            Require(submissions == 1, "keypad Enter submits login once");
            yield return Hit(Key.Escape);
            Require(forms.Current == AccountView.Page.Welcome && email.isFocused &&
                forms.Email == "demo@example.invalid" && password.text == "", "Escape keeps e-mail and forgets password");
            yield return new WaitForSecondsRealtime(.38f);
            EventSystem.current.SetSelectedGameObject(null);
            yield return null;
            Require(advanced == 2, "click away never submits");
            yield return Hit(Key.Tab, true);
            yield return Hit(Key.Space);
            yield return new WaitForSecondsRealtime(.6f);
            var username = transform.Find(signup + "UsernameInput").GetComponent<TMP_InputField>();
            password = transform.Find(signup + "PasswordInput").GetComponent<TMP_InputField>();
            Require(advanced == 3 && username.isFocused, "Space on create account starts with username");
            Capture("create");
            username.text = "Jo";
            yield return Hit(Key.Enter);
            Require(username.isFocused && username.GetComponent<CafeField>().Invalid, "short name refocused");
            username.text = "Joanne";
            yield return Hit(Key.Enter);
            Require(password.isFocused && submissions == 1, "Enter after name advances without submitting");
            password.text = "Example!1234";
            Click(signup + "PasswordInput/Show");
            Require(password.inputType != TMP_InputField.InputType.Password, "show password");
            Click(signup + "PasswordInput/Show");
            Require(password.inputType == TMP_InputField.InputType.Password, "mask password");
            yield return Hit(Key.Enter);
            Require(submissions == 2, "create submitted once");
            forms.Show(AccountView.Page.Welcome);
            yield return new WaitForSecondsRealtime(.52f);
            bool canceled = false;
            forms.WaitingForGoogle(() => { canceled = true; forms.WaitingForGoogle(null); });
            Require(!email.gameObject.activeInHierarchy, "browser waiting page");
            yield return Hit(Key.Escape);
            Require(canceled && email.gameObject.activeInHierarchy && forms.Email == "demo@example.invalid",
                "escape cancels sign-in");
            Debug.Log("DINNER KEYS account passed");
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            yield return GoogleDesktopChecks.Run();
#endif
            yield return null;
            forms.Hide();

            // Separate test players can run at different window sizes at once.
            string testId = "SpeedEatingSmokeTest" + Guid.NewGuid().ToString("N");
            bool hosted = false, joined = false, left = false;
            var menu = new DiningMenu(transform, () => hosted = true, id => joined = id == "test", () => {});
            var view = canvas.CreateView();
            CafeMotion.Bind(transform);
            menu.Show(testId, "Sylvian");
            yield return new WaitForSecondsRealtime(.55f);
            Capture("choice");
            Click("MainMenuPanel/TabChoicePanel/JoinTabButton");
            yield return null;
            Click("MainMenuPanel/MenuTabPanel/SearchChoicePanel/SpeedEatingChoiceButton");
            menu.Rooms(new Dictionary<string, string> { ["test"] = "Example" });
            yield return new WaitForSecondsRealtime(.52f);
            var tile = transform.Find("MainMenuPanel/MenuTabPanel/SpeedEatingMenu/Scroll View/Viewport/Content/SpeedEatingJoinButton(Clone)");
            Require(tile.Find("Time").GetComponent<TMP_Text>().text == "15min+", "revised duration on room card");
            Capture("browse");
            yield return null;
            Click("MainMenuPanel/MenuTabPanel/SpeedEatingMenu/Scroll View/Viewport/Content/SpeedEatingJoinButton(Clone)");
            yield return new WaitForSecondsRealtime(.4f);
            Capture("join");
            var shade = (RectTransform)transform.Find("MainMenuPanel/JoinPanel");
            Require(RectTransformUtility.RectangleContainsScreenPoint(shade, Vector2.zero)
                && RectTransformUtility.RectangleContainsScreenPoint(shade, new Vector2(Screen.width, Screen.height)),
                "invitation backdrop covers the entire screen");
            yield return null;
            yield return Hit(Key.Tab);
            Require(EventSystem.current.currentSelectedGameObject.transform.IsChildOf(transform.Find("MainMenuPanel/JoinPanel")),
                "Tab stays inside confirmation dialog");
            yield return Hit(Key.Escape);
            Require(!transform.Find("MainMenuPanel/JoinPanel").gameObject.activeSelf && !joined, "Escape cancels invitation");
            Click("MainMenuPanel/MenuTabPanel/SpeedEatingMenu/Scroll View/Viewport/Content/SpeedEatingJoinButton(Clone)");
            yield return new WaitForSecondsRealtime(.42f);
            Click("MainMenuPanel/JoinPanel/OrderPopUp(Clone)/ContinueButton");
            Require(joined, "join");
            menu.SetBusy(false);
            Click("MainMenuPanel/TabsPanel/ProfileTabButton");
            yield return new WaitForSecondsRealtime(.4f);
            const string personal = "MainMenuPanel/ProfileTabPanel/";
            const string modes = "MainMenuPanel/MenuTabPanel/";
            Require(transform.Find(personal + "DisplayName").GetComponent<TMP_Text>().text == "Sylvian", "profile name");
            var music = transform.Find(personal + "Music/Volume").GetComponent<Slider>();
            var effects = transform.Find(personal + "Effects/Volume").GetComponent<Slider>();
            int oldMusic = CafeMotion.Music, oldEffects = CafeMotion.Effects;
            bool muted = CafeMotion.Muted;
            var sources = GetComponents<AudioSource>();
            Require(sources.Count(s => s.loop && s.clip && s.clip.name == "CafeScore") == 1, "one loop");
            music.value = 17;
            effects.value = 0;
            Require(CafeMotion.Music == 17 && CafeMotion.Effects == 0, "mute effects separately");
            effects.value = 75;
            music.value = 0;
            Require(CafeMotion.Music == 0 && CafeMotion.Effects == 75 &&
                transform.Find(personal + "Music/Value").GetComponent<TMP_Text>().text == "0%", "mute music separately");
            music.OnMove(new AxisEventData(EventSystem.current) { moveDir = MoveDirection.Right });
            Require(CafeMotion.Music == 1 && CafeMotion.Effects == 75, "keyboard volume");
            Click(personal + "AudioButton");
            Require(CafeMotion.Muted != muted && CafeMotion.Music == 1 && CafeMotion.Effects == 75, "mute keeps mix");
            Click(personal + "AudioButton");
            music.value = oldMusic;
            effects.value = oldEffects;
            Click(personal + "NextPortrait");
            yield return new WaitForSecondsRealtime(.42f);
            string preference = PlayerPrefs.GetString("SpeedEating.Profile." + testId);
            Require(preference.Contains("\"portrait\":1"), "portrait selection saved");
            Capture("settings");
            Click(personal + "PreviousPortrait");
            yield return new WaitForSecondsRealtime(.32f);
            Click("MainMenuPanel/TabsPanel/MenuTabButton");
            yield return new WaitForSecondsRealtime(.45f);
            Require(transform.Find(modes + "SpeedEatingMenu").gameObject.activeInHierarchy, "menu selection retained");
            var swap = transform.Find(modes + "LookingForBanner/MenuSettingsButton").GetComponent<Image>();
            Require(swap.sprite.name == "SlicedSpriteEmptyThin" && swap.pixelsPerUnitMultiplier >= 5, "thin swap ring");
            Click(modes + "LookingForBanner/MenuSettingsButton");
            yield return new WaitForSecondsRealtime(.45f);
            Require(transform.Find(modes + "SearchChoicePanel").gameObject.activeInHierarchy, "swap opens mode choice");
            yield return Hit(Key.Escape);
            Require(transform.Find(modes + "SpeedEatingMenu").gameObject.activeInHierarchy, "cancel swap keeps selection");
            yield return new WaitForSecondsRealtime(.38f);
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
            }, menu.Completed);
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
            // Layout fixtures are isolated to the diagnostic build.
            int sample = 0;
            table.TestTransport = (route, count) => Enumerable.Range(1, count)
                .Select(i => $"Layout sample {++sample} for a fictional test profile with a longer answer").ToArray();
            table.Start(1);
            table.UpdatePlayers(2);
            for (int i = 0; i < 80 && local.completed != 6; i++) yield return null;
            Require(local.completed == 6, "profiles");
            var glass = transform.Find("SpeedEatingPanel/LobbyPanel/Goblet");
            yield return new WaitForSecondsRealtime(.88f);
            Capture("pour");
            var liquid = glass.Find("GlassFill").GetComponent<Image>().material;
            Require(liquid.GetFloat("_Fill") > .05f && liquid.GetFloat("_Fill") < 1, "intermediate pour");
            while (liquid.GetFloat("_Fill") < 1) yield return null;
            yield return new WaitForSecondsRealtime(.19f);
            Capture("toast");
            Require(CafeMotion.Reduced == (Quaternion.Angle(Quaternion.identity, glass.localRotation) < .1f), "toast motion");
            yield return new WaitForSecondsRealtime(.53f);
            Require(Quaternion.Angle(Quaternion.identity, glass.localRotation) < .1f, "settled glass");
            bool retried = false, exited = false;
            var outage = new DinnerConnection(transform, () => exited = true, () => retried = true);
            outage.ShowModel(ModelState.Unavailable);
            yield return new WaitForSecondsRealtime(.55f);
            Capture("outage");
            Click("Connection notice/Retry");
            Require(retried && !exited, "service retry");
            outage.ShowModel(ModelState.Retrying);
            Require(!transform.Find("Connection notice/Retry").GetComponent<Button>().IsInteractable(), "no double retry");
            Click("Connection notice/Leave");
            Require(exited, "leave paused dinner");
            outage.Hide();
            const string game = "SpeedEatingPanel/";
            const string ready = game + "LobbyPanel/ReadyButton";
            Click(ready);
            Click(ready);
            Click(ready);
            table.Handle(other, guest.version, Intent.Ready, 1, null);
            Require(local.phase == Stage.Reservation && guest.profile != local.profile, "reservation");
            Require(!string.IsNullOrEmpty(local.voice) && !string.IsNullOrEmpty(guest.voice) &&
                local.voice != guest.voice && !JsonUtility.ToJson(local).Contains(guest.voice), "own role cue only");
            me = local.profile;
            int orderedKg = local.roster[guest.profile].meatKg;
            var cast = local.roster;
            var role = local.voice;
            int opponentId = guest.profile;
            bool draw = Environment.GetCommandLineArgs().Contains("-cafeDraw");
            bool lose = Environment.GetCommandLineArgs().Contains("-cafeLoss");
            int net = (lose ? 0 : orderedKg) - (draw || lose ? cast[me].meatKg : 0);
            Require(transform.Find(game + "SpeedEatingVillagerPanel/Anchor/Weight/WeightText")
                .GetComponent<TMP_Text>().text == $"{local.roster[me].meatKg} kg", "weight on role");
            yield return new WaitForSecondsRealtime(.65f);
            Capture("reservation");
            yield return null;
            Click(game + "SpeedEatingVillagerPanel/Anchor/ReadMoreButton");
            yield return new WaitForSecondsRealtime(.9f);
            Capture("bio");
            yield return null;
            yield return Hit(Key.Escape);
            yield return new WaitForSecondsRealtime(.9f);
            Require(transform.Find(game + "SpeedEatingVillagerPanel/Anchor/ReadMoreButton").GetComponent<Button>().IsInteractable(),
                "Escape closes full biography");
            Click(ready);
            table.Handle(other, guest.version, Intent.Ready, 1, null);
            for (int round = 0; round < 2; round++)
            {
                for (int i = 0; i < 5; i++)
                {
                    Require(local.phase == Stage.Reveal && guest.phase == Stage.Reveal, "reveal");
                    Require(string.IsNullOrEmpty(local.voice) && string.IsNullOrEmpty(guest.voice), "no private cue on a date");
                    client.Tick(now);
                    yield return null;
                    Require(local.deadline - now == DinnerMatch.IntroductionMs && local.opponent == -1, "short private introduction");
                    if (i == 0)
                    {
                        now += 1150;
                        client.Tick(now);
                        yield return new WaitForSecondsRealtime(.65f);
                        Require(!transform.Find(game + "SpeedEatingVillagerPanel").gameObject.activeSelf &&
                            transform.Find(game + "ChatPanel/RevealPanel/Introduction/Name").GetComponent<TMP_Text>().text ==
                            cast[local.profile].FullName, "introduction without the full card");
                        Capture("introduction");
                    }
                    now = local.deadline;
                    table.Tick();
                    client.Tick(now);
                    Require(local.phase == Stage.Chat, "chat");
                    Require(local.deadline - now == 90000, "90 second chat");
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
                        yield return Hit(Key.Escape);
                        yield return new WaitForSecondsRealtime(.45f);
                        Require(!transform.Find(game + "ChatPanel/RevealPanel").gameObject.activeSelf, "Escape closes profile");
                    }
                    var editor = transform.Find(game + "ChatPanel/MessageInput").GetComponent<TMP_InputField>();
                    var send = transform.Find(game + "ChatPanel/SendButton");
                    Require(!send.gameObject.activeSelf, "no send icon when empty");
                    editor.text = "   ";
                    Require(!send.gameObject.activeSelf, "no send icon for whitespace");
                    editor.text = "Hello there!";
                    Require(send.gameObject.activeSelf, "show send on text");
                    yield return null; // Register the newly visible graphic with the canvas raycaster.
                    if (round == 0 && i == 0)
                    {
                        yield return new WaitForSecondsRealtime(.33f);
                        Capture("compose");
                        Click(game + "ChatPanel/MyProfileButton");
                        yield return new WaitForSecondsRealtime(.55f);
                        var card = transform.Find(game + "SpeedEatingVillagerPanel/Anchor");
                        Require(card.Find("NamePanel/NameText").GetComponent<TMP_Text>().text == cast[me].FullName + "," &&
                            card.Find("OccupationText").GetComponent<TMP_Text>().text.Contains(role), "own role and voice");
                        Capture("own");
                        yield return Hit(Key.Escape);
                        yield return new WaitForSecondsRealtime(.43f);
                        Require(editor.text == "Hello there!" && send.gameObject.activeSelf, "return with draft");
                    }
                    if (guest.profile == me)
                    {
                        var dispatch = view.Send;
                        view.Send = _ => false;
                        Click(game + "ChatPanel/SendButton");
                        Require(editor.text == "Hello there!", "blocked send preserves the draft");
                        view.Send = dispatch;
                        GetComponent<CafeNavigation>().Focus(editor);
                        yield return new WaitForSecondsRealtime(.2f);
                        yield return Hit(Key.Enter);
                        Require(editor.isFocused && editor.text == "", "Enter sends and refocuses chat");
                    }
                    else Click(game + "ChatPanel/SendButton");
                    Require(!send.gameObject.activeSelf, "hide sent arrow");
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
                        Require(input.text == "😊" && send.gameObject.activeSelf, "emoji in message");
                        CheckEmojiDraft(input);
                        yield return null;
                        input.text = "I was thinking about the menu 😀 " + string.Concat(Enumerable.Repeat("Something sweet? ", 7));
                        Click(game + "ChatPanel/SendButton");
                        Require(messages.childCount == 3 && ((RectTransform)messages.GetChild(2)).rect.height > 155,
                            "message layout");
                        yield return new WaitForSecondsRealtime(.36f);
                        Capture("chat");
                        var chatPanel = transform.Find(game + "ChatPanel");
                        Require(chatPanel.Find("BackgroundGradient").GetSiblingIndex()
                            < chatPanel.Find("Messages").GetSiblingIndex(), "gradient behind chat bubbles");
                        if (canvas.Thumbnail)
                            Require(chatPanel.Find("ProfileButton/Portrait/Background").GetComponent<CafeThumbnail>(),
                                "smooth portrait in chat");
                        input.text = "Unsent draft";
                        yield return Hit(Key.Escape);
                        Require(input.text == "Unsent draft" && !input.isFocused, "Escape preserves draft");
                        bool hadLike = transform.Find(game + "ChatPanel/LikePanel/LikeButton").gameObject.activeSelf;
                        table.Pause(true);
                        now += 102000;
                        table.Tick();
                        Require(local.phase == Stage.Chat, "background grace");
                        table.Pause(false);
                        table.Resync();
                        yield return null;
                        Require(local.deadline - now == 90000 && messages.childCount == 3, "resume messages and timer");
                        Require(input.text == "Unsent draft", "preserve draft locally");
                        Require(local.vote == (hadLike ? 1 : -1) &&
                            transform.Find(game + "ChatPanel/LikePanel/LikeButton").gameObject.activeSelf == hadLike &&
                            transform.Find(game + "ChatPanel/LikePanel/DislikeButton").gameObject.activeSelf != hadLike,
                            "resume selected vote");
                        input.text = "";
                        table.Handle(other, guest.version, Intent.Message, 0, "Café? 😊 💜 🥐 🌹 🤔 ☕️ ❤️ 😊️");
                        yield return new WaitForSecondsRealtime(.32f);
                        CheckEmojiLabel(messages.GetChild(messages.childCount - 1).Find("Background/Text").GetComponent<TMP_Text>());
                        Capture("more-emoji");
                    }
                    else
                    {
                        for (int step = 0; step < 37; step++)
                        {
                            now += 400;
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
                if (round == 0 || lose)
                {
                    yield return Hit(Key.Escape);
                    Require(!transform.Find(game + "OrderPanel/OrderPopUp").gameObject.activeInHierarchy, "Escape cancels order");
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
                table.Handle(other, guest.version, Intent.Order, round == 1 && (draw || lose) ? me : DinnerMatch.Skip, null);
                Require(local.phase == Stage.Check, "receipt");
                yield return new WaitForSecondsRealtime(1.05f);
                var check = transform.Find(game + "CheckPanel").GetComponent<DinnerCheck>();
                if (round == 0) yield return Hit(Key.LeftArrow);
                else check.OnDrag(new PointerEventData(EventSystem.current) { pressPosition = new Vector2(Screen.width, 0) });
                yield return new WaitForSecondsRealtime(.9f);
                Require(transform.Find(game + "CheckPanel/ContinueButton").GetComponent<Button>().IsInteractable() &&
                    transform.Find(game + "CheckPanel/ContinueButton").gameObject.activeInHierarchy, "prompt continue");
                if (round == 1)
                {
                    var weights = check.GetComponentsInChildren<TMP_Text>().Where(label => label.name == "WeightText")
                        .Select(label => label.text).ToList();
                    Require(weights.Count == (draw ? 2 : 1) && (lose || weights.Contains($"{orderedKg} kg")) &&
                            (!(draw || lose) || weights.Contains($"{cast[me].meatKg} kg")), "ordered kg");
                }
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
            int winner = draw ? -1 : lose ? opponentId : me;
            Require(local.phase == Stage.Victory && local.profile == winner && guest.profile == winner, "outcome");
            Require(local.meatDelta == net && guest.meatDelta == -net, "private credit and debt");
            yield return new WaitForSecondsRealtime(.95f);
            const string match = game + "VictoryPanel/";
            var body = transform.Find(match + "Receipt/Message").GetComponent<TMP_Text>();
            var closing = transform.Find(match + "Receipt/Closing").GetComponent<TMP_Text>();
            Require(closing.text == "Bon appétit" && !body.text.Contains(closing.text) &&
                closing.font.faceInfo.familyName == "Cinzel" && !closing.isTextOverflowing &&
                closing.transform.parent.GetComponentsInChildren<Image>().Count(image =>
                    image.name == "ClosingRule" && image.color == DinnerUI.Red) == 2, "receipt closing");
            string expected = draw ? "passionate meal with " + cast[opponentId].FullName :
                lose ? "selected as the main course" : "Your order for " + cast[opponentId].FullName;
            Require(local.opponent == opponentId && guest.opponent == me &&
                transform.Find(match + "YourName").GetComponent<TMP_Text>().text == cast[me].FullName &&
                transform.Find(match + "DateName").GetComponent<TMP_Text>().text == cast[opponentId].FullName &&
                body.text.Contains(expected) && !body.isTextOverflowing, "two-person match");
            string outcome = draw ? "draw" : lose ? "defeat" : "victory";
            Capture(outcome);
            Debug.Log($"DINNER MATCH PASSED {outcome} net={net}");
            table.Resync();
            yield return null;
            Click(game + "VictoryPanel/SkipButton");
            Require(left, "leave");
            client.Reset();
            menu.Show(testId, "Sylvian");
            Require(transform.Find(host + "DiningOptions").gameObject.activeInHierarchy, "remembered tab");
            yield return new WaitForSecondsRealtime(.42f);
            Click("MainMenuPanel/TabsPanel/ProfileTabButton");
            yield return new WaitForSecondsRealtime(.6f);
            const string stats = personal + "Dinner history/";
            Require(transform.Find(stats + "Dinners").GetComponent<TMP_Text>().text == "1" &&
                    transform.Find(stats + "Meat").GetComponent<TMP_Text>().text == $"{net} kg" &&
                    transform.Find(stats + "Wins").GetComponent<TMP_Text>().text == (draw || lose ? "0" : "1"),
                "one completed dinner on resync");
            Capture("history");
            Click("MainMenuPanel/TabsPanel/MenuTabButton");
            Require(transform.Find(modes + "SpeedEatingMenu").gameObject.activeInHierarchy, "menu selection survives game");
            menu.Hide();
            menu.Show(testId + "other", "Other");
            yield return new WaitForSecondsRealtime(.56f);
            Click("MainMenuPanel/TabChoicePanel/JoinTabButton");
            Require(transform.Find(modes + "SearchChoicePanel").gameObject.activeInHierarchy, "new diner chooses a mode");
            yield return new WaitForSecondsRealtime(.45f);
            Click("MainMenuPanel/TabsPanel/ProfileTabButton");
            Require(transform.Find(stats + "Dinners").GetComponent<TMP_Text>().text == "0", "separate dinner history");
            Require(transform.Find(stats + "Meat").GetComponent<TMP_Text>().text == "0 kg", "separate meat history");
            menu.Completed(-orderedKg, false);
            Click("MainMenuPanel/TabsPanel/MenuTabButton");
            yield return new WaitForSecondsRealtime(.4f);
            Click("MainMenuPanel/TabsPanel/ProfileTabButton");
            yield return new WaitForSecondsRealtime(.5f);
            Require(transform.Find(stats + "Meat").GetComponent<TMP_Text>().text == $"-{orderedKg} kg", "meat debt");
            Capture("debt");
            PlayerPrefs.DeleteKey("SpeedEating.Profile." + testId + "other");
            if (keys != null) InputSystem.RemoveDevice(keys);
            PlayerPrefs.DeleteKey("SpeedEating.Tab." + testId + "other");
            PlayerPrefs.DeleteKey("SpeedEating.Tab." + testId);
            PlayerPrefs.DeleteKey("SpeedEating.Profile." + testId);
            PlayerPrefs.DeleteKey("SpeedEating.Menu." + testId);
            PlayerPrefs.Save();
            Debug.Log("DINNER PROFILE AND MENU PASSED");
        }
    }
}
#endif
