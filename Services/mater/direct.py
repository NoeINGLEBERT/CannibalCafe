"""Public jury API behind Caddy, with inference delegated to the private game service."""

import asyncio
import hashlib
import hmac
import ipaddress
import json
import logging
import os
import re
import secrets
import sqlite3
import time
from contextlib import closing, contextmanager
from pathlib import Path

import aiohttp
from aiohttp import web
from aiohttp.web_protocol import RequestPayloadError

from game import OPERATIONS, validate
from server import DEADLINES, PORT


SOCKET_PATH = "/run/cannibalcafe-jury/http.sock"
BACKEND_URL = f"http://127.0.0.1:{PORT}"
CLIENT_IP_HEADER = "X-CannibalCafe-Client-IP"
MAX_BODY = 64 * 1024
SESSION_SECONDS = 3600
DAY_SECONDS = 24 * SESSION_SECONDS
# Each table uses a single host connection for all six people. Keep capacity
# protection in GameServer even when testing many tables behind the same NAT.
MAX_SESSIONS_PER_IP = 120
MAX_SESSIONS_PER_DAY = 5000
MAX_CALLS_PER_SESSION = 3600
MAX_CALLS_PER_IP_PER_DAY = 25_000
MAX_CALLS_PER_DAY = 50_000
TOKEN_PATTERN = re.compile(r"[a-f0-9]{64}")
OPERATIONS_BY_PATH = {f"/v1/{operation}": operation for operation in OPERATIONS}
SESSION_PATH = "/v1/session"


class Rejected(Exception):
    def __init__(self, status, code, close=False):
        super().__init__(code)
        self.status = status
        self.code = code
        self.close = close


class BodyTooLarge(ValueError):
    pass


def json_response(data, status=200):
    headers = {"Cache-Control": "no-store", "X-Content-Type-Options": "nosniff"}
    if status == 405:
        headers["Allow"] = "POST"
    return web.json_response(data, status=status, headers=headers)


def token_digest(token):
    return hashlib.sha256(token.encode("ascii")).digest()


def client_address(request):
    values = request.headers.getall(CLIENT_IP_HEADER, [])
    if len(values) != 1 or "%" in values[0]:
        raise Rejected(400, "invalid_client_address")
    try:
        address = ipaddress.ip_address(values[0])
    except ValueError:
        raise Rejected(400, "invalid_client_address") from None
    if isinstance(address, ipaddress.IPv6Address) and address.ipv4_mapped is not None:
        return address.ipv4_mapped
    return address


async def read_limited(stream, limit):
    body = bytearray()
    async for chunk in stream.iter_chunked(8192):
        if len(body) + len(chunk) > limit:
            raise BodyTooLarge
        body.extend(chunk)
    return body


async def request_body(request):
    encodings = request.headers.getall("Content-Encoding", [])
    if encodings and (len(encodings) != 1 or encodings[0].strip().lower() != "identity"):
        raise Rejected(415, "content_encoding_not_supported", close=True)
    if request.content_length is not None and request.content_length > MAX_BODY:
        raise Rejected(413, "body_too_large", close=True)
    try:
        async with asyncio.timeout(5):
            return await read_limited(request.content, MAX_BODY)
    except BodyTooLarge:
        raise Rejected(413, "body_too_large", close=True) from None
    except TimeoutError:
        raise Rejected(408, "body_timeout", close=True) from None
    except (aiohttp.ClientError, OSError, RequestPayloadError):
        raise Rejected(400, "invalid_body", close=True) from None


class Quotas:
    def __init__(self, path):
        fd = os.open(path, os.O_CREAT | os.O_WRONLY, 0o600)
        os.close(fd)
        self.db = sqlite3.connect(path, isolation_level=None, timeout=1)
        try:
            self.db.executescript("""
                PRAGMA journal_mode = WAL;
                CREATE TABLE IF NOT EXISTS sessions (
                    digest BLOB PRIMARY KEY, expires INTEGER NOT NULL, used INTEGER NOT NULL DEFAULT 0
                );
                CREATE INDEX IF NOT EXISTS sessions_expiry ON sessions(expires);
                CREATE TABLE IF NOT EXISTS counters (
                    scope TEXT PRIMARY KEY, expires INTEGER NOT NULL, used INTEGER NOT NULL
                );
                CREATE INDEX IF NOT EXISTS counters_expiry ON counters(expires);
            """)
        except sqlite3.Error:
            self.db.close()
            raise

    def close(self):
        self.db.close()

    @contextmanager
    def transaction(self):
        self.db.execute("BEGIN IMMEDIATE")
        try:
            yield
        except BaseException:
            self.db.rollback()
            raise
        else:
            self.db.commit()

    def count(self, scope):
        result = self.db.execute("SELECT used FROM counters WHERE scope = ?", (scope,)).fetchone()
        return result[0] if result else 0

    def increment(self, scope, expires):
        self.db.execute("""
            INSERT INTO counters (scope, expires, used) VALUES (?, ?, 1)
            ON CONFLICT(scope) DO UPDATE SET used = used + 1
        """, (scope, expires))

    def check_issuance(self, ip_digest, now):
        hour = now // SESSION_SECONDS
        day = now // DAY_SECONDS
        per_ip = f"session-ip:{hour}:{ip_digest}"
        per_day = f"session-day:{day}"
        if self.count(per_ip) >= MAX_SESSIONS_PER_IP or self.count(per_day) >= MAX_SESSIONS_PER_DAY:
            raise Rejected(429, "session_rate_limit")
        return (per_ip, (hour + 1) * SESSION_SECONDS), (per_day, (day + 1) * DAY_SECONDS)

    def issue(self, ip_digest, digest, now):
        with self.transaction():
            limits = self.check_issuance(ip_digest, now)
            self.db.execute("DELETE FROM sessions WHERE expires <= ?", (now,))
            self.db.execute("DELETE FROM counters WHERE expires <= ?", (now,))
            for scope, expires in limits:
                self.increment(scope, expires)
            self.db.execute("INSERT INTO sessions (digest, expires) VALUES (?, ?)", (digest, now + SESSION_SECONDS))

    def session_used(self, digest, now):
        result = self.db.execute("SELECT used FROM sessions WHERE digest = ? AND expires > ?", (digest, now)).fetchone()
        if result is None:
            raise Rejected(401, "invalid_session")
        return result[0]

    def reserve_call(self, digest, ip_digest, now):
        day = now // DAY_SECONDS
        per_day = f"calls-day:{day}"
        per_ip = f"calls-ip:{day}:{ip_digest}"
        expires = (day + 1) * DAY_SECONDS
        with self.transaction():
            if self.session_used(digest, now) >= MAX_CALLS_PER_SESSION:
                raise Rejected(429, "session_quota")
            if self.count(per_ip) >= MAX_CALLS_PER_IP_PER_DAY:
                raise Rejected(429, "ip_daily_quota")
            if self.count(per_day) >= MAX_CALLS_PER_DAY:
                raise Rejected(429, "daily_quota")
            self.db.execute("UPDATE sessions SET used = used + 1 WHERE digest = ?", (digest,))
            self.increment(per_day, expires)
            self.increment(per_ip, expires)
        return per_day, per_ip

    def refund_call(self, digest, scopes):
        with self.transaction():
            self.db.execute("UPDATE sessions SET used = used - 1 WHERE digest = ? AND used > 0", (digest,))
            self.db.executemany("UPDATE counters SET used = used - 1 WHERE scope = ? AND used > 0",
                                ((scope,) for scope in scopes))


class JuryGateway:
    def __init__(self, database, ip_key, backend_url):
        if len(ip_key) < 32:
            raise ValueError("IP digest credential must contain at least 32 bytes")
        self.database = database
        self.ip_key = ip_key
        self.backend_url = backend_url
        self.backend_token = None
        self.backend_expiry = 0
        self.backend_lock = asyncio.Lock()
        self.issuance_lock = asyncio.Lock()

    async def resources(self, app):
        with closing(Quotas(self.database)) as self.quotas:
            async with aiohttp.ClientSession(auto_decompress=False, headers={"Accept-Encoding": "identity"}) as self.http:
                yield

    async def backend_request(self, operation, *, payload=None, token=None, timeout):
        route = f"{self.backend_url}/v1/{operation}"
        headers = {"Authorization": f"Bearer {token}"} if token else None
        async with self.http.post(route, json=payload, headers=headers, allow_redirects=False,
                                  timeout=aiohttp.ClientTimeout(total=timeout)) as response:
            raw = await read_limited(response.content, MAX_BODY)
            body = json.loads(raw.decode("utf-8"))
            if not isinstance(body, dict):
                raise ValueError("Invalid backend response shape")
            return response.status, body

    async def backend_session(self, *, refresh=False, rejected=None):
        async with self.backend_lock:
            if (not refresh and self.backend_token and self.backend_token != rejected
                    and time.monotonic() < self.backend_expiry):
                return self.backend_token
            try:
                status, body = await self.backend_request("session", timeout=2)
            except (aiohttp.ClientError, OSError, ValueError, RecursionError):
                raise Rejected(503, "backend_unavailable") from None
            token = body.get("token")
            duration = body.get("expiresIn")
            if (status != 200 or not isinstance(token, str) or not re.fullmatch(r"[A-Za-z0-9_-]{32,128}", token)
                    or type(duration) is not int or not 1 <= duration <= SESSION_SECONDS):
                raise Rejected(503, "backend_unavailable")
            self.backend_token = token
            self.backend_expiry = time.monotonic() + duration - 1
            return token

    async def open_session(self, request, ip_digest):
        if await request_body(request):
            raise Rejected(400, "unexpected_body")
        try:
            async with asyncio.timeout(3):
                async with self.issuance_lock:
                    self.quotas.check_issuance(ip_digest, int(time.time()))
                    await self.backend_session(refresh=True)
                    token = secrets.token_hex(32)
                    self.quotas.issue(ip_digest, token_digest(token), int(time.time()))
        except TimeoutError:
            raise Rejected(503, "backend_unavailable") from None
        return json_response({"token": token, "expiresIn": SESSION_SECONDS})

    async def infer(self, request, operation, ip_digest):
        authorization = request.headers.getall("Authorization", [])
        parts = authorization[0].split(" ", 1) if len(authorization) == 1 else []
        if len(parts) != 2 or parts[0] != "Bearer" or not TOKEN_PATTERN.fullmatch(parts[1]):
            raise Rejected(401, "invalid_session")
        digest = token_digest(parts[1])
        self.quotas.session_used(digest, int(time.time()))

        if request.content_type != "application/json":
            raise Rejected(415, "expected_json")
        raw = await request_body(request)
        try:
            payload = json.loads(raw.decode("utf-8"))
        except (ValueError, RecursionError):
            raise Rejected(400, "invalid_json") from None
        try:
            validate(operation, payload)
        except (ValueError, KeyError, TypeError, RecursionError):
            raise Rejected(400, "invalid_payload") from None

        timeout = DEADLINES[operation] + 1
        try:
            async with asyncio.timeout(timeout):
                token = await self.backend_session()
                scopes = self.quotas.reserve_call(digest, ip_digest, int(time.time()))
                status, body = await self.backend_request(operation, payload=payload, token=token, timeout=timeout)
                if status == 401 and body == {"error": "unauthorized"}:
                    token = await self.backend_session(rejected=token)
                    status, body = await self.backend_request(operation, payload=payload, token=token, timeout=timeout)
        except TimeoutError:
            raise Rejected(504, "timeout") from None
        except (aiohttp.ClientError, OSError):
            raise Rejected(503, "backend_unavailable") from None
        except (ValueError, RecursionError):
            raise Rejected(502, "invalid_backend_response") from None

        if status not in (200, 400, 409, 422, 429, 500, 502, 503, 504):
            raise Rejected(502, "invalid_backend_response")
        if status == 429 and body == {"error": "busy"}:
            # The private server emits this response before contacting the model.
            self.quotas.refund_call(digest, scopes)
        return json_response(body, status)

    async def handle(self, request):
        try:
            raw_path = request.raw_path
            if "?" in raw_path:
                raise Rejected(400, "unexpected_query")
            operation = OPERATIONS_BY_PATH.get(raw_path)
            if not operation and raw_path != SESSION_PATH:
                raise Rejected(404, "not_found")
            if request.method != "POST":
                raise Rejected(405, "method_not_allowed")
            address = client_address(request)
            ip_digest = hmac.new(self.ip_key, b"jury-ip\0" + address.packed, hashlib.sha256).hexdigest()
            if raw_path == SESSION_PATH:
                return await self.open_session(request, ip_digest)
            return await self.infer(request, operation, ip_digest)
        except Rejected as error:
            response = json_response({"error": error.code}, error.status)
            if error.close:
                response.force_close()
            return response
        except sqlite3.Error:
            return json_response({"error": "relay_unavailable"}, 503)


def application(database, ip_key, backend_url=BACKEND_URL):
    gateway = JuryGateway(database, ip_key, backend_url)
    logger = logging.Logger("cannibalcafe-jury-http")
    logger.disabled = True
    app = web.Application(client_max_size=MAX_BODY, logger=logger,
                          handler_args={"auto_decompress": False, "lingering_time": 0, "logger": logger})
    app.cleanup_ctx.append(gateway.resources)
    app.router.add_route("*", "/{tail:.*}", gateway.handle)
    return app


if __name__ == "__main__":
    database = Path(os.environ["STATE_DIRECTORY"]) / "quotas.sqlite3"
    ip_key = (Path(os.environ["CREDENTIALS_DIRECTORY"]) / "ip-digest-key").read_bytes()
    web.run_app(application(database, ip_key), path=SOCKET_PATH, access_log=None, print=None, shutdown_timeout=5)
