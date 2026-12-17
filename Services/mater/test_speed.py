import copy
import json
import unittest

from game import Invalid, TASTE_CONTEXTS, TASTE_WORDS, card_quality, matches_taste, read_output, request_for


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
        self.assertEqual(request["format"]["required"], self.speaker["profile"]["prompts"][:2])
        self.assertIn("answer_order", request["messages"][0]["content"])
        model_input = json.loads(request["messages"][1]["content"])
        self.assertNotIn("subjects", model_input["speaker"])
        self.assertNotIn("prompts", model_input["speaker"]["profile"])
        self.assertNotIn("answers", model_input["speaker"]["profile"])
        first = model_input["answer_order"][0]
        self.assertEqual(first["complete"], "Ask me about ___")
        self.assertEqual(first["about"], "Baking")
        self.assertIn("angle", first)
        lines = ["fresh bread on sunday", "playing piano after dinner", "picnics in the woods"]
        self.assertEqual(read_output("speed-profile", data, result(lines)), {"lines": lines})
        full = ["Ask me about fresh bread on sunday", "I go crazy for playing piano after dinner",
                "My ideal date involves picnics in the woods"]
        self.assertEqual(read_output("speed-profile", data, result(full)), {"lines": lines})
        for bad in (lines[:2], [*lines, "extra"], self.speaker["subjects"], ["", *lines[1:]]):
            with self.subTest(bad=bad), self.assertRaises(Invalid):
                read_output("speed-profile", data, result(bad))

    def test_profile_keeps_unrelated_job_out_of_the_anecdote(self):
        self.speaker["profile"]["answers"] = [None] * 3
        data = {"speaker": self.speaker}
        before = copy.deepcopy(data)
        profile = request_for("speed-profile", data, "local")
        role = json.loads(profile["messages"][1]["content"])["speaker"]
        self.assertNotIn("occupation", role["profile"])
        self.assertEqual(role["primary"], self.speaker["primary"])
        answers = json.loads(profile["messages"][1]["content"])["answer_order"]
        self.assertIn("angle", answers[0])
        preference = request_for("speed-profile", data, "local", wish=True)
        self.assertIn("notice", json.loads(preference["messages"][1]["content"])["preference"])
        self.assertNotIn("Baking", preference["messages"][1]["content"])
        self.assertNotIn("notice", answers[0])
        self.assertEqual(before, data)
        self.reply["history"] = [{"senderIndex": 3, "text": "Where do you work?"}]
        self.speaker["profile"]["answers"] = participant(2)["profile"]["answers"]
        chat = request_for("speed-reply", self.reply, "local")
        self.assertEqual(json.loads(chat["messages"][1]["content"])["speaker"]["profile"]["occupation"], "Chef")

    def test_incomplete_blanks_and_markup_cannot_reach_the_card(self):
        self.speaker["profile"]["answers"] = [None] * 3
        self.speaker["profile"]["prompts"][0] = "Buy me a coffee and I'll explain"
        data = {"speaker": self.speaker}
        for bad in ["you why I bake at night", "___ my first cake", "**my collapsed cake**"]:
            with self.subTest(line=bad), self.assertRaises(Invalid):
                read_output("speed-profile", data, result([bad, "a piano recital", "a day in the park"]))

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
        request = request_for("speed-profile", data, "local", wish=True)
        order = json.loads(request["messages"][1]["content"])["preference"]
        self.assertIn("clause", order["form"])
        lines = ["the first batch of sourdough", "Chopin at midnight", "You smelling like fresh basil"]
        with self.assertRaises(Invalid):
            read_output("speed-profile", data, result(lines))
        for line in ("You smell like fresh basil", "You bring fresh basil", "You sing when you cook",
                     "You're picking herbs in my garden"):
            lines[2] = line
            self.assertEqual(read_output("speed-profile", data, result(lines))["lines"][2], line.lower())

    def test_invitation_does_not_repeat_the_printed_heading(self):
        self.speaker["profile"]["answers"] = [None] * 3
        self.speaker["subjects"][2] = "A carefully plated cut with a glossy glaze (Someone with style)"
        data = {"speaker": self.speaker}
        lines = ["baking bread at dawn", "Chopin at midnight", ""]
        for heading in ("Together, we could", "Instead of drinks, let's"):
            self.speaker["profile"]["prompts"][2] = heading
            for invitation in ("", "Let’s ", "let's ", "we could ", heading + " "):
                plan = "get dressed up and sneak into a gallery"
                lines[2] = invitation + plan
                self.assertEqual(read_output("speed-profile", data, result(lines))["lines"][2], plan)
            for bad in ("Let's get dressed", "we could go somewhere quiet tonight", "I like polished shoes"):
                with self.assertRaises(Invalid):
                    read_output("speed-profile", data, result(lines[:2] + [bad]))
        self.speaker["profile"]["prompts"][2] = "An essential to a successful first date is"
        with self.assertRaises(Invalid):
            read_output("speed-profile", data, result(lines[:2] + ["I love your polished leather shoes"]))

    def test_date_preference_uses_both_the_person_and_the_menu_description(self):
        self.speaker["subjects"][2] = "A richly marbled cut (Someone who tells dry jokes)"
        self.speaker["profile"]["answers"] = [None] * 3
        data = {"speaker": self.speaker}
        before = copy.deepcopy(data)
        raw = request_for("speed-profile", data, "local", wish=True)["messages"][1]["content"]
        self.assertEqual(json.loads(raw)["preference"]["menu_hint"], "A richly marbled cut")
        self.assertEqual(json.loads(raw)["preference"]["about"], "Someone who tells dry jokes")
        self.assertEqual(before, data)
        lines = ["baking bread at dawn", "Chopin at midnight", "someone who tells dry jokes"]
        with self.assertRaises(Invalid):
            read_output("speed-profile", data, result(lines))

    def test_looking_for_requires_a_hint_and_is_a_fact_for_later_dates(self):
        self.speaker["subjects"][2] = "A cut that rewards slow cooking (Someone reserved who opens up over time)"
        self.speaker["profile"]["answers"] = [None] * 3
        data = {"speaker": self.speaker}
        request = request_for("speed-profile", data, "local", wish=True)
        last = json.loads(request["messages"][1]["content"])["preference"]
        self.assertIn("slow cooking", last["menu_hint"])
        self.assertIn("opens up", last["about"])
        lines = ["baking the world's longest baguette", "that piano at the station", "walking around the block"]
        with self.assertRaises(Invalid):
            read_output("speed-profile", data, result(lines))
        lines[2] = "a slow dance with someone who takes time to open up"
        card = self.speaker["profile"]
        card["answers"] = read_output("speed-profile", data, result(lines))["lines"]
        self.reply["history"] = [{"senderIndex": 3, "text": "What's your ideal date?"}]
        prompt = request_for("speed-reply", self.reply, "local")["messages"][1]["content"]
        self.assertEqual(json.loads(prompt)["my_card_detail"]["my_answer"], lines[2])
        self.assertNotIn("slow cooking", prompt)

    def test_personal_jokers_match_this_role_only(self):
        card = self.speaker["profile"]
        card["answers"] = [None] * 3
        self.speaker["subjects"][1] = ""
        for heading in ("I have the same energy as", "My love language is", "I'm the type of texter who",
                        "My texting style is best described as"):
            card["prompts"][1] = heading
            request = request_for("speed-profile", {"speaker": self.speaker}, "local")
            slots = json.loads(request["messages"][1]["content"])["answer_order"]
            self.assertEqual(slots[0]["about"], "Baking")
            if "text" in heading:
                self.assertIn("owercase", slots[1]["about"])
            else:
                self.assertEqual(slots[1]["about"], {"work": "Chef", "trait": "Bold"})

    def test_each_preference_has_a_context_and_an_independent_culinary_cue(self):
        self.assertEqual(set(TASTE_WORDS), set(TASTE_CONTEXTS))
        self.assertEqual(len(TASTE_CONTEXTS), 20)
        self.assertFalse(matches_taste("An aged cut", "we get to meet again"))
        self.assertTrue(matches_taste("An aged cut", "sharing stories with a seasoned traveler"))
        self.assertTrue(matches_taste("A carefully plated cut", "you like dressing up for the opera"))

    def test_texting_joker_itself_shows_the_writing_style(self):
        self.speaker["primary"] = "Repeating punctuation"
        self.speaker["profile"]["prompts"][1] = "I'm the type of texter who"
        self.assertEqual(card_quality(self.speaker, ["my baking win!!", "texts friends a lot"]), (1, 2))
        self.assertEqual(card_quality(self.speaker, ["my baking win", "sends 'meet me at ten??'"]), (2, 2))

    def test_private_bluff_order_survives_a_follow_up_question(self):
        card = self.speaker["profile"]
        card["prompts"][1] = "Two truths and a lie"
        raw = {"My ideal date involves": "a long picnic in the woods",
               "Two truths and a lie": {"work": "I run the grill", "hobby": "I bake for friends",
                                       "bluff": "I play the harp"},
               "Ask me about": "my first baking contest"}
        response = {"done": True, "message": {"content": json.dumps(raw)}}
        for position in range(1, 4):
            self.speaker["subjects"][1] = str(position)
            card["answers"] = [None] * 3
            data = {"speaker": self.speaker}
            request = request_for("speed-profile", data, "local")
            self.assertEqual(request["format"]["properties"][card["prompts"][1]]["type"], "object")
            card["answers"] = read_output("speed-profile", data, response)["lines"]
            self.assertEqual(card["answers"][0], "my first baking contest")
            self.assertEqual(card["answers"][1].split("; ")[position - 1], "i play the harp")
            self.reply["history"] = [{"senderIndex": 3, "text": "Which one was a lie?"}]
            request = request_for("speed-reply", self.reply, "local")
            detail = json.loads(request["messages"][1]["content"])["my_card_detail"]
            self.assertEqual((detail["lie_number"], detail["bluff"]), (position, "i play the harp"))

    def test_unrecognized_headings_do_not_reach_the_model_schema(self):
        card = self.speaker["profile"]
        card["answers"] = [None] * 3
        for heading in ("Invented question", card["prompts"][1]):
            card["prompts"][0] = heading
            with self.assertRaises(Invalid):
                request_for("speed-profile", {"speaker": self.speaker}, "local")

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

    def test_new_recommendation_is_aware_of_this_pairs_prior_choices(self):
        question = {"senderIndex": 3, "text": "Any music you'd recommend?"}
        self.memory["messages"] = [{"senderIndex": 4, "text": question["text"]},
                                   {"senderIndex": 2, "text": "An unrelated artist"}]
        self.reply["memories"].append({
            "a": 3, "b": 2, "aName": "Alex 3", "bName": "Alex 2",
            "messages": [question, {"senderIndex": 2, "text": "Aretha Franklin."},
                         {"senderIndex": 2, "text": "Especially live."}]})
        self.reply["history"] = [question, {"senderIndex": 2, "text": "Stevie Wonder."}, question]
        request = request_for("speed-reply", self.reply, "local")
        body = json.loads(request["messages"][1]["content"])
        self.assertEqual(body["previous_picks"], ["Aretha Franklin.", "Stevie Wonder."])
        self.assertNotIn("An unrelated artist", str(body))
        self.assertIn("DIFFERENT artist", request["messages"][0]["content"])
        self.reply["history"] = [{"senderIndex": 3, "text": "Which song did you recommend last time?"}]
        recall = request_for("speed-reply", self.reply, "local")
        self.assertNotIn("previous_picks", json.loads(recall["messages"][1]["content"]))
        self.assertNotIn("DIFFERENT artist", recall["messages"][0]["content"])
        self.reply["history"] = [{"senderIndex": 3, "text": "A different song than last time? Any suggestions?"}]
        fresh = request_for("speed-reply", self.reply, "local")
        self.assertEqual(json.loads(fresh["messages"][1]["content"])["previous_picks"], ["Aretha Franklin."])

    def test_repeated_invitation_does_not_replay_the_old_exchange(self):
        question = {"senderIndex": 3, "text": "Would you like to meet for tea tomorrow?"}
        self.reply["memories"].append({
            "a": 3, "b": 2, "aName": "Alex 3", "bName": "Alex 2",
            "messages": [{"senderIndex": 3, "text": "I lost my blue scarf at the jazz club."},
                         question, {"senderIndex": 2, "text": "Sure, I'd love that."},
                         {"senderIndex": 2, "text": "Wear the blue scarf."}]})
        self.reply["history"] = [{"senderIndex": 2, "text": "Any news about your scarf?"},
                                 {"senderIndex": 3, "text": question["text"].upper()}]
        before = copy.deepcopy(self.reply)
        request = request_for("speed-reply", self.reply, "local")
        payload = json.loads(request["messages"][1]["content"])
        self.assertEqual(payload["my_previous_answer"], "Sure, I'd love that.")
        self.assertEqual([m["from"] for m in payload["history"]], ["me", "my_date"])
        self.assertNotIn("Wear the blue scarf", str(payload))
        self.assertEqual(before, self.reply)
        self.reply["history"][-1]["text"] = "Should we meet for lunch?"
        request = request_for("speed-reply", self.reply, "local")
        self.assertNotIn("my_previous_answer", request["messages"][1]["content"])

    def test_lost_items_wait_for_their_owner_to_report_recovery(self):
        self.memory["messages"] = [{"senderIndex": 4, "text": "I lost my ticket at the station."}]
        self.reply["memories"].append({
            "a": 3, "b": 2, "aName": "Alex 3", "bName": "Alex 2",
            "messages": [{"senderIndex": 3, "text": "I misplaced my yellow umbrella on the bus."},
                         {"senderIndex": 2, "text": "I found my umbrella."}]})
        self.reply["history"] = [{"senderIndex": 3, "text": "I lost a silver watch on my way home. Lunch?"}]
        for line in ("Bring that umbrella", "Wear the silver watch", "show me your watch"):
            with self.subTest(line=line), self.assertRaises(Invalid):
                read_output("speed-reply", self.reply, result([line]))
        for line in ("bring your ticket", "bring your watch if you find it", "bring another umbrella"):
            self.assertEqual(read_output("speed-reply", self.reply, result([line]))["lines"], [line])
        self.reply["history"].append({"senderIndex": 3, "text": "I finally found it!"})
        self.assertEqual(read_output("speed-reply", self.reply, result(["wear your watch"]))["lines"],
                         ["wear your watch"])
        self.reply["bubbles"] = 2
        with self.assertRaises(Invalid):
            read_output("speed-reply", self.reply, result(["yes", "carry your umbrella"]))
        self.reply["history"].append({"senderIndex": 3, "text": "My umbrella turned up."})
        pair = ["take your umbrella", "it might rain"]
        self.assertEqual(read_output("speed-reply", self.reply, result(pair))["lines"], pair)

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
        self.assertEqual(sent["memories"], [])
        self.assertEqual(sent["confirmed_exchanges"][0]["texts"][0]["from"], "Alex 4")
        self.assertEqual(sent["reply_to"], "What did Alex 4 say?")
        self.assertNotIn("subjects", sent["partner"])
        self.assertEqual(sent["speaker"]["primary"], "Lowercase only")
        self.assertEqual(read_output("speed-reply", self.reply, result(["a tart 😊"])), {"lines": ["a tart 😊"]})
        with self.assertRaises(Invalid):
            read_output("speed-reply", self.reply, result(["you mentioned the tart"]))

    def test_artificial_prepared_quotes_are_never_returned(self):
        self.memory["bName"] = "Sam Fox"
        self.memory["messages"][0]["text"] = "I left my blue scarf at the jazz club."
        self.reply["history"] = [{"senderIndex": 3, "text": "What did Sam forget?"}]
        for bad in ("That blue scarf of yours. Still sitting at the booth.", "Your blue scarf.",
                    "It was my scarf.", "I lost the blue scarf", "That scarf is ours.", "Mine. A scarf."):
            with self.subTest(line=bad), self.assertRaises(Invalid):
                read_output("speed-reply", self.reply, result([bad]))
        self.assertEqual(read_output("speed-reply", self.reply, result(["They left a blue scarf."]))["lines"],
                         ["they left a blue scarf."])

    def test_reunion_remembers_the_other_writer_even_on_an_empty_chat(self):
        shared = {"a": 3, "b": 2, "aName": "Alex 3", "bName": "Alex 2",
                  "messages": [{"senderIndex": 2, "text": "Do you like jazz?"},
                               {"senderIndex": 3, "text": "My cat is called Hazel."},
                               {"senderIndex": 2, "text": "I love old bookstores."},
                               {"senderIndex": 3, "text": "bye"}]}
        self.reply["memories"].append(shared)
        for history in ([], [{"senderIndex": 3, "text": "hey!"}]):
            self.reply["history"] = history
            request = request_for("speed-reply", self.reply, "local")
            sent = json.loads(request["messages"][1]["content"])
            self.assertEqual(sent["memories"], [])
            self.assertEqual(sent["partner_detail"], {"from": "Alex 3", "text": "My cat is called Hazel."})
            self.assertEqual(sent["include_exact_detail"], "Hazel")
            self.assertEqual(sent["partner_subject"], {"relation": "cat", "name": "Hazel"})
            self.assertNotIn("occupation", sent["speaker"]["profile"])
            self.assertNotIn("opening_focus", sent)
            self.assertNotIn("confirmed_exchanges", sent)
            self.assertIn("reunion", request["messages"][0]["content"])
            with self.assertRaises(Invalid):
                read_output("speed-reply", self.reply, result(["do you like jazz?"]))
            with self.assertRaises(Invalid):
                read_output("speed-reply", self.reply, result(["How is your terrier?"]))
            with self.assertRaises(Invalid):
                read_output("speed-reply", self.reply, result(["how did Hazel end up being your name?"]))
            self.assertEqual(read_output("speed-reply", self.reply, result(["How is Hazel?"]))["lines"], ["how is hazel?"])
        shared["messages"][1]["text"] = "I lost a red notebook on the train. Have you ever lost anything?"
        self.reply["history"] = [{"senderIndex": 3, "text": "Do you remember me?"}]
        payload = json.loads(request_for("speed-reply", self.reply, "local")["messages"][1]["content"])
        self.assertEqual(payload["include_exact_detail"], "notebook")
        self.assertEqual(payload["memories"][0]["from"], "Alex 3")
        self.assertEqual(payload["memories"][0]["written_by"], "my_date")

    def test_player_opening_with_a_memory_question_gets_an_answer(self):
        self.reply["memories"].append({
            "a": 3, "b": 2, "aName": "Alex 3", "bName": "Alex 2",
            "messages": [{"senderIndex": 3, "text": "My cat is called Hazel."}]})
        self.reply["history"] = [{"senderIndex": 3, "text": "Hey, do you remember me?"}]
        request = request_for("speed-reply", self.reply, "local")
        body = json.loads(request["messages"][1]["content"])
        self.assertEqual(body["include_exact_detail"], "Hazel")
        self.assertEqual(body["memories"][0]["text"], "My cat is called Hazel.")
        self.assertNotIn("approach", body)
        self.assertIn("Do not ask", request["messages"][0]["content"])
        with self.assertRaises(Invalid):
            read_output("speed-reply", self.reply, result(["Still feeding Hazel by hand?"]))
        read_output("speed-reply", self.reply, result(["you told me about your cat hazel"]))
        self.reply["history"] = [{"senderIndex": 3, "text": "round two!"}]
        self.assertIn("approach", json.loads(request_for("speed-reply", self.reply, "local")["messages"][1]["content"]))

    def test_memory_question_after_reunion_is_not_a_second_opener(self):
        self.reply["memories"].append({
            "a": 3, "b": 2, "aName": "Alex 3", "bName": "Alex 2",
            "messages": [{"senderIndex": 3, "text": "My cat is called Hazel."},
                         {"senderIndex": 2, "text": "Mine spends the day sleeping"},
                         {"senderIndex": 3, "text": "What music should I play?"},
                         {"senderIndex": 2, "text": "I usually put on Janelle Monáe"}]})
        self.reply["history"] = [{"senderIndex": 2, "text": "did hazel ever knock anything off the counter"},
                                 {"senderIndex": 3, "text": "Do you remember me?"}]
        for count in (1, 2):
            self.reply["bubbles"] = count
            request = request_for("speed-reply", self.reply, "local")
            sent = json.loads(request["messages"][1]["content"])
            self.assertNotIn("opening_focus", sent)
            self.assertNotIn("include_exact_detail", sent)
            self.assertNotIn("approach", sent)
            self.assertNotIn("partner_detail", sent)
            self.assertNotIn("split a tart", request["messages"][1]["content"])
            self.assertEqual(sent["memories"][0]["written_by"], "my_date")
            self.assertEqual(sent["memories"][-1], {"from": "Alex 2", "written_by": "me",
                                                     "text": "I usually put on Janelle Monáe"})
            self.assertIn("You supplied the pick", request["messages"][0]["content"])
            for wrong in ("your janelle pick stuck with me", "you suggested janelle", "I asked you for music"):
                with self.assertRaises(Invalid):
                    read_output("speed-reply", self.reply, result([wrong] * count))
            self.assertIn("Do not ask", request["messages"][0]["content"])
            good = ["i suggested janelle monáe", "i'm still humming her song"][:count]
            self.assertEqual(read_output("speed-reply", self.reply, result(good))["lines"], good)
            for repeated in ("does hazel still knock things off counters?", "did you see your cat on the counter",
                             "does hazel still knock things off counters"):
                with self.assertRaises(Invalid):
                    read_output("speed-reply", self.reply, result([repeated] + good[1:]))
        self.reply["history"][0]["text"] = "hi there"
        request = request_for("speed-reply", self.reply, "local")
        self.assertEqual(json.loads(request["messages"][1]["content"])["include_exact_detail"], "Hazel")
        self.reply["memories"][-1]["messages"] = [{"senderIndex": 3, "text": "Hi!"}]
        request = request_for("speed-reply", self.reply, "local")
        self.assertEqual(json.loads(request["messages"][1]["content"])["memories"],
                         [{"from": "Alex 3", "written_by": "my_date", "text": "Hi!"}])

    def test_openers_have_a_choice_of_four_facts_and_random_sampling(self):
        from unittest.mock import patch
        with patch("game.secrets.randbits", side_effect=[11, 12, 13, 14]):
            focuses = []
            for slot in range(4):
                request = request_for("speed-reply", {**self.reply, "focus": slot}, "local")
                self.assertEqual(request["options"]["seed"], slot + 11)
                sent = json.loads(request["messages"][1]["content"])
                self.assertEqual(sent["opening_focus"]["from"], "Alex 3")
                self.assertEqual(sent["memories"], [])
                self.assertNotIn("can we split a tart?", request["messages"][1]["content"])
                focuses.append(sent["opening_focus"])
            self.assertEqual([m["answer"] for m in focuses[:3]], self.partner["profile"]["answers"])
            self.assertEqual(focuses[3]["occupation"], self.partner["profile"]["occupation"])

    def test_double_is_two_messages_from_the_model(self):
        self.reply.update(history=[{"senderIndex": 3, "text": "Do you sing?"}], bubbles=2)
        request = request_for("speed-reply", self.reply, "local")
        self.assertEqual(request["format"]["properties"]["lines"]["minItems"], 2)
        self.assertIn("TWO", request["messages"][0]["content"])
        pair = ["only when the neighbours are out", "they just moved out actually"]
        self.assertEqual(read_output("speed-reply", self.reply, result(pair))["lines"], pair)
        for lines in (pair[:1], [pair[0], pair[0]], ["i'm a chatbot", pair[1]]):
            with self.assertRaises(Invalid):
                read_output("speed-reply", self.reply, result(lines))
        for change in ({"history": []}, {"secondsLeft": 10}, {"bubbles": True}, {"bubbles": 3},
                       {"focus": -1}, {"focus": 4}, {"focus": "music"}):
            with self.subTest(change=change), self.assertRaises(Invalid):
                request_for("speed-reply", {**self.reply, **change}, "local")

    def test_personal_question_uses_the_generated_anecdote(self):
        self.speaker["profile"]["answers"][0] = "the pastry I found on the roof of a bus"
        self.reply["history"] = [{"senderIndex": 3, "text": "Tell me about your baking story"}]
        request = request_for("speed-reply", self.reply, "local")
        sent = json.loads(request["messages"][1]["content"])
        self.assertEqual(sent["my_card_detail"]["my_answer"], self.speaker["profile"]["answers"][0])
        self.assertIn("develop", sent["my_card_detail"])
        self.reply["history"][-1]["text"] = "Where was the pastry?"
        direct = json.loads(request_for("speed-reply", self.reply, "local")["messages"][1]["content"])
        self.assertNotIn("develop", direct["my_card_detail"])
        self.assertNotIn("piano", request["messages"][1]["content"])
        self.reply["history"][-1]["text"] = "Do you have any pets?"
        sent = json.loads(request_for("speed-reply", self.reply, "local")["messages"][1]["content"])
        self.assertNotIn("my_card_detail", sent)

    def test_new_question_is_not_about_a_word_in_the_players_own_story(self):
        self.reply["history"] = [{"senderIndex": 2, "text": "How did that go?"},
                                 {"senderIndex": 3, "text": "I make croissants on Thursday nights. What do you play?"}]
        before = copy.deepcopy(self.reply)
        body = json.loads(request_for("speed-reply", self.reply, "local")["messages"][1]["content"])
        self.assertNotIn("my_card_detail", body)
        self.assertEqual([m["from"] for m in body["history"]], ["me", "my_date"])
        self.assertEqual(body["reply_to"], self.reply["history"][-1]["text"])
        self.assertEqual(self.reply, before)
        self.reply["history"][-1]["text"] = "I bake too. What happened to your croissants?"
        body = json.loads(request_for("speed-reply", self.reply, "local")["messages"][1]["content"])
        self.assertEqual(body["my_card_detail"]["my_answer"], "my croissants")
        self.reply["history"][-1]["text"] = "Your piano nights sound fun. How did you start?"
        body = json.loads(request_for("speed-reply", self.reply, "local")["messages"][1]["content"])
        self.assertEqual(body["my_card_detail"]["my_answer"], "late nights at the piano")

    def test_secondary_habit_is_optional_and_counts_exchanges_not_bubbles(self):
        self.speaker["secondary"] = "Adds hashtags to end messages"

        def style():
            body = json.loads(request_for("speed-reply", self.reply, "local")["messages"][1]["content"])
            self.assertEqual(body["speaker"]["primary"], self.speaker["primary"])
            return body["speaker"].get("secondary")

        self.assertIsNone(style())
        self.reply["history"].extend([{"senderIndex": 2, "text": "Still awake?"},
                                      {"senderIndex": 3, "text": "Yes! Are you tired?"}])
        self.assertIsNone(style())
        self.reply["history"].extend([{"senderIndex": 2, "text": "Not yet"},
                                      {"senderIndex": 2, "text": "Still at work"},
                                      {"senderIndex": 3, "text": "Long day?"}])
        self.assertEqual(style(), self.speaker["secondary"])
        self.reply["history"].extend([{"senderIndex": 2, "text": "A little"},
                                      {"senderIndex": 3, "text": "Need a break?"}])
        self.assertIsNone(style())

    def test_hashtag_signatures_are_not_repeated_or_confused_with_the_other_person(self):
        self.reply["history"] = [{"senderIndex": 3, "text": "Back already? #fast"}]
        self.reply["bubbles"] = 2
        read_output("speed-reply", self.reply, result(["yes #home", "forgot my keys"]))
        with self.assertRaises(Invalid):
            read_output("speed-reply", self.reply, result(["yes #home", "oops #again"]))
        self.reply["history"].extend([{"senderIndex": 2, "text": "yes #home"},
                                      {"senderIndex": 3, "text": "working on anything?"}])
        for line in ("a new song #jazz!", "(checking)"):
            with self.assertRaises(Invalid):
                read_output("speed-reply", self.reply, result([line, "more later"]))
        read_output("speed-reply", self.reply, result(["a tune in F#", "take #42"]))

    def test_incomplete_card_needs_a_new_generation(self):
        self.speaker["profile"]["prompts"][2] = "The best nights are when"
        self.speaker["profile"]["answers"] = [None] * 3
        data = {"speaker": self.speaker}
        for line in ("someone who remembers my dog's name", "when I see the", "when we go out"):
            with self.subTest(line=line), self.assertRaises(Invalid):
                read_output("speed-profile", data, result(["a runaway recipe", "dancing slowly", line]))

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
        self.assertIn("90 seconds", request["messages"][0]["content"])
        self.assertIn("At most one slang", request["messages"][0]["content"])
        self.assertFalse(request["think"])
        self.assertLessEqual(request["options"]["num_predict"], 75)
        self.assertEqual(request["keep_alive"], "25m")


if __name__ == "__main__":
    unittest.main()
