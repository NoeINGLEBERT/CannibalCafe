#if CANNIBALCAFE_TEST_PLAYER
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace CannibalCafe.SpeedEating
{
    // Only the diagnostic player can run this synthetic dialogue. Nothing here
    // uses player text, a PlayFab account or a multiplayer room.
    internal static class DinnerConversationProbe
    {
        internal static IEnumerator Run(MonoBehaviour runner)
        {
            yield return null;
            UnityEngine.Random.InitState(7202026);
            int now = 0, firstDot = -1;
            var incoming = new List<string>();
            var stamps = new List<int>();
            SeatUpdate here = null;
            var host = new DinnerHost(runner, null, () => now, () => { },
                (seat, state) => { if (seat == 0) here = state; },
                (seat, version, line, sent) =>
                {
                    if (seat == 0 && !sent) { stamps.Add(now); incoming.Add(line); }
                }, (seat, version, typing) =>
                {
                    if (seat == 0 && typing && firstDot < 0) firstDot = now;
                }) { Rehearse = true };
            // Numeric markers are only a test transport for the delivery clock.
            // Neither release build contains this code.
            int cards = 0, calls = 0;
            bool available = false, chats = true;
            host.TestTransport = (route, count) =>
            {
                if (route == "speed-profile" && ++cards == 3 && !available) return null;
                if (route == "speed-reply" && !chats) return null;
                calls++;
                return Enumerable.Range(1, count).Select(i => $"model {route} marker {calls} part {i}").ToArray();
            };
            host.Start(2);
            for (int i = 0; i < 80 && here.model == ModelState.Ready; i++) yield return null;
            Check(here.model == ModelState.Unavailable && here.completed == 2, "model pause in lobby");
            host.Pause(true);
            host.Handle(1, here.version, Intent.RetryModel, 0, null);
            host.Pause(false);
            Check(here.model == ModelState.Unavailable && cards == 3, "rejoin preserves model pause");
            available = true;
            host.Handle(1, here.version, Intent.RetryModel, 0, null);
            Check(here.model == ModelState.Retrying, "guest initiates retry");
            for (int i = 0; i < 80 && here.completed < 6; i++) yield return null;
            Check(cards == 7 && here.completed == 6 && here.model == ModelState.Ready, "only retry failed profile");
            void BothReady()
            {
                host.Handle(0, here.version, Intent.Ready, 1, null);
                host.Handle(1, here.version, Intent.Ready, 1, null);
            }
            BothReady();
            Check(here.phase == Stage.Reservation, "roles");
            BothReady();
            if (here.profile == host.GuestProfile)
            {
                now = here.deadline;
                host.Tick();
                now = here.deadline;
                host.Tick();
            }
            Check(here.phase == Stage.Reveal && here.profile != host.GuestProfile, "find NPC");
            now = here.deadline;
            host.Tick();
            int start = now;
            IEnumerator Elapse(int ms, int until = int.MaxValue)
            {
                int stop = now + ms;
                while (now < stop && incoming.Count < until)
                {
                    now += 100;
                    host.Tick();
                    yield return null;
                }
            }

            yield return Elapse(3100);
            Check(firstDot == -1 && incoming.Count == 0, "silent hesitation");
            host.Pause(true);
            now += 17000;
            host.Tick();
            yield return null;
            Check(firstDot == -1 && incoming.Count == 0, "do not speak during pause");
            host.Pause(false);
            start += 17000;
            yield return Elapse(12200, 1);
            Check(incoming.Count == 1 && firstDot - start >= 3300 && stamps[0] - firstDot >= 1750, "visible typing time");
            int version = here.version;
            void Say(string text) => host.Handle(0, version, Intent.Message, 0, text);
            chats = false;
            Say("Any music?");
            yield return Elapse(1600);
            Check(here.model == ModelState.Unavailable && incoming.Count == 1, "no offline reply");
            int deadline = here.deadline;
            int frozen = here.remaining;
            Say("Something for a rainy afternoon");
            now += 99000;
            host.Tick();
            host.Resync();
            Check(here.phase == Stage.Chat && here.remaining == frozen && frozen > 0 &&
                  incoming.Count == 1 && here.recent.Length == 2,
                "chat and transcript held longer than the round");
            chats = true;
            host.Handle(0, version, Intent.RetryModel, 0, null);
            yield return Elapse(17500, 3);
            Check(here.model == ModelState.Ready && here.deadline >= deadline + 99000, "retry restores clock");
            host.Resync();
            Check(here.recent.Count(n => n.sent && n.text == "Something for a rainy afternoon") == 1,
                "message in flight delivered once");
            Debug.Log("DINNER MODEL PAUSE PASSED lobby, guest retry, chat, host retry");
            int extraPause = here.deadline - deadline;
            Check(incoming.Count == 3 && stamps[2] - stamps[1] > 1100 && stamps[2] - stamps[1] <= 4200, "two distinct deliveries");
            Say("How old are you?");
            yield return Elapse(9300, 4);
            Check(incoming.Count == 4, "respond to player after double");
            Say("Any music?");
            yield return Elapse(9200, 5);
            Check(incoming.Count == 5, "first half of second double");
            string pending = incoming[4].Replace("part 1", "part 2");
            host.Handle(0, version, Intent.Typing, 1, null);
            yield return Elapse(1250);
            Say("Thanks");
            yield return Elapse(14500, 7);
            Check(here.phase == Stage.Chat && incoming.Count == 7 && !incoming.Contains(pending) &&
                incoming[5].EndsWith("part 1") && incoming[6] == incoming[5].Replace("part 1", "part 2"),
                "cancel second half and answer instead");
            host.Resync();
            Check(here.recent.Count(n => !n.sent) == 7 &&
                  here.recent.Where(n => !n.sent).Select(n => n.text).SequenceEqual(incoming), "restore delivered lines only");
            now = here.deadline - 700;
            Say("Any music?");
            yield return Elapse(1400);
            Check(here.phase != Stage.Chat && incoming.Count == 7, "no late bubble");
            Debug.Log($"DINNER TIMING PASSED dots={firstDot - start} first={stamps[0] - start} gap={stamps[2] - stamps[1]} held={extraPause}");

            if (!Environment.GetCommandLineArgs().Contains("-cafeRelay")) yield break;
            var relay = UnityEngine.Object.FindFirstObjectByType<OpenRouterChat>(FindObjectsInactive.Include);
            Check(relay != null, "configured relay");
            var ai = new SpeedEatingAI(relay);
            var profiles = new List<DatingProfile>();
            yield return ai.Generate(profiles.Add);
            Check(profiles.SelectMany(p => p.answers).Select(ConversationMemory.Normal).Distinct().Count() == 18,
                "18 distinct profile answers");
            if (Environment.GetCommandLineArgs().Contains("-cafeCards"))
            {
                var canvas = runner.transform;
                var view = runner.GetComponent<CafeLobby>().CreateView();
                foreach (string screen in new[] { "LoadingPanel", "AccountPanel", "MainMenuPanel" })
                    canvas.Find(screen).gameObject.SetActive(false);
                CafeMotion.Bind(canvas);
                var card = canvas.Find("SpeedEatingPanel/SpeedEatingVillagerPanel");
                foreach (var p in profiles)
                {
                    view.Lobby(6, new bool[2], 0, p, ai.Voice(p.index));
                    yield return new WaitForSecondsRealtime(.65f);
                    card.GetComponent<BioPanel>().SetStateInstant(true);
                    yield return null;
                    DinnerSmokeTest.Capture("card-" + p.index);
                    foreach (var label in card.Find("Anchor/BioPanel/Prompts").GetComponentsInChildren<TMPro.TMP_Text>())
                        Check(!label.isTextOverflowing, "card overflow " + p.index + " " + label.name);
                }
            }
            foreach (var p in profiles)
                Debug.Log($"DINNER SAMPLE card={p.index} {p.name} {ai.Voice(p.index)} | " +
                    string.Join(" | ", p.prompts.Zip(p.answers, (q, a) => q + " " + a)));
            var firstLines = new HashSet<string>();
            string[] questions = { "I play the cello on Thursday nights. What do you play?",
                "My cat is called Hazel. Do you have a pet?", "I lost a red notebook on the train. Ever lost anything?",
                "I love old bookstores. What's your favourite book?" };
            for (int id = 1; id <= 4; id++)
            {
                var history = new List<AiChatMessage>();
                string opener = null, again = null;
                yield return ai.Reply(id, 0, history, null, s => opener = s);
                Check(firstLines.Add(ConversationMemory.Normal(opener)), "four different openers");
                history.Add(Line(id, opener));
                history.Add(Line(0, questions[id - 1]));
                string[] answers = null;
                yield return ai.Draft(id, 0, history, null, lines => answers = lines, 38, id % 2 == 0 ? 0 : .8);
                history.AddRange(answers.Select(s => Line(id, s)));
                history.Add(Line(0, "bye"));
                var old = new AiConversation { a = 0, b = id, messages = history };
                yield return ai.Reply(id, 0, Array.Empty<AiChatMessage>(), new[] { old }, s => again = s);
                Check(again != opener && !again.Contains("bye"), "return to earlier detail");
                Debug.Log($"DINNER SAMPLE date={id} {opener} | {string.Join(" / ", answers)} | return={again}");
            }
            Debug.Log("DINNER DIALOGUE PASSED");
        }

        static AiChatMessage Line(int sender, string text) => new() { senderIndex = sender, text = text };
        static void Check(bool success, string label)
        {
            if (!success) throw new InvalidOperationException("Conversation probe failed: " + label);
        }
    }
}
#endif
