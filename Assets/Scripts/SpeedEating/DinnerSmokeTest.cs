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
    // Compiled exclusively into the offline smoke-test player. Never contacts a service.
    public sealed class DinnerSmokeTest : MonoBehaviour
    {
        private bool failed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Run()
        {
            var lobby = FindFirstObjectByType<CafeLobby>();
            lobby.enabled = false;
            lobby.gameObject.AddComponent<DinnerSmokeTest>();
        }

        private IEnumerator Start()
        {
            Application.logMessageReceived += OnLog;
            var test = Play();
            while (!failed && test.MoveNext()) yield return test.Current;
            if (!failed) Debug.Log("DINNER SMOKE PASSED");
            Application.Quit(failed ? 1 : 0);
        }

        private void OnLog(string message, string trace, LogType type)
        {
            if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert) return;
            failed = true;
            Application.Quit(1);
        }

        private static void Require(bool ok, string step)
        {
            if (!ok) throw new InvalidOperationException("Dinner smoke test: " + step);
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
            Destroy(image);
        }

        private IEnumerator Play()
        {
            yield return null;
            var canvas = GetComponent<CafeLobby>();
            var forms = new AccountView(transform, () => {}, () => {}, () => {});
            forms.Show(AccountView.Page.Welcome);
            yield return null;
            Capture("welcome");
            yield return null;
            forms.Show(AccountView.Page.Create);
            yield return null;
            Click("AccountPanel/CreateAccountPanel/PasswordInput/Show");
            Capture("create");
            yield return null;
            forms.Hide();

            const string testId = "SpeedEatingSmokeTest";
            PlayerPrefs.DeleteKey("SpeedEating.Tab." + testId);
            bool hosted = false, joined = false, left = false;
            var menu = new DiningMenu(transform, () => hosted = true, id => joined = id == "test", () => {});
            var view = canvas.CreateView();
            menu.Show(testId);
            yield return null;
            Click("MainMenuPanel/TabChoicePanel/JoinTabButton");
            yield return null;
            Click("MainMenuPanel/MenuTabPanel/SearchChoicePanel/SpeedEatingChoiceButton");
            menu.Rooms(new Dictionary<string, string> { ["test"] = "Example" });
            yield return null;
            Capture("browse");
            yield return null;
            Click("MainMenuPanel/MenuTabPanel/SpeedEatingMenu/Scroll View/Viewport/Content/SpeedEatingJoinButton(Clone)");
            Capture("join");
            yield return null;
            Click("MainMenuPanel/JoinPanel/OrderPopUp(Clone)/ContinueButton");
            Require(joined, "join");
            menu.SetBusy(false);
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
            yield return null;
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
                    yield return new WaitForSecondsRealtime(.45f);
                    Click(game + "ChatPanel/LikePanel/LikeButton");
                    if (i == 0)
                    {
                        Click(game + "ChatPanel/LikePanel/LikeButton");
                        Click(game + "ChatPanel/LikePanel/DislikeButton");
                        Click(game + "ChatPanel/ProfileButton");
                        yield return null;
                        Capture("profile");
                        transform.Find(game + "ChatPanel/RevealPanel").GetComponent<Button>().onClick.Invoke();
                        yield return new WaitForSecondsRealtime(.45f);
                    }
                    transform.Find(game + "ChatPanel/MessageInput").GetComponent<TMP_InputField>().text = "Hello there!";
                    Click(game + "ChatPanel/SendButton");
                    if (guest.profile == me)
                    {
                        table.Handle(other, guest.version, Intent.Message, 0, "Hi, how is your evening going?");
                        var input = transform.Find(game + "ChatPanel/MessageInput").GetComponent<TMP_InputField>();
                        input.text = "I was thinking about the menu 😀 " + string.Concat(Enumerable.Repeat("Something sweet? ", 7));
                        Click(game + "ChatPanel/SendButton");
                        var messages = transform.Find(game + "ChatPanel/Messages/Viewport/Content");
                        Require(messages.childCount == 3 && ((RectTransform)messages.GetChild(2)).rect.height > 155,
                            "message layout");
                    }
                    now += 60000;
                    yield return null;
                    yield return null;
                    if (guest.profile == me) Capture("chat");
                    yield return null;
                    now += 60000;
                    table.Tick();
                }
                Require(local.phase == Stage.Order && local.cooldown == (round == 0), "order");
                yield return null;
                Capture("orders");
                yield return null;
                int opponent = guest.choices.Except(local.choices).Single();
                int target = local.choices.Except(guest.choices).Single();
                Require(opponent == me, "personal contact lists");
                var contacts = transform.Find(game + "OrderPanel/Contacts/Viewport/Content");
                contacts.GetChild(Array.IndexOf(local.choices, target)).GetComponent<Button>().onClick.Invoke();
                yield return null;
                Capture("popup");
                yield return null;
                if (round == 0)
                {
                    Click(game + "OrderPanel/OrderPopUp/BackButton");
                    Click(game + "OrderPanel/SkipButton");
                }
                else Click(game + "OrderPanel/OrderPopUp/ContinueButton");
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
                table.Handle(other, guest.version, Intent.Continue, 0, null);
            }
            Require(local.phase == Stage.Victory && guest.profile == me, "victory");
            yield return null;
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
