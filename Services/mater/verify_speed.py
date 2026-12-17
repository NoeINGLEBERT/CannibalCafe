"""Fictional 90-second date against the deployed relay or a temporary loopback instance."""
import argparse
import asyncio
import re
import statistics

from verify import GameApi, VerificationError, success


def check(base, variety=False):
    api = GameApi(base)
    api.session()
    speaker = {
        "profile": {"index": 0, "name": "Rae Watts", "age": 28, "pronoun": "She",
                    "trait": "Playful", "occupation": "Florist",
                    "prompts": ["My guilty pleasure is", "My texting style is best described as",
                                "I'll fall for you if"], "answers": [None] * 3},
        "primary": "Overuse internet slang", "secondary": "Uses understatement",
        "subjects": ["Jazz Music", "", "A cut that rewards slow cooking (Someone reserved who opens up over time)"]}
    partner = {
        "profile": {"index": 1, "name": "Ari Blake", "age": 35, "pronoun": "They",
                    "trait": "Shy", "occupation": "Baker",
                    "prompts": ["Ask me about", "I go crazy for", "My ideal date involves"],
                    "answers": ["my croissants", "late nights at the piano", "a country picnic"]},
        "primary": "Lowercase only", "secondary": "Uses understatement",
        "subjects": ["Baking", "Playing Piano", "An outdoorsy date"]}

    def generate(route, body, count):
        response = api.request("/v1/" + route, body, timeout=48)
        # Match SpeedEatingAI.Request for invalid profiles, replies and dates.
        if response[:2] == (502, {"error": "invalid_model_response"}):
            print(route, "rejected, requesting one replacement", flush=True)
            response = api.request("/v1/" + route, body, timeout=48)
        lines = success(response, route).get("lines")
        if not isinstance(lines, list) or len(lines) != count or not all(isinstance(s, str) and s.strip() for s in lines):
            raise VerificationError(f"Réponse invalide pour {route}")
        print(route, round(response[2]), "ms", " | ".join(lines), flush=True)
        return lines, response[2]

    if variety:
        # Keep identical inputs across requests to catch prompts which dictate
        # one stock answer even when the generation seed changes.
        speaker["profile"]["prompts"][0] = "Ask me about"
        cards = [generate("speed-profile", {"speaker": speaker}, 3)[0] for _ in range(4)]
        speaker["profile"]["answers"] = cards[0]
        same = {"speaker": speaker, "partner": partner["profile"], "focus": 0, "memories": [],
                "history": [], "secondsLeft": 90}
        intros = [generate("speed-reply", same, 1)[0][0] for _ in range(4)]
        two = {**same, "bubbles": 2, "history": [{"senderIndex": 1, "text": "Tell me about your jazz story"}]}
        doubles = [generate("speed-reply", two, 2)[0] for _ in range(4)]
        dates = [{"a": 0, "b": 1, "aName": "Rae Watts", "bName": "Ari Blake",
                  "messages": [{"senderIndex": 0, "text": intros[0]},
                               {"senderIndex": 1, "text": "My cat is called Hazel. Do you have a pet?"},
                               {"senderIndex": 0, "text": "I only have a very sleepy terrier"},
                               {"senderIndex": 1, "text": "bye"}]}]
        returns = [generate("speed-reply", {**same, "memories": dates}, 1)[0][0] for _ in range(4)]
        leads = {re.sub(r"\W+", "", pair[0].casefold()) for pair in doubles}
        print("First part of doubles", len(leads), "/", len(doubles), "distinct")
        for label, rows in (("card", [line for c in cards for line in c]), ("hello", intros),
                            ("two", [" ".join(pair) for pair in doubles]), ("return", returns)):
            different = len({re.sub(r"\W+", "", t.casefold()) for t in rows})
            print(label, different, "/", len(rows), "distinct")
            if different < (len(rows) if label == "card" else 3):
                raise VerificationError(f"Pas assez de variation pour {label}")
        hits = sum(bool(re.search(r"\b(?:hazel|cat|kitten|kitty|feline)\b", s, re.I)) for s in returns)
        print("Shared detail", hits, "/", len(returns))
        if hits < 3 or any(s in intros for s in returns):
            raise VerificationError("Souvenir de la mauvaise personne ou présentation répétée.")
        asked = [{"senderIndex": 1, "text": "Do you remember me?"}]
        for _ in range(4):
            opening, _ = generate("speed-reply", {**same, "memories": dates, "history": asked}, 1)
            if "?" in opening[0] or not re.search(r"\bhazel\b", opening[0], re.I):
                raise VerificationError("La demande de reconnaissance en début de rencontre est restée sans réponse.")
        print("Player-led reunions", 4, "/", 4)

        # Feed the actual generated replies back to the character. A secondary
        # texting habit should not become an automatic closing signature.
        with_tags = {**speaker, "secondary": "Adds hashtags to end messages"}
        history = []
        tags = 0
        for text, count in (("I play the cello on Thursday nights. What do you play?", 1),
                            ("What kind of music do you listen to?", 2), ("Do you like concerts?", 1)):
            history.append({"senderIndex": 1, "text": text})
            lines, _ = generate("speed-reply", {**same, "speaker": with_tags,
                                                "history": history, "bubbles": count}, count)
            tags += sum(bool(re.search(r"(?<!\S)#\w+[.!?,]*$", s)) for s in lines)
            history.extend({"senderIndex": 0, "text": line} for line in lines)
        print("Closing hashtags", tags, "/", 4)
        if tags > 1:
            raise VerificationError("L’habitude d’écriture devient une signature systématique.")

        # If the character already opened on the shared detail, the next
        # request for recognition should get an answer, not the same question.
        dates[0]["messages"].extend([
            {"senderIndex": 1, "text": "Any music you'd recommend?"},
            {"senderIndex": 0, "text": "Janelle Monáe makes the whole day better."},
        ])
        for i, intro in enumerate(returns):
            history = [{"senderIndex": 0, "text": intro}, {"senderIndex": 1, "text": "Do you remember me?"}]
            count = i % 2 + 1
            follow, _ = generate("speed-reply", {**same, "memories": dates, "history": history,
                                                  "bubbles": count}, count)
            if any("?" in s or s.casefold() == intro.casefold() for s in follow):
                raise VerificationError("La demande de souvenir a répété l’ouverture.")
        print("Reunion follow-ups", len(returns), "/", len(returns))
        # A previous encounter included a self-contradictory follow-up.
        # The model should answer the invitation anew without copying it.
        invite = {"senderIndex": 1, "text": "Would you like to meet up for coffee tomorrow?"}
        dates[0]["messages"] = [
            {"senderIndex": 1, "text": "I lost a red notebook on the train."}, invite,
            {"senderIndex": 0, "text": "Yes, obviously."},
            {"senderIndex": 0, "text": "Bring that red notebook."}]
        history = [{"senderIndex": 0, "text": "Did that red notebook ever turn up?"}, invite]
        for count in (1, 2):
            follow, _ = generate("speed-reply", {**same, "memories": dates, "history": history,
                                                  "bubbles": count}, count)
            if re.search(r"\b(?:take|bring|pack|carry)\b.{0,30}\bnotebook\b", " ".join(follow), re.I):
                raise VerificationError("L’invitation suppose que le carnet perdu a été retrouvé.")
        print("Repeated invitations", 2, "/", 2)
        return

    speaker["profile"]["answers"], _ = generate("speed-profile", {"speaker": speaker}, 3)
    history, timings = [], []
    memory = {"a": 0, "b": 4, "aName": "Rae Watts", "bName": "Sam Fox",
              "messages": [{"senderIndex": 4, "text": "I left my blue scarf at the jazz club."}]}
    for i, question in enumerate(["", "What did you do after work?", "Any music you'd recommend?",
                                  "Which flower would you pick for me?", "What did Sam forget?", "Coffee tomorrow?"]):
        if question:
            print("Ari", question, flush=True)
            history.append({"senderIndex": 1, "text": question})
        result, ms = generate("speed-reply", {
            "speaker": speaker, "partner": partner["profile"], "history": history, "memories": [memory],
            "secondsLeft": 90 - 11 * i}, 1)
        history.append({"senderIndex": 0, "text": result[0]})
        timings.append(ms)
        if i == 4:
            answer = result[0].lower()
            if "scarf" not in answer or re.search(r"\b(?:you|yours?|my|mine|ours?)\b", answer):
                raise VerificationError("L'écharpe doit rester attribuée à Sam.")
    generate("speed-date", {"speaker": speaker, "partner": partner, "memories": []}, 4)
    print("SMS median", round(statistics.median(timings)), "ms, max", round(max(timings)), "ms")


async def staging(variety):
    from aiohttp.test_utils import TestServer
    from server import application
    async with TestServer(application(), host="127.0.0.1") as server:
        await asyncio.to_thread(check, str(server.make_url("/")), variety)


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    target = parser.add_mutually_exclusive_group()
    target.add_argument("--staging", action="store_true")
    target.add_argument("--base-url", default="http://127.0.0.1:17871")
    parser.add_argument("--variety", action="store_true")
    args = parser.parse_args()
    if args.staging:
        asyncio.run(staging(args.variety))
    else:
        check(args.base_url, args.variety)
