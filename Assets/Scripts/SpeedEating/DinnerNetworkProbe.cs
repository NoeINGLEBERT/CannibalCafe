#if CANNIBALCAFE_TEST_PLAYER
using System;
using System.Collections;
using Photon.Pun;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CannibalCafe.SpeedEating
{
    // Exclusively compiled into the diagnostic players. Two synthetic Photon identities
    // share a one-time AppVersion partition. This never registers a PlayFab account.
    internal static class DinnerNetworkProbe
    {
        static bool guest;

        [Serializable]
        sealed class Result
        {
            public int dinners = 0, meatKg = 0;
        }

        internal static string Id()
        {
            string key = null;
#if UNITY_ANDROID
            using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
            using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
            using var intent = activity.Call<AndroidJavaObject>("getIntent");
            key = intent.Call<string>("getStringExtra", "cafeProbe");
            guest = intent.Call<bool>("getBooleanExtra", "cafeGuest", false);
#else
            string[] args = Environment.GetCommandLineArgs();
            guest = Array.IndexOf(args, "-asGuest") >= 0;
            int pos = Array.IndexOf(args, "-cafeProbe");
            if (pos >= 0 && pos + 1 < args.Length) key = args[pos + 1];
#endif
            return Guid.TryParseExact(key, "N", out _) ? key : null;
        }

        internal static IEnumerator Play(Transform canvas, string key)
        {
            Debug.Log("DINNER PROBE starting " + (guest ? "guest" : "host"));
            var view = canvas.GetComponent<CafeLobby>().CreateView();
            var relay = UnityEngine.Object.FindFirstObjectByType<OpenRouterChat>(FindObjectsInactive.Include);
            bool outage = !guest && Array.IndexOf(Environment.GetCommandLineArgs(), "-cafeOutage") >= 0;
            var menu = new DiningMenu(canvas, () => {}, _ => {}, () => {});
            var network = canvas.gameObject.AddComponent<DiningNetwork>();
            foreach (var panel in new[] { "LoadingPanel", "AccountPanel" }) canvas.Find(panel).gameObject.SetActive(false);
            network.Initialize(menu, view, relay);
            network.Probe(key);
            CafeMotion.Bind(canvas);
            string id = "qa-" + Guid.NewGuid().ToString("N");
            network.Login(id, guest ? "CafeProbeGuest" : "CafeProbeHost");

            float stop = Time.realtimeSinceStartup + 90;
            while (!PhotonNetwork.InLobby || (guest && network.TestRoom == null))
            {
                if (Time.realtimeSinceStartup > stop) throw new Exception("Probe could not find a lobby: " + PhotonNetwork.NetworkClientState);
                yield return null;
            }
            if (guest) network.Join(network.TestRoom);
            else network.Host();
            while (!network.TestJoined)
            {
                if (Time.realtimeSinceStartup > stop) throw new Exception("Probe join timed out");
                yield return null;
            }

            Debug.Log("DINNER PROBE joined");
            int incidents = 0;
            IEnumerator ServicePause()
            {
                float started = Time.realtimeSinceStartup;
                bool tapped = false;
                Debug.Log("DINNER PROBE service paused");
                while (network.TestModel != ModelState.Ready)
                {
                    if (Time.realtimeSinceStartup - started > 65) throw new Exception("Service unavailable");
                    if (guest && !tapped && network.TestModel == ModelState.Unavailable &&
                        !network.TestPaused && Time.realtimeSinceStartup - started > 8)
                    {
                        var button = canvas.Find("Connection notice/Retry").GetComponent<Button>();
                        if (!button.isActiveAndEnabled || !button.IsInteractable())
                            throw new Exception("Missing model retry");
                        button.onClick.Invoke();
                        tapped = true;
                        Debug.Log("DINNER PROBE guest retry");
                    }
                    yield return null;
                }
                incidents++;
                Debug.Log("DINNER PROBE service restored " + incidents);
            }
            view.Ready();
            while (network.TestPhase == Stage.Lobby)
            {
                if (network.TestModel != ModelState.Ready) yield return ServicePause();
                if (Time.realtimeSinceStartup > stop + 100) throw new Exception("Probe reservation timed out");
                yield return null;
            }
            Debug.Log("DINNER PROBE reservation");
            var consent = canvas.Find("SpeedEatingPanel/LobbyPanel/ReadyButton").GetComponent<Button>();
            while (!consent.isActiveAndEnabled)
            {
                if (Time.realtimeSinceStartup > stop + 110) throw new Exception("Glass did not settle");
                yield return null;
            }
            yield return new WaitForSecondsRealtime(.65f);
            consent.onClick.Invoke();
            var panelRoot = canvas.Find("SpeedEatingPanel/ChatPanel");
            var input = panelRoot.Find("MessageInput").GetComponent<TMP_InputField>();
            var send = panelRoot.Find("SendButton").GetComponent<Button>();
            var stage = Stage.Reservation;
            int dates = 0, checks = 0;
            bool waiting = false, first = false, second = false, disconnected = false;
            float since = 0, heldAt = 0;
            stop = Time.realtimeSinceStartup + 1400;
            while (network.TestPhase != Stage.Victory)
            {
                if (Time.realtimeSinceStartup > stop || network.TestPhase == Stage.Lobby)
                    throw new Exception("Probe interrupted: " + network.TestPhase);
                if (network.TestModel != ModelState.Ready && !network.TestPaused)
                {
                    float began = Time.realtimeSinceStartup;
                    yield return ServicePause();
                    since += Time.realtimeSinceStartup - began;
                    continue;
                }
                if (network.TestPaused != waiting)
                {
                    waiting = network.TestPaused;
                    if (waiting) heldAt = Time.realtimeSinceStartup;
                    else since += Time.realtimeSinceStartup - heldAt;
                    Debug.Log("DINNER PROBE held=" + waiting);
                }
                if (!waiting && network.TestPhase != stage)
                {
                    stage = network.TestPhase;
                    Debug.Log("DINNER PROBE stage=" + stage);
                    if (stage == Stage.Chat)
                    {
                        dates++;
                        first = second = false;
                        since = Time.realtimeSinceStartup;
                    }
                    else if (stage == Stage.Order)
                    {
                        if (dates != 5 && dates != 10) throw new Exception("Probe date count");
                        yield return new WaitForSecondsRealtime(1.5f);
                        view.Order(guest || dates == 5 ? DinnerMatch.Skip : network.TestOpponent);
                    }
                    else if (stage == Stage.Check)
                    {
                        checks++;
                        yield return new WaitForSecondsRealtime(1.5f);
                        var receipt = canvas.Find("SpeedEatingPanel/CheckPanel").GetComponent<DinnerCheck>();
                        receipt.OnDrag(new PointerEventData(EventSystem.current) { pressPosition = new Vector2(Screen.width, 0) });
                        yield return new WaitForSecondsRealtime(.9f);
                        var proceed = receipt.transform.Find("ContinueButton").GetComponent<Button>();
                        if (!proceed.isActiveAndEnabled || !proceed.IsInteractable()) throw new Exception("Probe check");
                        proceed.onClick.Invoke();
                    }
                }
                // Desktop intentionally keeps the caret in the field after a
                // send. On Android let an active IME test finish its draft.
                if (!waiting && stage == Stage.Chat && (CafeNavigation.Desktop || !input.isFocused))
                {
                    float t = Time.realtimeSinceStartup - since;
                    if (outage && t > 13 && t < 14 && network.TestOutage()) outage = false;
                    if (!first && t > (guest ? 16 : 14))
                    {
                        first = true;
                        input.text = dates > 5 ? "Do you remember me?" :
                            guest ? "My cat is called Hazel. Do you have any pets? 😊" :
                            "I lost a red notebook on the train. Ever lost something important?";
                        yield return new WaitForSecondsRealtime(1.35f);
                        if (!waiting && send.IsInteractable() && (CafeNavigation.Desktop || !input.isFocused))
                            send.onClick.Invoke();
                        if (input.text != "")
                        {
                            if (network.TestModel == ModelState.Ready) throw new Exception("Test message was not sent");
                            Debug.Log("DINNER PROBE held draft");
                            first = false;
                        }
                    }
                    if (!second && t > 28)
                    {
                        second = true;
                        input.text = guest ? "Any music you'd recommend? 💜" : "Would you like to meet up for coffee tomorrow?";
                        send.onClick.Invoke();
                    }
                    if (!disconnected && dates == (guest ? 1 : 2) && t > 34)
                    {
                        disconnected = true;
                        Debug.Log("DINNER PROBE soft disconnect");
                        PhotonNetwork.Disconnect();
                    }
                }
                yield return null;
            }
            if (dates != 10 || checks != 2 || !disconnected) throw new Exception("Probe did not complete two rounds");
            var result = JsonUtility.FromJson<Result>(PlayerPrefs.GetString("SpeedEating.Profile." + id, "{}"));
            int amount = guest ? -result.meatKg : result.meatKg;
            if (result.dinners != 1 || amount < DatingProfile.MinKg || amount > DatingProfile.MaxKg)
                throw new Exception("Probe settlement");
            Debug.Log($"DINNER PROBE settled {result.meatKg} kg");
            yield return new WaitForSecondsRealtime(2);
            if (network.TestJoined) network.EndProbe();
            stop = Time.realtimeSinceStartup + 15;
            while (!canvas.Find("MainMenuPanel").gameObject.activeInHierarchy)
            {
                if (Time.realtimeSinceStartup > stop) throw new Exception("Probe return to menu");
                yield return null;
            }
            PlayerPrefs.DeleteKey("SpeedEating.Tab." + id);
            PlayerPrefs.DeleteKey("SpeedEating.Profile." + id);
            PlayerPrefs.DeleteKey("SpeedEating.Menu." + id);
            Debug.Log("DINNER PROBE PASSED");
        }
    }
}
#endif
