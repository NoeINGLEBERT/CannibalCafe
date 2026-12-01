import json
import unittest

from game import Invalid, REPLY_TEXT_LIMIT, read_output, request_for
from verify import reply_payload, village


def ollama_answer(text, reason="stop", done=True):
    return {"done": done, "done_reason": reason, "message": {"content": text}}


class ReplyOutputTests(unittest.TestCase):
    def test_reply_budget_keeps_the_short_sms_instruction(self):
        npc, _, _, player = village()
        request = request_for("reply", reply_payload(npc, player, "Tu me racontes ?"), "local")
        self.assertEqual(request["options"]["num_predict"], 144)
        self.assertIn("une ou deux phrases courtes", request["messages"][0]["content"])

    def test_length_keeps_a_completed_sentence_before_an_unfinished_tail(self):
        output = ollama_answer("J’ai parlé à M. Dupont près du café. Il m’a dit que", "length")
        self.assertEqual(read_output("reply", {}, output), {"text": "J’ai parlé à M. Dupont près du café."})

    def test_length_keeps_no_more_than_two_completed_sentences(self):
        output = ollama_answer("Il m’a donné la clé. Je l’ai gardée ! Elle est bleue. Je crois que", "length")
        self.assertEqual(read_output("reply", {}, output), {"text": "Il m’a donné la clé. Je l’ai gardée !"})

    def test_length_rejects_empty_or_unfinished_output(self):
        for text in ("", "Je pensais que", "Je pensais que...", "M. Dupont m’a dit que",
                     "Il m’a dit : « Je t’attends au café. Et demain"):
            with self.subTest(text=text), self.assertRaises(Invalid):
                read_output("reply", {}, ollama_answer(text, "length"))

    def test_length_rejects_json_and_markdown_envelopes(self):
        for text in ('{"role":"assistant","content":"C’était au café. Je',
                     '["C’était au café. Je', '```texte\nC’était au café. Je',
                     '**C’était au café. Je', '> C’était au café. Je', '1. C’était au café. Je'):
            with self.subTest(text=text), self.assertRaises(Invalid):
                read_output("reply", {}, ollama_answer(text, "length"))

    def test_length_keeps_only_the_prefix_that_fits_the_normal_reply_limit(self):
        long_sentence = "x" * REPLY_TEXT_LIMIT + "."
        with self.assertRaises(Invalid):
            read_output("reply", {}, ollama_answer(long_sentence, "length"))
        output = ollama_answer("Oui. " + long_sentence, "length")
        self.assertEqual(read_output("reply", {}, output), {"text": "Oui."})

    def test_normal_reply_still_accepts_plain_text_and_a_complete_envelope(self):
        text = "Je l’ai retrouvée"
        envelope = json.dumps({"role": "assistant", "content": text})
        for content in (text, envelope):
            self.assertEqual(read_output("reply", {}, ollama_answer(content)), {"text": text})
        with self.assertRaises(Invalid):
            read_output("reply", {}, ollama_answer("Je l’ai retrouvée.", "length", done=False))

    def test_length_stays_invalid_for_bios_and_conversation_batches(self):
        for operation, text in (("bio", "Je tiens le café."), ("conversations", '{"conversations": []}')):
            with self.subTest(operation=operation), self.assertRaises(Invalid):
                read_output(operation, {}, ollama_answer(text, "length"))


if __name__ == "__main__":
    unittest.main()
