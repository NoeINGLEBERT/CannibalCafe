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

from game import HOOKS, Invalid, OPERATIONS, is_greeting, read_output, request_for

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

    def check_variety(self, operation, payload, output):
        # Catch repeated profile hooks and identical introductions even in
        # independent games. Never cache a player's text or a generated line.
        if operation == "speed-profile":
            lines = [text for prompt, text in zip(payload["speaker"]["profile"]["prompts"], output["lines"])
                     if prompt in HOOKS]
        elif operation == "speed-reply" and is_greeting(payload):
            lines = output["lines"]
        else:
            return
        keys = []
        now = time.monotonic()
        for line in lines:
            words = re.sub(r"[^\w]+", "", line.casefold())
            if len(words) < 14:
                continue
            key = hashlib.blake2b(words.encode(), key=self.salt, digest_size=16).digest()
            if now - self.recent.get(key, -3601) < 3600:
                raise Invalid("repeated opening")
            keys.append(key)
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
                # A bad completion gets one independent sample under the same
                # deadline and slot. The relay never writes dialogue itself.
                for attempt in range(2):
                    async with self.http.post("http://127.0.0.1:11434/api/chat", json=ollama_request,
                                              timeout=aiohttp.ClientTimeout(total=DEADLINES[operation])) as resp:
                        if resp.status != 200:
                            return error("model_unavailable", 503)
                        try:
                            result = read_output(operation, payload, await resp.json())
                            self.check_variety(operation, payload, result)
                            break
                        except (Invalid, ValueError, KeyError, TypeError, AttributeError):
                            if attempt or not operation.startswith("speed-"):
                                raise
                            ollama_request = request_for(operation, payload, model)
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
