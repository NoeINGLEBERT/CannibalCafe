"""Private loopback HTTP service used by the SSH tunnel and the jury connector."""
import asyncio
import hashlib
import os
import re
from collections import OrderedDict
import secrets
import time
from contextlib import asynccontextmanager

import aiohttp
from aiohttp import web

from game import Invalid, OPERATIONS, card_quality, is_greeting, read_output, request_for

PORT = 17871
DEADLINES = {"bio": 40, "reply": 9, "conversations": 65,
             "speed-profile": 40, "speed-reply": 9, "speed-date": 32}


def error(code, status):
    return web.json_response({"error": code}, status=status)


class GameServer:
    def __init__(self):
        self.tokens = {}
        self.slots = asyncio.Semaphore(2)
        self.batch = asyncio.Semaphore(1)
        self.recent = OrderedDict()
        self.salt = secrets.token_bytes(16)
        self.model = os.environ.get("CANNIBALCAFE_MODEL", "qwen3.8:27b")
        self.speed_model = os.environ.get("CANNIBALCAFE_SPEED_MODEL") or self.model

    def check_variety(self, operation, payload, output, remember=True):
        # Catch repeated profile answers and identical introductions even in
        # independent games. Never cache a player's text or a generated line.
        if operation == "speed-profile" or (operation == "speed-reply" and is_greeting(payload)):
            lines = output["lines"]
        else:
            return
        keys = []
        now = time.monotonic()
        for line in lines:
            words = re.sub(r"[^\w]+", "", line.casefold())
            if operation != "speed-profile" and len(words) < 14:
                continue
            key = hashlib.blake2b(words.encode(), key=self.salt, digest_size=16).digest()
            if key in keys or now - self.recent.get(key, -3601) < 3600:
                raise Invalid("repeated generation")
            keys.append(key)
        if not remember:
            return
        for key in keys:
            self.recent[key] = now
            self.recent.move_to_end(key)
        while len(self.recent) > 2048:
            self.recent.popitem(last=False)

    async def connections(self, app):
        async with aiohttp.ClientSession() as self.http:
            yield

    async def session(self, request):
        now = time.monotonic()
        self.tokens = {key: expiry for key, expiry in self.tokens.items() if expiry > now}
        if len(self.tokens) >= 1024:
            return error("busy", 429)
        token = secrets.token_urlsafe(32)
        self.tokens[token] = now + 3600
        return web.json_response({"token": token, "expiresIn": 3600})

    @asynccontextmanager
    async def capacity(self, operation):
        interactive = operation in ("reply", "speed-reply")
        if self.slots.locked() or (not interactive and self.batch.locked()):
            raise web.HTTPTooManyRequests()
        async with self.slots:
            if interactive:
                yield
            else:
                async with self.batch:
                    yield

    async def sample(self, operation, payload, model, query, part=None, earlier=None):
        """One component at a time, under the parent request's slot and deadline."""
        best, best_score = None, -1
        attempts = 3 if part else 2 if operation.startswith("speed-") else 1
        for attempt in range(attempts):
            if attempt:
                query = request_for(operation, payload, model, wish=part == "wish")
            async with self.http.post("http://127.0.0.1:11434/api/chat", json=query,
                                      timeout=aiohttp.ClientTimeout(total=DEADLINES[operation])) as resp:
                if resp.status != 200:
                    raise aiohttp.ClientConnectionError("model unavailable")
                try:
                    result = read_output(operation, payload, await resp.json(), profile_part=part)
                    if earlier:
                        result = {"lines": earlier["lines"] + result["lines"]}
                    self.check_variety(operation, payload, result, remember=False)
                except (Invalid, ValueError, KeyError, TypeError, AttributeError):
                    if attempt + 1 == attempts and best is None:
                        raise
                    continue
                if part != "role":
                    return result
                # One more sample when the activity or writing style is hard to spot.
                # Only valid, distinct completions enter the comparison.
                score, target = card_quality(payload["speaker"], result["lines"])
                if score > best_score:
                    best, best_score = result, score
                if score == target or attempt >= 1:
                    break
        return best

    async def generate(self, request):
        auth = request.headers.get("Authorization", "")
        if not auth.startswith("Bearer ") or self.tokens.get(auth[7:], 0) <= time.monotonic():
            return error("unauthorized", 401)
        if request.content_type != "application/json":
            return error("invalid_payload", 400)
        operation = request.path.rsplit("/", 1)[-1]
        try:
            payload = await request.json()
            model = self.speed_model if operation.startswith("speed-") else self.model
            ollama_request = request_for(operation, payload, model)
        except (ValueError, KeyError, TypeError, RecursionError):
            return error("invalid_payload", 400)
        try:
            async with self.capacity(operation), asyncio.timeout(DEADLINES[operation]):
                if operation == "speed-profile":
                    pair = await self.sample(operation, payload, model, ollama_request, "role")
                    wish = request_for(operation, payload, model, wish=True)
                    result = await self.sample(operation, payload, model, wish, "wish", pair)
                else:
                    result = await self.sample(operation, payload, model, ollama_request)
                self.check_variety(operation, payload, result)
        except web.HTTPTooManyRequests:
            return error("busy", 429)
        except asyncio.TimeoutError:
            return error("timeout", 504)
        except (aiohttp.ClientConnectionError, OSError):
            return error("model_unavailable", 503)
        except (Invalid, ValueError, KeyError, TypeError, AttributeError, aiohttp.ContentTypeError):
            return error("invalid_model_response", 502)
        return web.json_response(result)


def application():
    service = GameServer()
    app = web.Application(client_max_size=64 * 1024)
    app.cleanup_ctx.append(service.connections)
    app.router.add_post("/v1/session", service.session)
    for operation in OPERATIONS:
        app.router.add_post("/v1/" + operation, service.generate)
    return app


if __name__ == "__main__":
    web.run_app(application(), host="127.0.0.1", port=PORT, access_log=None, print=None)
