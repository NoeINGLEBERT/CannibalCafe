import copy
import json
import unittest

from game import Invalid, read_output, request_for


def participant(index):
    profile = {
        "index": index, "name": f"Alex {index}", "age": 31, "pronoun": "They",
        "trait": "Bold", "occupation": "Chef",
        "prompts": ["Ask me about", "I go crazy for", "My ideal date involves"],
        "answers": ["my croissants", "late nights at the piano", "a country picnic"],
    }
    return {"profile": profile, "primary": "Lowercase only", "secondary": "Uses understatement",
            "subjects": ["Baking", "Playing Piano", "An outdoorsy date"]}


def result(lines):
    return {"done": True, "message": {"content": json.dumps({"lines": lines})}}


class SpeedEatingTests(unittest.TestCase):
    def setUp(self):
        self.speaker = participant(2)
        self.partner = participant(3)
        self.memory = {"a": 2, "b": 4, "aName": "Alex 2", "bName": "Alex 4",
                       "messages": [{"senderIndex": 4, "text": "can we split a tart?"}]}
        self.reply = {"speaker": self.speaker, "partner": self.partner["profile"],
                      "history": [], "memories": [self.memory], "secondsLeft": 120}

    def test_profile_requires_three_independent_answers(self):
        self.speaker["profile"]["answers"] = [None] * 3
        data = {"speaker": self.speaker}
        request = request_for("speed-profile", data, "local")
        self.assertEqual(request["format"]["properties"]["lines"]["minItems"], 3)
        self.assertIn("answer_order", request["messages"][0]["content"])
        model_input = json.loads(request["messages"][1]["content"])
        self.assertNotIn("subjects", model_input["speaker"])
        self.assertNotIn("prompts", model_input["speaker"]["profile"])
        self.assertNotIn("answers", model_input["speaker"]["profile"])
        self.assertEqual(model_input["answer_order"][0], {"complete": "Ask me about ___", "about": "Baking"})
        lines = ["fresh bread on sunday", "playing piano after dinner", "picnics in the woods"]
        self.assertEqual(read_output("speed-profile", data, result(lines)), {"lines": lines})
        full = ["Ask me about fresh bread on sunday", "I go crazy for playing piano after dinner",
                "My ideal date involves picnics in the woods"]
        self.assertEqual(read_output("speed-profile", data, result(full)), {"lines": lines})
        for bad in (lines[:2], [*lines, "extra"], self.speaker["subjects"], ["", *lines[1:]]):
            with self.subTest(bad=bad), self.assertRaises(Invalid):
                read_output("speed-profile", data, result(bad))

    def test_headings_and_topics_cannot_replace_the_answer(self):
        self.speaker["profile"]["prompts"] = ["I'm the type of texter who", "Ask me about", "I'll fall for you if"]
        self.speaker["profile"]["answers"] = [None] * 3
        self.speaker["subjects"] = ["", "Baking", "An outdoorsy date"]
        data = {"speaker": self.speaker}
        lines = ["I am the type of texter who hits send too early", "ask me about the sourdough incident",
                 "I ll fall for you if you carry the tent"]
        expected = ["hits send too early", "the sourdough incident", "you carry the tent"]
        self.assertEqual(read_output("speed-profile", data, result(lines))["lines"], expected)
        lines[2] = "I’ll fall for you if you carry the tent"
        self.assertEqual(read_output("speed-profile", data, result(lines))["lines"], expected)
        for bad in ["ASK ME ABOUT BAKING.", "Ask me about", "bread. I'll fall for you if you cook"]:
            with self.subTest(bad=bad), self.assertRaises(Invalid):
                read_output("speed-profile", data, result([lines[0], bad, lines[2]]))

    def test_two_truths_and_a_lie_needs_three_choices(self):
        self.speaker["profile"]["prompts"][0] = "Two truths and a lie"
        self.speaker["profile"]["answers"] = [None] * 3
        self.speaker["subjects"][0] = ""
        data = {"speaker": self.speaker}
        request = request_for("speed-profile", data, "local")
        self.assertIn("three different claims", request["messages"][1]["content"])
        lines = ["I climb, I sing, I dislike tea", "playing jazz", "picnics in the woods"]
        self.assertEqual(read_output("speed-profile", data, result(lines))["lines"][0], lines[0].lower())
        with self.assertRaises(Invalid):
            read_output("speed-profile", data, result(["I sing.", *lines[1:]]))

    def test_conditional_completion_is_a_clause_in_the_same_voice(self):
        self.speaker["profile"]["prompts"][2] = "I'll fall for you if"
        self.speaker["profile"]["answers"] = [None] * 3
        data = {"speaker": self.speaker}
        request = request_for("speed-profile", data, "local")
        order = json.loads(request["messages"][1]["content"])["answer_order"]
        self.assertIn("clause", order[2]["form"])
        lines = ["the first batch of sourdough", "Chopin at midnight", "You smelling like fresh basil"]
        with self.assertRaises(Invalid):
            read_output("speed-profile", data, result(lines))
        for line in ("You smell like fresh basil", "You bring fresh basil", "You sing when you cook",
                     "You're picking herbs in my garden"):
            lines[2] = line
            self.assertEqual(read_output("speed-profile", data, result(lines))["lines"][2], line.lower())

    def test_date_preference_uses_the_person_not_the_menu_description(self):
        self.speaker["subjects"][2] = "A richly marbled cut (Someone who tells dry jokes)"
        self.speaker["profile"]["answers"] = [None] * 3
        data = {"speaker": self.speaker}
        before = copy.deepcopy(data)
        raw = request_for("speed-profile", data, "local")["messages"][1]["content"]
        self.assertNotIn("marbled", raw)
        self.assertEqual(json.loads(raw)["answer_order"][2]["about"], "Someone who tells dry jokes")
        self.assertEqual(before, data)
        lines = ["baking bread at dawn", "Chopin at midnight", "someone who tells dry jokes"]
        with self.assertRaises(Invalid):
            read_output("speed-profile", data, result(lines))

    def test_music_request_calls_for_a_specific_recommendation(self):
        self.reply["history"] = [{"senderIndex": 3, "text": "Any music you'd recommend? 💜"}]
        request = request_for("speed-reply", self.reply, "local")
        self.assertIn("artist or track", request["messages"][0]["content"])
        for fragment in ("Try", "Listen to...", "I would recommend:"):
            with self.assertRaises(Invalid):
                read_output("speed-reply", self.reply, result([fragment]))
        self.assertEqual(read_output("speed-reply", self.reply, result(["Prince."]))["lines"], ["prince."])
        self.reply["history"][0]["text"] = "I'm an artist. How are you?"
        request = request_for("speed-reply", self.reply, "local")
        self.assertNotIn("artist or track", request["messages"][0]["content"])

    def test_simulated_dates_preserve_each_writers_case(self):
        self.partner["primary"] = "Overly formal"
        date = {"speaker": self.speaker, "partner": self.partner, "memories": []}
        lines = ["Hey there", "Good evening.", "Up for Jazz?", "With pleasure."]
        self.assertEqual(read_output("speed-date", date, result(lines))["lines"],
                         ["hey there", "Good evening.", "up for jazz?", "With pleasure."])

    def test_simulated_memory_contains_the_text_without_sender_labels(self):
        self.speaker["profile"]["name"] = "Rae Watts"
        self.partner["profile"]["name"] = "Ari Blake"
        date = {"speaker": self.speaker, "partner": self.partner, "memories": []}
        lines = ["Rae Watts: Early tomorrow?", "Ari: Meet at 8:30", "Ari, bring bread.", "Fine"]
        self.assertEqual(read_output("speed-date", date, result(lines))["lines"],
                         ["early tomorrow?", "meet at 8:30", "ari, bring bread.", "fine"])
        for first in ["Rae", "RAE WATTS", "Rae: "]:
            with self.subTest(first=first), self.assertRaises(Invalid):
                read_output("speed-date", date, result([first, *lines[1:]]))

    def test_only_one_wild_card_and_never_third(self):
        self.speaker["subjects"][0] = ""
        request_for("speed-reply", self.reply, "local")
        for subjects in (["", "", "camping"], ["violin", "skating", ""]):
            self.speaker["subjects"] = subjects
            with self.assertRaises(Invalid):
                request_for("speed-reply", self.reply, "local")

    def test_opening_and_reply_keep_persona_and_history_separate(self):
        request = request_for("speed-reply", self.reply, "local")
        self.assertIn("Open this conversation", request["messages"][0]["content"])
        self.reply["history"] = [{"senderIndex": 3, "text": "What did Alex 4 say?"}]
        request = request_for("speed-reply", self.reply, "local")
        self.assertIn("latest message", request["messages"][0]["content"])
        sent = json.loads(request["messages"][1]["content"])
        self.assertEqual(sent["memories"], [self.memory])
        self.assertEqual(sent["confirmed_exchanges"][0]["texts"][0]["from"], "Alex 4")
        self.assertEqual(sent["reply_to"], "What did Alex 4 say?")
        self.assertNotIn("subjects", sent["partner"])
        self.assertEqual(sent["speaker"]["primary"], "Lowercase only")
        self.assertEqual(read_output("speed-reply", self.reply, result(["a tart 😊"])), {"lines": ["a tart 😊"]})
        wrong = read_output("speed-reply", self.reply, result(["you mentioned the tart"]))
        self.assertIn("alex said", wrong["lines"][0])
        self.assertIn("split a tart", wrong["lines"][0])

    def test_memory_cannot_give_another_dates_scarf_to_the_player(self):
        memory = self.reply["memories"][0]
        memory["bName"] = "Sam Fox"
        memory["messages"][0]["text"] = "I left my blue scarf at the jazz club."
        self.reply["history"] = [{"senderIndex": 3, "text": "What did Sam forget?"}]

        def recall(line):
            return read_output("speed-reply", self.reply, result([line]))["lines"][0]

        for line in ("That blue scarf of yours. Still sitting on that booth chair.", "Your blue scarf.",
                     "It was my scarf.", "I lost the blue scarf", "That scarf is ours.", "Mine. A scarf."):
            with self.subTest(line=line):
                self.assertEqual(recall(line), "sam said “i left my blue scarf at the jazz club.”")
        self.assertEqual(recall("They left a blue scarf."), "they left a blue scarf.")
        memory["messages"][0]["text"] += " Near the stage." * 7
        clipped = recall("Your blue scarf.")
        self.assertTrue(clipped.startswith("sam said “i left my blue scarf"))
        self.assertTrue(clipped.endswith("…”"))
        self.assertLessEqual(len(clipped), 140)

    def test_rejects_leaked_roles_foreign_memories_and_unsupported_options(self):
        stranger = dict(self.memory, a=5)
        for changes in ({"partner": self.partner}, {"partner": self.speaker["profile"]},
                        {"history": [{"senderIndex": 5, "text": "no"}]}, {"memories": [stranger]},
                        {"secondsLeft": 121}, {"model": "other"}, {"history": [{"senderIndex": 3, "text": "a" * 281}]}):
            with self.subTest(changes=changes), self.assertRaises(Invalid):
                request_for("speed-reply", {**self.reply, **changes}, "local")

    def test_simulation_uses_both_roles_and_fits_the_cycle(self):
        date = {"speaker": self.speaker, "partner": self.partner, "memories": [self.memory]}
        before = copy.deepcopy(date)
        request = request_for("speed-date", date, "local")
        self.assertEqual(date, before)
        sent = json.loads(request["messages"][1]["content"])
        self.assertEqual(sent["topic"], {"prompt": "My ideal date involves", "answer": "a country picnic"})
        self.assertEqual(sent["memories"], [])
        for side in ("speaker", "partner"):
            self.assertEqual(sent[side]["primary"], date[side]["primary"])
            self.assertEqual(sent[side]["profile"]["index"], date[side]["profile"]["index"])
            self.assertNotIn("subjects", sent[side])
            self.assertNotIn("answers", sent[side]["profile"])
        self.assertEqual(request["format"]["properties"]["lines"]["maxItems"], 4)
        lines = ["hey", "hey you", "coffee?", "black please"]
        self.assertEqual(read_output("speed-date", date, result(lines)), {"lines": lines})
        for bad in (["x" * 100] * 4, ["a\nb"] * 4, lines[:3]):
            with self.assertRaises(Invalid):
                read_output("speed-date", date, result(bad))

    def test_simulated_rematch_changes_topic_without_leaking_other_dates(self):
        shared = {"a": 3, "b": 2, "aName": "Alex 3", "bName": "Alex 2",
                  "messages": [{"senderIndex": 3, "text": "Picnic tomorrow?"}]}
        date = {"speaker": self.speaker, "partner": self.partner, "memories": [shared, self.memory]}
        sent = json.loads(request_for("speed-date", date, "local")["messages"][1]["content"])
        self.assertEqual(sent["memories"], [shared])
        self.assertEqual(sent["topic"], {"prompt": "Ask me about", "answer": "my croissants"})

    def test_voice_is_stable_without_automatic_signatures(self):
        self.reply["history"] = [{"senderIndex": 2, "text": "ngl, fresh bread lol"},
                                 {"senderIndex": 3, "text": "even with butter?"}]
        answer = read_output("speed-reply", self.reply, result(["NGL, salted butter please lol"]))
        self.assertEqual(answer, {"lines": ["salted butter please"]})
        for line in ("ngl, fresh bread lol", "lol", "Assistant: sure"):
            with self.assertRaises(Invalid):
                read_output("speed-reply", self.reply, result([line]))

    def test_style_and_short_timing(self):
        self.reply["secondsLeft"] = 60
        self.speaker["primary"] = "Overuse internet slang"
        request = request_for("speed-reply", self.reply, "local")
        self.assertIn("one minute", request["messages"][0]["content"])
        self.assertIn("At most one slang", request["messages"][0]["content"])
        self.assertFalse(request["think"])
        self.assertLessEqual(request["options"]["num_predict"], 75)
        self.assertEqual(request["keep_alive"], "25m")


if __name__ == "__main__":
    unittest.main()
