"""Fictional 60-second date against the deployed relay or a temporary loopback instance."""
import argparse
import asyncio
import re
import statistics

from verify import GameApi, VerificationError, success


def check(base):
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
        # Match the game's single retry for an invalid generated profile.
        if route == "speed-profile" and response[:2] == (502, {"error": "invalid_model_response"}):
            print("Profile rejected, requesting one replacement", flush=True)
            response = api.request("/v1/" + route, body, timeout=48)
        lines = success(response, route).get("lines")
        if not isinstance(lines, list) or len(lines) != count or not all(isinstance(s, str) and s.strip() for s in lines):
            raise VerificationError(f"Réponse invalide pour {route}")
        print(route, round(response[2]), "ms", " | ".join(lines), flush=True)
        return lines, response[2]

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
            "secondsLeft": 60 - 11 * i}, 1)
        history.append({"senderIndex": 0, "text": result[0]})
        timings.append(ms)
        if i == 4:
            answer = result[0].lower()
            quoted = "sam said “i left my blue scarf at the jazz club.”" in answer
            if "scarf" not in answer or (not quoted and re.search(r"\b(?:you|yours?|my|mine|ours?)\b", answer)):
                raise VerificationError("L'écharpe doit rester attribuée à Sam.")
    generate("speed-date", {"speaker": speaker, "partner": partner, "memories": []}, 4)
    print("SMS median", round(statistics.median(timings)), "ms, max", round(max(timings)), "ms")


async def staging():
    from aiohttp.test_utils import TestServer
    from server import application
    async with TestServer(application(), host="127.0.0.1") as server:
        await asyncio.to_thread(check, str(server.make_url("/")))


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    target = parser.add_mutually_exclusive_group()
    target.add_argument("--staging", action="store_true")
    target.add_argument("--base-url", default="http://127.0.0.1:17871")
    args = parser.parse_args()
    if args.staging:
        asyncio.run(staging())
    else:
        check(args.base_url)
