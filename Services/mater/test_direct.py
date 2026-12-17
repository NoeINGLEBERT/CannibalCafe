import asyncio
import gzip
import json
import sqlite3
import tempfile
import unittest
from contextlib import asynccontextmanager, closing
from pathlib import Path
from unittest.mock import AsyncMock, patch

import aiohttp
from aiohttp import web
from aiohttp.test_utils import TestServer

import direct
from server import GameServer
from test_speed import participant
from verify import reply_payload, village


class LocalModel:
    status = 200

    def __init__(self):
        self.payload = None
        self.calls = 0
        self.started = asyncio.Queue()
        self.release = None

    @asynccontextmanager
    async def post(self, url, *, json, timeout):
        self.payload = json
        self.calls += 1
        if self.release is not None:
            self.started.put_nowait(self.calls)
            await self.release.wait()
        yield self

    async def json(self):
        data = json.loads(self.payload["messages"][1]["content"])
        generated = "Un café de test."
        if "preference" in data:
            generated = json.dumps({self.payload["format"]["required"][0]: "a long picnic"})
        elif "answer_order" in data:
            generated = json.dumps(dict(zip(self.payload["format"]["required"],
                                             ["my sourdough baking disaster", "midnight jazz"])))
        elif "speaker" in data:
            count = self.payload["format"]["properties"]["lines"]["minItems"]
            answers = ["how about coffee?", "sure", "black?", "yes please"]
            generated = json.dumps({"lines": answers[:count]})
        if "pairs" in data:
            conversations = []
            for pair in data["pairs"]:
                messages = [{"senderIndex": pair[actor], "text": generated} for actor in ("a", "b", "a", "b")]
                conversations.append({**pair, "messages": messages})
            generated = json.dumps({"conversations": conversations})
        return {"done": True, "done_reason": "stop", "message": {"content": generated}}


class DirectTests(unittest.IsolatedAsyncioTestCase):
    async def asyncSetUp(self):
        self.folder = tempfile.TemporaryDirectory()
        self.addCleanup(self.folder.cleanup)
        self.database = Path(self.folder.name) / "limits.db"
        self.socket = Path(self.folder.name) / "http.sock"
        self.people = village()
        self.model = LocalModel()
        self.game = GameServer()
        self.game.http = self.model

        private_api = web.Application()
        private_api.router.add_post("/v1/session", self.game.session)
        for operation in direct.OPERATIONS:
            private_api.router.add_post(f"/v1/{operation}", self.game.generate)
        self.backend = TestServer(private_api)
        await self.backend.start_server()
        self.addAsyncCleanup(self.backend.close)

        self.client = aiohttp.ClientSession(connector=aiohttp.UnixConnector(path=str(self.socket)))
        self.addAsyncCleanup(self.client.close)
        self.runner = None
        self.addAsyncCleanup(self.stop_gateway)
        await self.start_gateway()

    async def start_gateway(self):
        address = str(self.backend.make_url("/")).rstrip("/")
        app = direct.application(self.database, b"j" * 32, backend_url=address)
        self.runner = web.AppRunner(app, access_log=None, shutdown_timeout=0.1)
        await self.runner.setup()
        await web.UnixSite(self.runner, str(self.socket)).start()

    async def stop_gateway(self):
        if self.runner is not None:
            await self.runner.cleanup()
            self.runner = None
            self.socket.unlink(missing_ok=True)

    async def request(self, route, method="POST", token=None, ip="198.51.100.7", **kwargs):
        headers = kwargs.pop("headers", {})
        if ip is not None:
            headers[direct.CLIENT_IP_HEADER] = ip
        if token:
            headers["Authorization"] = f"Bearer {token}"
        async with self.client.request(method, f"http://local{route}", headers=headers, **kwargs) as result:
            return result.status, await result.json(), result.headers

    async def session(self, ip="198.51.100.7"):
        status, data, headers = await self.request("/v1/session", ip=ip)
        self.assertEqual(status, 200)
        self.assertEqual(set(data), {"token", "expiresIn"})
        self.assertRegex(data["token"], r"^[a-f0-9]{64}$")
        self.assertEqual(data["expiresIn"], 3600)
        self.assertEqual(headers["Cache-Control"], "no-store")
        self.assertEqual(headers["X-Content-Type-Options"], "nosniff")
        self.assertNotIn(data["token"], self.game.tokens)
        return data["token"]

    async def assert_error(self, result, status, code):
        actual_status, data, headers = await result
        self.assertEqual((actual_status, data), (status, {"error": code}))
        self.assertEqual(headers["Cache-Control"], "no-store")

    async def test_unix_socket_routes_never_publish_the_backend(self):
        await self.assert_error(self.request("/api/tags"), 404, "not_found")
        await self.assert_error(self.request("/v1/models"), 404, "not_found")
        await self.assert_error(self.request("/v1/session?foo=bar"), 400, "unexpected_query")
        await self.assert_error(self.request("/v1/session", method="GET"), 405, "method_not_allowed")
        await self.assert_error(self.request("/v1/session", ip=None, headers={"X-Forwarded-For": "198.51.100.7"}),
                                400, "invalid_client_address")
        await self.assert_error(self.request("/v1/session", ip="not-an-address"), 400, "invalid_client_address")
        await self.assert_error(self.request("/v1/session", json={}), 400, "unexpected_body")
        await self.assert_error(self.request("/v1/bio", json={"character": self.people[0]}), 401, "invalid_session")

        token = await self.session()
        bio = await self.request("/v1/bio", token=token, json={"character": self.people[0]})
        self.assertEqual(bio[:2], (200, {"text": "Un café de test."}))
        reply = await self.request("/v1/reply", token=token, json=reply_payload(self.people[0], self.people[3], "Un café ?"))
        self.assertEqual(reply[:2], (200, {"text": "Un café de test."}))
        batch = await self.request("/v1/conversations", token=token, json={"characters": self.people[:2], "pairs": [{"a": 0, "b": 1}]})
        self.assertEqual(batch[0], 200)
        self.assertEqual([m["senderIndex"] for m in batch[1]["conversations"][0]["messages"]], [0, 1, 0, 1])
        self.assertEqual(self.model.calls, 3)

    async def test_speed_eating_routes(self):
        token = await self.session()
        speaker, partner = participant(2), participant(4)
        draft = participant(2)
        draft["profile"]["answers"] = [None] * 3
        reply = {"speaker": speaker, "partner": partner["profile"], "memories": [], "history": [], "secondsLeft": 120}
        date = {"speaker": speaker, "partner": partner, "memories": []}
        two = {**reply, "history": [{"senderIndex": 4, "text": "anything to drink?"}], "bubbles": 2, "focus": 3}
        for path, data, count in (("speed-profile", {"speaker": draft}, 3), ("speed-reply", reply, 1),
                                  ("speed-reply", two, 2),
                                  ("speed-date", date, 4)):
            status, body, _ = await self.request("/v1/" + path, token=token, json=data)
            self.assertEqual(status, 200)
            self.assertEqual(len(body["lines"]), count)
        await self.assert_error(self.request("/v1/speed-reply", token=token, json={**reply, "partner": partner}),
                                400, "invalid_payload")
        self.assertEqual(self.model.calls, 5)

    async def test_every_answer_is_unique_even_with_different_case_or_punctuation(self):
        token = await self.session()
        speaker = participant(2)
        speaker["profile"]["answers"] = [None] * 3
        data = {"speaker": speaker}

        def card(*lines):
            headings = speaker["profile"]["prompts"]
            answers = dict(zip(headings[2:] if len(lines) == 1 else headings[:2], lines))
            return {"done": True, "message": {"content": json.dumps(answers)}}

        samples = [card("my baking competition", "a jazz concert"), card("a spring picnic"),
                   card("baking with my brother", "A jazz concert!"), card("baking cherry pies", "free concerts"),
                   card("A SPRING PICNIC."), card("an evening in a tent")]
        with patch.object(self.model, "json", AsyncMock(side_effect=samples)):
            a, b = [await self.request("/v1/speed-profile", token=token, json=data) for _ in range(2)]
        self.assertEqual((a[0], b[0]), (200, 200))
        self.assertEqual(len(set(a[1]["lines"] + b[1]["lines"])), 6)
        self.assertEqual(b[1]["lines"][0], "baking cherry pies")
        self.assertEqual(self.model.calls, 6)

    async def test_opening_repetition_resamples_even_with_new_punctuation(self):
        token = await self.session()
        data = {"speaker": participant(2), "partner": participant(4)["profile"], "memories": [],
                "history": [], "secondsLeft": 60}

        def generated(line):
            return {"done": True, "message": {"content": json.dumps({"lines": [line]})}}

        answers = [generated("How long have you played?"), generated("how LONG have you played!!"),
                   generated("Can you teach me some jazz?")]
        with patch.object(self.model, "json", AsyncMock(side_effect=answers)):
            first = await self.request("/v1/speed-reply", token=token, json=data)
            again = await self.request("/v1/speed-reply", token=token, json=data)
        self.assertEqual(first[1]["lines"], ["how long have you played?"])
        self.assertEqual(again[1]["lines"], ["can you teach me some jazz?"])
        self.assertEqual(self.model.calls, 3)

    async def test_model_errors_resample_or_fail_without_local_dialogue(self):
        token = await self.session()
        data = {"speaker": participant(2), "partner": participant(4)["profile"], "memories": [],
                "history": [], "secondsLeft": 60}
        bad = {"done": True, "message": {"content": json.dumps({"lines": ["I'm a bot"]})}}
        fresh = {"done": True, "message": {"content": json.dumps({"lines": ["Do you bake at midnight?"]})}}
        with patch.object(self.model, "json", AsyncMock(side_effect=[bad, fresh, bad, bad])):
            status, body, _ = await self.request("/v1/speed-reply", token=token, json=data)
            self.assertEqual((status, body), (200, {"lines": ["do you bake at midnight?"]}))
            await self.assert_error(self.request("/v1/speed-reply", token=token, json=data),
                                    502, "invalid_model_response")
        self.assertEqual(self.model.calls, 4)

    async def test_bounded_bodies_and_deep_validation(self):
        token = await self.session()
        headers = {"Content-Type": "application/json"}
        await self.assert_error(self.request("/v1/bio", token=token, headers=headers,
                                             data=b"x" * (direct.MAX_BODY + 1)), 413, "body_too_large")

        async def chunks():
            for _ in range(9):
                yield b"x" * 8192

        await self.assert_error(self.request("/v1/bio", token=token, headers=headers, data=chunks()), 413, "body_too_large")
        await self.assert_error(self.request("/v1/session", headers=headers, data=chunks()), 413, "body_too_large")
        for payload in (gzip.compress(b"x" * (4 * direct.MAX_BODY)), b"not a gzip stream"):
            compressed = {**headers, "Content-Encoding": "gzip"}
            await self.assert_error(self.request("/v1/bio", token=token, headers=compressed, data=payload),
                                    415, "content_encoding_not_supported")
        await self.assert_error(self.request("/v1/bio", token=token, headers=headers, data=b"{malformed"),
                                400, "invalid_json")
        invalid = {"character": {**self.people[0], "model": "outside-the-contract"}}
        await self.assert_error(self.request("/v1/bio", token=token, json=invalid), 400, "invalid_payload")
        self.assertEqual(self.model.calls, 0)

    async def test_session_and_ip_quota_persist_across_restart(self):
        with patch.object(direct, "MAX_SESSIONS_PER_IP", 1), patch.object(direct, "MAX_CALLS_PER_SESSION", 1):
            token = await self.session()
            bio = {"character": self.people[0]}
            self.assertEqual((await self.request("/v1/bio", token=token, json=bio))[0], 200)
            await self.stop_gateway()
            await self.start_gateway()
            await self.assert_error(self.request("/v1/session", ip="::ffff:198.51.100.7"), 429, "session_rate_limit")
            await self.assert_error(self.request("/v1/bio", token=token, json=bio), 429, "session_quota")
            self.assertNotEqual(await self.session("198.51.100.8"), token)

        with closing(sqlite3.connect(self.database)) as db:
            self.assertIn((direct.token_digest(token),), db.execute("SELECT digest FROM sessions").fetchall())
            for scope, in db.execute("SELECT scope FROM counters"):
                self.assertNotIn("198.51.100.", scope)
                self.assertNotIn(token, scope)

    async def test_backend_check_and_single_retry_of_a_rejected_backend_session(self):
        token = await self.session()
        self.game.tokens.clear()
        result = await self.request("/v1/bio", token=token, json={"character": self.people[0]})
        self.assertEqual(result[:2], (200, {"text": "Un café de test."}))
        self.assertEqual(self.model.calls, 1)
        with closing(sqlite3.connect(self.database)) as db:
            self.assertEqual(db.execute("SELECT used FROM sessions").fetchone(), (1,))

        await self.backend.close()
        await self.assert_error(self.request("/v1/session"), 503, "backend_unavailable")
        await self.assert_error(self.request("/v1/bio", token=token, json={"character": self.people[0]}),
                                503, "backend_unavailable")
        # A transport error is not proof that the model did not start.
        with closing(sqlite3.connect(self.database)) as db:
            self.assertEqual(db.execute("SELECT used FROM sessions").fetchone(), (2,))

    async def test_daily_ip_quota_uses_the_ip_on_each_request(self):
        with patch.object(direct, "MAX_CALLS_PER_IP_PER_DAY", 2):
            first = await self.session()
            second = await self.session()
            bio = {"character": self.people[0]}
            self.assertEqual((await self.request("/v1/bio", token=first, json=bio))[0], 200)
            self.assertEqual((await self.request("/v1/bio", token=second, json=bio))[0], 200)
            await self.assert_error(self.request("/v1/bio", token=first, ip="::ffff:198.51.100.7", json=bio),
                                    429, "ip_daily_quota")
            self.assertEqual((await self.request("/v1/bio", token=first, ip="198.51.100.8", json=bio))[0], 200)
        self.assertEqual(self.model.calls, 3)

    async def test_unrecognized_backend_401_is_not_replayed_or_refunded(self):
        token = await self.session()
        backend = AsyncMock(return_value=(401, {"error": "unexpected"}))
        with patch.object(direct.JuryGateway, "backend_request", backend):
            await self.assert_error(self.request("/v1/bio", token=token, json={"character": self.people[0]}),
                                    502, "invalid_backend_response")
        backend.assert_awaited_once()
        with closing(sqlite3.connect(self.database)) as db:
            self.assertEqual(db.execute("SELECT used FROM sessions").fetchone(), (1,))

    async def test_backend_busy_refunds_session_ip_and_global_quota(self):
        token = await self.session()
        bio = {"character": self.people[0]}
        with patch.multiple(direct, MAX_CALLS_PER_SESSION=1, MAX_CALLS_PER_IP_PER_DAY=1, MAX_CALLS_PER_DAY=1):
            async with self.game.capacity("bio"):
                await self.assert_error(self.request("/v1/bio", token=token, json=bio), 429, "busy")
            self.assertEqual(self.model.calls, 0)
            self.assertEqual((await self.request("/v1/bio", token=token, json=bio))[0], 200)
        self.assertEqual(self.model.calls, 1)

    async def test_concurrency_is_shared_with_development(self):
        public = await self.session()
        self.model.release = asyncio.Event()
        bio = {"character": self.people[0]}
        reply = reply_payload(self.people[1], self.people[3], "Un café ?")
        async with aiohttp.ClientSession() as dev:
            async with dev.post(self.backend.make_url("/v1/session")) as response:
                private = (await response.json())["token"]

            async def dev_reply():
                async with dev.post(self.backend.make_url("/v1/reply"), json=reply,
                                    headers={"Authorization": f"Bearer {private}"}) as response:
                    return response.status

            tasks = [asyncio.create_task(dev_reply()),
                     asyncio.create_task(self.request("/v1/bio", token=public, json=bio))]
            try:
                await asyncio.wait_for(self.model.started.get(), timeout=2)
                await asyncio.wait_for(self.model.started.get(), timeout=2)
                await self.assert_error(self.request("/v1/reply", token=public, json=reply), 429, "busy")
            finally:
                self.model.release.set()
                status, result = await asyncio.gather(*tasks)
            self.assertEqual((status, result[0], self.model.calls), (200, 200, 2))


class QuotaTests(unittest.TestCase):
    def test_rehearsals_do_not_exhaust_the_public_budget(self):
        self.assertGreaterEqual(direct.MAX_SESSIONS_PER_IP, 100)
        self.assertGreaterEqual(direct.MAX_SESSIONS_PER_DAY, direct.MAX_SESSIONS_PER_IP * 24)
        self.assertGreaterEqual(direct.MAX_CALLS_PER_SESSION, 3000)
        self.assertGreaterEqual(direct.MAX_CALLS_PER_IP_PER_DAY, 25000)
        self.assertGreaterEqual(direct.MAX_CALLS_PER_DAY, 2 * direct.MAX_CALLS_PER_IP_PER_DAY)

    @patch.multiple(direct, MAX_SESSIONS_PER_DAY=500, MAX_CALLS_PER_SESSION=100, MAX_CALLS_PER_DAY=500)
    def test_exact_daily_limits_and_rollover(self):
        day = 37 * direct.DAY_SECONDS
        with tempfile.TemporaryDirectory() as folder, closing(direct.Quotas(Path(folder) / "limits.db")) as quotas:
            for i in range(500):
                quotas.issue(f"ip-{i}", direct.token_digest(f"token-{i}"), day)
            with self.assertRaises(direct.Rejected) as rejected:
                quotas.issue("different-ip", direct.token_digest("overflow"), day)
            self.assertEqual(rejected.exception.code, "session_rate_limit")

            for i in range(5):
                token = direct.token_digest(f"token-{i}")
                for _ in range(100):
                    quotas.reserve_call(token, f"ip-{i}", day)
                with self.assertRaises(direct.Rejected) as rejected:
                    quotas.reserve_call(token, f"ip-{i}", day)
                self.assertEqual(rejected.exception.code, "session_quota")
            with self.assertRaises(direct.Rejected) as rejected:
                quotas.reserve_call(direct.token_digest("token-5"), "ip-5", day)
            self.assertEqual(rejected.exception.code, "daily_quota")

            tomorrow = day + direct.DAY_SECONDS
            with self.assertRaises(direct.Rejected) as rejected:
                quotas.session_used(direct.token_digest("token-5"), tomorrow)
            self.assertEqual(rejected.exception.code, "invalid_session")
            new_token = direct.token_digest("next-day")
            quotas.issue("ip-1", new_token, tomorrow)
            quotas.reserve_call(new_token, "ip-1", tomorrow)

    @patch.multiple(direct, MAX_CALLS_PER_SESSION=100, MAX_CALLS_PER_IP_PER_DAY=250, MAX_CALLS_PER_DAY=500)
    def test_exact_ip_limit_across_multiple_sessions(self):
        day = 37 * direct.DAY_SECONDS
        with tempfile.TemporaryDirectory() as folder, closing(direct.Quotas(Path(folder) / "limits.db")) as quotas:
            for ip in ("first-ip", "second-ip"):
                for n, calls in enumerate((100, 100, 50)):
                    token = direct.token_digest(f"{ip}-token-{n}")
                    quotas.issue(ip, token, day)
                    for _ in range(calls):
                        quotas.reserve_call(token, ip, day)
                with self.assertRaises(direct.Rejected) as rejected:
                    quotas.reserve_call(token, ip, day)
                self.assertEqual(rejected.exception.code, "ip_daily_quota")

            token = direct.token_digest("other-ip-token")
            quotas.issue("other-ip", token, day)
            with self.assertRaises(direct.Rejected) as rejected:
                quotas.reserve_call(token, "other-ip", day)
            self.assertEqual(rejected.exception.code, "daily_quota")

    def test_refund_uses_original_utc_day_after_rollover(self):
        midnight = 37 * direct.DAY_SECONDS
        for cleanup in (False, True):
            with self.subTest(cleanup=cleanup), tempfile.TemporaryDirectory() as folder, \
                    closing(direct.Quotas(Path(folder) / "limits.db")) as quotas:
                token = direct.token_digest("in-flight")
                ip = "same-ip"
                quotas.issue(ip, token, midnight - 1)
                original_scopes = quotas.reserve_call(token, ip, midnight - 1)
                if cleanup:
                    quotas.issue(ip, direct.token_digest("after-midnight"), midnight)
                next_scopes = quotas.reserve_call(token, ip, midnight)
                quotas.refund_call(token, original_scopes)

                self.assertEqual(quotas.session_used(token, midnight), 1)
                self.assertEqual([quotas.count(scope) for scope in original_scopes], [0, 0])
                self.assertEqual([quotas.count(scope) for scope in next_scopes], [1, 1])


if __name__ == "__main__":
    unittest.main()
