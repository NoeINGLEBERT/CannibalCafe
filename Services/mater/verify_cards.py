"""Exercise the actual Speed Eating catalog on a private, temporary relay."""
import argparse
import asyncio
import csv
from pathlib import Path
import random
import re
import statistics

from verify import GameApi, VerificationError, success


def roles(folder, count, seed):
    def lines(name):
        return [s.strip() for s in (folder / (name + ".txt")).read_text(encoding="utf-8-sig").splitlines() if s.strip()]

    def rows(name):
        with (folder / (name + ".csv")).open(encoding="utf-8-sig") as file:
            return list(csv.reader(file))[1:]

    rng = random.Random(seed)
    jobs = [job.strip() for job, lo, hi in rows("occupations") if int(lo) <= 34 <= int(hi)]
    traits = [s.strip() for row in rows("traits") for s in row[1:] if s.strip()]
    interests, tastes = lines("passions"), lines("lookingfors")
    wishes, hooks = lines("lookingfor_prompts"), lines("passion_prompts")
    debates, opinions, jokers = lines("opinion_prompts"), lines("opinions"), lines("joker_prompts")
    primary, secondary = lines("primary_constraints"), lines("secondary_constraints")
    for i in range(count):
        lead = hooks[i % len(hooks)]
        hobby = rng.choice([s for s in interests if "playlist" not in lead or s.endswith(" Music")])
        j = i // 2
        question, theme = (rng.choice([s for s in debates if s not in hooks]), rng.choice(opinions)) if i % 2 else (
            jokers[j % len(jokers)], "")
        if question == "Two truths and a lie":
            theme = str(1 + j % 3)
        headings, topics = [lead, question], [hobby, theme]
        if j % 2:
            headings.reverse()
            topics.reverse()
        headings.append(wishes[(i * 5 + seed) % len(wishes)])
        topics.append(tastes[i % len(tastes)])
        yield {"profile": {"index": i % 6, "name": "Alex Ellis", "age": 34, "pronoun": "They",
                           "trait": rng.choice(traits), "occupation": rng.choice(jobs),
                           "prompts": headings, "answers": [None] * 3},
               "primary": primary[(i + seed) % len(primary)], "secondary": rng.choice(secondary), "subjects": topics}


def check(base, catalog, count, seed):
    api = GameApi(base)
    api.session()
    seen, timings = set(), []
    for i, speaker in enumerate(roles(catalog, count, seed)):
        profile = speaker["profile"]
        print(i + 1, profile["occupation"], profile["trait"], speaker["primary"])
        print("   ", *speaker["subjects"], sep=" | ")
        response = api.request("/v1/speed-profile", {"speaker": speaker}, timeout=48)
        if response[:2] == (502, {"error": "invalid_model_response"}):
            print("  retry")
            response = api.request("/v1/speed-profile", {"speaker": speaker}, timeout=48)
        answers = success(response, "speed-profile").get("lines")
        if not answers or len(answers) != 3:
            raise VerificationError("Incomplete card")
        timings.append(response[2])
        for heading, answer in zip(profile["prompts"], answers):
            print("  ", heading, answer)
            key = re.sub(r"[\W_]", "", answer.casefold())
            if not key or key in seen:
                raise VerificationError("Repeated answer")
            seen.add(key)
    print(len(seen), "different answers,", round(statistics.median(timings)), "ms median per card,",
          round(max(timings)), "ms max")


async def staging(catalog, count, seed):
    from aiohttp.test_utils import TestServer
    from server import application
    async with TestServer(application(), host="127.0.0.1") as server:
        await asyncio.to_thread(check, str(server.make_url("/")), catalog, count, seed)


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--catalog", type=Path, default=Path(__file__).resolve().parent / "../../Assets/Databases")
    parser.add_argument("--count", type=int, default=24)
    parser.add_argument("--seed", type=int, default=13)
    args = parser.parse_args()
    asyncio.run(staging(args.catalog, args.count, args.seed))
