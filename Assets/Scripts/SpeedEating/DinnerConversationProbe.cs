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
            int now = 0, firstDot = -1, stops = 0, resumes = 0;
            bool dots = false;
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
                    if (seat != 0) return;
                    if (typing && firstDot < 0) firstDot = now;
                    if (dots != typing && incoming.Count == 0)
                    {
                        if (typing) resumes++;
                        else stops++;
                    }
                    dots = typing;
                }) { Rehearse = true };
            // Numeric markers are only a test transport for the delivery clock.
            // Neither release build contains this code.
            int cards = 0, calls = 0, readyAt = -1;
            var contexts = new List<AiChatMessage[]>();
            host.TestContext = contexts.Add;
            host.TestTiming = (left, gap, timing) => readyAt = here.deadline - left + gap + timing.Duration;
            bool available = false, chats = true;
            host.TestTransport = (route, count) =>
            {
                if (route == "speed-profile" && ++cards == 3 && !available) return null;
                if (route == "speed-reply" && !chats) return null;
                calls++;
                return Enumerable.Range(1, count).Select(i => $"probe {calls} part {i}").ToArray();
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
            yield return Elapse(18000, 1);
            Check(incoming.Count == 1 && firstDot - start >= 3600 && stamps[0] - firstDot >= 1750, "visible typing time");
            Check(resumes >= 2 && stops >= 2 && !dots, "dots pause, resume and stop at delivery");
            int version = here.version;
            void Say(string text) => host.Handle(0, version, Intent.Message, 0, text);
            chats = false;
            Say("Any music?");
            for (int step = 0; step < 60 && here.model == ModelState.Ready; ++step)
                yield return Elapse(100);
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
            yield return Elapse(22000, 3);
            Check(here.model == ModelState.Ready && here.deadline >= deadline + 99000, "retry restores clock");
            host.Resync();
            Check(here.recent.Count(n => n.sent && n.text == "Something for a rainy afternoon") == 1,
                "message in flight delivered once");
            Debug.Log("DINNER MODEL PAUSE PASSED lobby, guest retry, chat, host retry");
            int extraPause = here.deadline - deadline;
            Check(incoming.Count == 3 && stamps[2] - stamps[1] > 1100 && stamps[2] - stamps[1] <= 9000, "two distinct deliveries");
            Say("How old are you?");
            yield return Elapse(13000, 4);
            Check(incoming.Count == 4, "respond to player after double");
            Say("Any music?");
            yield return Elapse(13000, 5);
            Check(incoming.Count == 5, "first half of second double");
            string pending = incoming[4].Replace("part 1", "part 2");
            host.Handle(0, version, Intent.Typing, 1, null);
            yield return Elapse(1250);
            Say("Thanks");
            yield return Elapse(20500, 7);
            Check(here.phase == Stage.Chat && incoming.Count == 7 && !incoming.Contains(pending) &&
                incoming[5].EndsWith("part 1") && incoming[6] == incoming[5].Replace("part 1", "part 2"),
                "cancel second half and answer instead");
            host.Resync();
            Check(here.recent.Count(n => !n.sent) == 7 &&
                  here.recent.Where(n => !n.sent).Select(n => n.text).SequenceEqual(incoming), "restore delivered lines only");
            // A new human message lands just as a reply is about to be sent.
            // Keep the original bubble, answer the new one and preserve delivery order.
            readyAt = -1;
            Say("Earlier question");
            for (int step = 0; step < 70 && readyAt < 0; ++step) yield return Elapse(100);
            Check(readyAt > now + 600, "scheduled reply");
            yield return Elapse(readyAt - now - 450);
            host.Handle(0, version, Intent.Typing, 1, null);
            Say("New question");
            yield return Elapse(900, 8);
            Check(incoming.Count == 8 && Math.Abs(stamps[7] - readyAt) <= 150, "finish a crossed reply");
            yield return Elapse(13000, 9);
            Check(incoming.Count == 9 && contexts.Last().Last().text == "New question" &&
                contexts.Last().Reverse().Skip(1).First().text == incoming[7], "answer the pending question");
            host.Resync();
            var tail = here.recent.Reverse().Take(3).ToArray();
            Check(tail[0].text == incoming[8] && tail[1].text == incoming[7] && tail[2].text == "New question",
                "actual transcript order after overlap");
            Debug.Log("DINNER CROSSING PASSED");
            now = here.deadline - 700;
            Say("Any music?");
            yield return Elapse(1400);
            Check(here.phase != Stage.Chat && incoming.Count == 9, "no late bubble");
            Debug.Log($"DINNER TIMING PASSED dots={firstDot - start} first={stamps[0] - start} gap={stamps[2] - stamps[1]} held={extraPause}");

            // Hold the typing signal through an entire opening on a new NPC
            // date. A writer may wait or hesitate but must not be starved.
            while (here.profile == host.GuestProfile)
            {
                now = here.deadline;
                host.Tick();
                now = here.deadline;
                host.Tick();
            }
            Check(here.phase == Stage.Reveal && here.profile != host.GuestProfile, "next simulated date");
            now = here.deadline;
            host.Tick();
            version = here.version;
            bool parallel = false;
            for (int step = 0; step < 32 && incoming.Count == 9; step++)
            {
                host.Handle(0, version, Intent.Typing, 1, null);
                yield return Elapse(800, 10);
                parallel |= dots;
            }
            Check(parallel && incoming.Count == 10, "concurrent writing has a bounded wait");
            readyAt = -1;
            Say("Original");
            for (int step = 0; step < 70 && readyAt < 0; ++step) yield return Elapse(100);
            Check(readyAt > now + 1400, "time to reconsider");
            int previous = calls;
            yield return Elapse(300);
            Say("Correction");
            yield return Elapse(14000, 11);
            Check(incoming.Count == 11 && !incoming[10].StartsWith($"probe {previous} ") &&
                contexts.Last().Last().text == "Correction", "early correction discards the obsolete draft");
            host.Resync();
            Check(here.recent.Count(n => !n.sent) == 2, "canceled text never enters the transcript");
            int delivered = incoming.Count;
            now = here.deadline - 7800;
            host.TestTransport = (_, n) => Enumerable.Repeat(new string('t', 100), n).ToArray();
            Say("One last thing");
            yield return Elapse(8100);
            Check(incoming.Count == delivered && here.phase == Stage.Reveal, "no compressed paragraph at the buzzer");
            Debug.Log("DINNER INTERRUPTION PASSED parallel, correction, deadline");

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
                    yield return new WaitForSecondsRealtime(p.index == 0 ? 3.75f : .65f);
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
