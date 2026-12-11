"""Python 3.12 百度 OAuth Token 服务；只允许单进程运行。"""

from __future__ import annotations

import asyncio
from contextlib import asynccontextmanager
from dataclasses import dataclass, field
from datetime import datetime, timezone
import hashlib
import hmac
import json
import logging
import os
from pathlib import Path
import secrets
import sys
import tempfile
import time
from urllib.parse import urlencode, urlsplit

from cryptography.fernet import Fernet, InvalidToken
from fastapi import FastAPI, Request
from fastapi.responses import HTMLResponse, JSONResponse
import httpx


class AuthorizationRequired(Exception):
    pass


class UpstreamError(Exception):
    pass


class StorageError(Exception):
    pass


class AccessLog:
    """记录请求时间、客户端 IP 和本次发出的 access token。不记录 URL 查询参数。"""

    def __init__(self, path: Path):
        try:
            path.parent.mkdir(mode=0o700, parents=True, exist_ok=True)
            self.handle = path.open("a", encoding="utf-8")
        except OSError as exc:
            raise StorageError(f"无法写入访问日志 {path}，请检查目录是否存在以及服务用户是否可写。") from exc

    def record(self, ip: str, method: str, path: str, status: int, token: str):
        when = datetime.now().astimezone().isoformat(timespec="seconds")
        line = f"{when} ip={_one_line(ip)} method={method} path={_one_line(path)} status={status} token={_one_line(token) or '-'}\n"
        self.handle.write(line)
        self.handle.flush()
        sys.stderr.write(line)
        sys.stderr.flush()

    def close(self):
        self.handle.close()


def _one_line(value: str) -> str:
    return value.replace("\r", "").replace("\n", "")


def client_ip(request: Request) -> str:
    peer = request.client.host if request.client else ""
    if peer in {"127.0.0.1", "::1"}:
        forwarded = request.headers.get("x-forwarded-for", "").split(",")[0].strip()
        if forwarded:
            return forwarded
    return peer or "-"


@dataclass(frozen=True)
class Settings:
    client_id: str
    client_secret: str = field(repr=False)
    redirect_uri: str
    admin_key: str = field(repr=False)
    client_keys: tuple[str, ...] = field(repr=False)
    encryption_key: str = field(repr=False)
    data_dir: Path
    auth_enabled: bool = True
    access_log_path: Path | None = None

    def __post_init__(self):
        log_path = self.access_log_path
        if log_path is None or not str(log_path).strip():
            log_path = self.data_dir / "access.log"
        object.__setattr__(self, "access_log_path", Path(log_path).expanduser().resolve())
        if not self.client_id.strip() or not self.client_secret.strip():
            raise ValueError("请在 config.py 或环境变量中配置 BAIDU_CLIENT_ID 和 BAIDU_CLIENT_SECRET。")
        uri = urlsplit(self.redirect_uri)
        if not uri.hostname or uri.username or uri.password or uri.query or uri.fragment:
            raise ValueError("BAIDU_REDIRECT_URI 必须是无查询参数的完整回调地址。")
        if uri.scheme != "https" and not (uri.scheme == "http" and uri.hostname in {"127.0.0.1", "localhost", "::1"}):
            raise ValueError("远程回调必须使用 HTTPS。")
        if self.auth_enabled and (len(self.admin_key.strip()) < 32 or not self.client_keys or any(len(k.strip()) < 32 for k in self.client_keys)):
            raise ValueError("ADMIN_KEY 和每个 CLIENT_KEYS 值必须至少32字符。")
        if self.auth_enabled and self.admin_key in self.client_keys:
            raise ValueError("管理员密钥不能与客户端密钥相同。")
        try:
            Fernet(self.encryption_key.encode("ascii"))
        except (ValueError, UnicodeError) as exc:
            raise ValueError("TOKEN_ENCRYPTION_KEY 必须是有效的 Fernet 密钥。") from exc

    @classmethod
    def from_env(cls, defaults: dict[str, str] | None = None):
        values = dict(defaults or {})
        values.update(os.environ)
        auth_value = values.get("AUTH_ENABLED", "true").strip().lower()
        if auth_value not in {"true", "false"}:
            raise ValueError("AUTH_ENABLED 必须是 true 或 false。")
        try:
            keys = json.loads(values.get("CLIENT_KEYS", "[]"))
            if not isinstance(keys, list) or any(not isinstance(k, str) for k in keys):
                raise ValueError
        except (ValueError, TypeError) as exc:
            raise ValueError('CLIENT_KEYS 必须是 JSON 字符串数组，例如 ["设备密钥"]。') from exc
        log_path = values.get("ACCESS_LOG_PATH", "").strip()
        return cls(
            client_id=values.get("BAIDU_CLIENT_ID", ""),
            client_secret=values.get("BAIDU_CLIENT_SECRET", ""),
            redirect_uri=values.get("BAIDU_REDIRECT_URI", ""),
            admin_key=values.get("ADMIN_KEY", ""),
            client_keys=tuple(keys),
            encryption_key=values.get("TOKEN_ENCRYPTION_KEY", ""),
            data_dir=Path(values.get("DATA_DIR", str(Path(__file__).parent / "data"))).resolve(),
            auth_enabled=auth_value == "true",
            access_log_path=Path(log_path) if log_path else None,
        )

    @classmethod
    def load(cls):
        import config

        if not isinstance(config.AUTH_ENABLED, bool):
            raise ValueError("config.py 的 AUTH_ENABLED 必须是 True 或 False。")
        return cls.from_env({
            "BAIDU_CLIENT_ID": config.BAIDU_CLIENT_ID,
            "BAIDU_CLIENT_SECRET": config.BAIDU_CLIENT_SECRET,
            "BAIDU_REDIRECT_URI": config.BAIDU_REDIRECT_URI,
            "ADMIN_KEY": config.ADMIN_KEY,
            "CLIENT_KEYS": json.dumps(config.CLIENT_KEYS),
            "TOKEN_ENCRYPTION_KEY": config.TOKEN_ENCRYPTION_KEY,
            "DATA_DIR": str(config.DATA_DIR),
            "AUTH_ENABLED": str(config.AUTH_ENABLED).lower(),
            "ACCESS_LOG_PATH": str(config.ACCESS_LOG_PATH),
        })


class InstanceLock:
    """拒绝多个服务进程操作同一数据目录，Linux flock / Windows msvcrt。"""

    def __init__(self, directory: Path):
        directory.mkdir(mode=0o700, parents=True, exist_ok=True)
        self.handle = (directory / ".instance.lock").open("a+b")
        try:
            if os.name == "nt":
                import msvcrt
                self.handle.write(b"0")
                self.handle.flush()
                self.handle.seek(0)
                msvcrt.locking(self.handle.fileno(), msvcrt.LK_NBLCK, 1)
            else:
                import fcntl
                fcntl.flock(self.handle, fcntl.LOCK_EX | fcntl.LOCK_NB)
        except OSError:
            self.handle.close()
            raise RuntimeError("该数据目录已有服务实例运行；请使用 --workers 1。") from None

    def close(self):
        self.handle.close()


@dataclass(frozen=True)
class Token:
    access_token: str = field(repr=False)
    refresh_token: str = field(repr=False)
    expires_at: float


class TokenService:
    def __init__(self, settings: Settings, client: httpx.AsyncClient):
        self.settings = settings
        self.client = client
        self.cipher = Fernet(settings.encryption_key.encode("ascii"))
        self.path = settings.data_dir / "tokens.fernet"
        self.lock = asyncio.Lock()
        self.cached: Token | None = None
        # 原 .NET 密文不能用 Fernet 解密，要求显式备份迁移，避免误覆盖。
        if (settings.data_dir / "token.enc").exists():
            raise StorageError("发现旧版 token.enc，请备份旧数据并使用新的 DATA_DIR 重新授权。")
        self._load()

    def _load(self):
        try:
            if self.path.exists():
                value = json.loads(self.cipher.decrypt(self.path.read_bytes()))
                token = Token(**value)
                if not isinstance(token.access_token, str) or not token.access_token or not isinstance(token.refresh_token, str) or not token.refresh_token:
                    raise ValueError
                if not isinstance(token.expires_at, (int, float)) or not 0 < token.expires_at < 1e12:
                    raise ValueError
                self.cached = token
        except (OSError, InvalidToken, ValueError, TypeError) as exc:
            raise StorageError("无法读取令牌，请核对数据目录、加密密钥和文件权限；不要删除原备份。") from exc

    def _save(self, token: Token):
        payload = json.dumps({"access_token": token.access_token, "refresh_token": token.refresh_token, "expires_at": token.expires_at}).encode()
        temporary = None
        try:
            self.path.parent.mkdir(mode=0o700, parents=True, exist_ok=True)
            with tempfile.NamedTemporaryFile(dir=self.path.parent, prefix=".token-", delete=False) as stream:
                temporary = Path(stream.name)
                stream.write(self.cipher.encrypt(payload))
                stream.flush()
                os.fsync(stream.fileno())
            os.replace(temporary, self.path)
        except OSError as exc:
            raise StorageError("无法保存令牌，请检查数据目录权限和磁盘空间。") from exc
        finally:
            if temporary is not None:
                temporary.unlink(missing_ok=True)

    async def authorize(self, code: str):
        async with self.lock:
            await self._exchange({"grant_type": "authorization_code", "code": code, "redirect_uri": self.settings.redirect_uri})

    async def get(self) -> Token:
        async with self.lock:
            if self.cached is None:
                raise AuthorizationRequired
            if self.cached.expires_at <= time.time() + 300:
                await self._exchange({"grant_type": "refresh_token", "refresh_token": self.cached.refresh_token})
            return self.cached

    async def _exchange(self, values: dict[str, str]):
        values = dict(values, client_id=self.settings.client_id, client_secret=self.settings.client_secret)
        try:
            # 保持百度既有 GET OAuth 协议；禁止 HTTP 客户端记录带凭据的 URL。
            response = await self.client.get("https://openapi.baidu.com/oauth/2.0/token", params=values)
            value = response.json()
            if not isinstance(value, dict):
                raise ValueError
            if value.get("error"):
                if value["error"] in {"invalid_grant", "expired_token", "invalid_token"}:
                    if values["grant_type"] == "refresh_token":
                        try:
                            self.path.unlink(missing_ok=True)
                        except OSError as exc:
                            raise StorageError("无法清除失效令牌。") from exc
                        self.cached = None
                    raise AuthorizationRequired
                raise UpstreamError
            response.raise_for_status()
            access = value.get("access_token")
            refresh = value.get("refresh_token") or (self.cached.refresh_token if self.cached else None)
            seconds = value.get("expires_in")
            if isinstance(seconds, bool):
                raise ValueError
            seconds = int(seconds)
            if not isinstance(access, str) or not access.strip() or not isinstance(refresh, str) or not refresh.strip() or not 300 < seconds < 1e10:
                raise ValueError
        except (httpx.HTTPError, ValueError, TypeError) as exc:
            raise UpstreamError from exc
        token = Token(access, refresh, time.time() + seconds)
        self._save(token)
        self.cached = token


def create_app(settings: Settings | None = None, client: httpx.AsyncClient | None = None) -> FastAPI:
    if sys.version_info[:2] != (3, 12):
        raise RuntimeError("服务端要求 Python 3.12.x。")
    settings = settings or Settings.load()
    # HTTPX 默认 INFO 日志会输出查询参数；此处禁止网络库输出凭据。
    for name in ("httpx", "httpcore"):
        logging.getLogger(name).setLevel(logging.WARNING)

    @asynccontextmanager
    async def lifespan(app: FastAPI):
        instance = InstanceLock(settings.data_dir)
        connection = client or httpx.AsyncClient(timeout=30, follow_redirects=False)
        app.state.access_log = AccessLog(settings.access_log_path)
        try:
            app.state.tokens = TokenService(settings, connection)
            yield
        finally:
            app.state.access_log.close()
            if client is None:
                await connection.aclose()
            instance.close()

    app = FastAPI(lifespan=lifespan, docs_url=None, redoc_url=None, openapi_url=None)
    states: dict[str, float] = {}

    @app.middleware("http")
    async def security(request: Request, call_next):
        path = request.url.path
        if settings.auth_enabled and (path == "/api" or path.startswith("/api/") or path == "/admin" or path.startswith("/admin/")):
            header = request.headers.get("authorization", "")
            supplied = header[7:] if header.startswith("Bearer ") else ""
            allowed = (settings.admin_key,) if path == "/admin" or path.startswith("/admin/") else settings.client_keys
            digest = hashlib.sha256(supplied.encode()).digest()
            authorized = any(hmac.compare_digest(hashlib.sha256(key.encode()).digest(), digest) for key in allowed)
            if not authorized:
                response = JSONResponse({"error": "unauthorized", "message": "接入密钥无效。"}, status_code=401)
            else:
                response = await call_next(request)
        else:
            response = await call_next(request)
        response.headers["Cache-Control"] = "no-store"
        response.headers["Referrer-Policy"] = "no-referrer"
        response.headers["X-Content-Type-Options"] = "nosniff"
        issued = getattr(request.state, "access_token", "")
        request.app.state.access_log.record(client_ip(request), request.method, path, response.status_code, issued)
        return response

    @app.exception_handler(AuthorizationRequired)
    async def authorization_error(request, exc):
        return JSONResponse({"error": "authorization_required", "message": "请管理员重新授权百度账号。"}, status_code=409)

    @app.exception_handler(UpstreamError)
    async def upstream_error(request, exc):
        return JSONResponse({"error": "baidu_unavailable", "message": "百度授权服务暂不可用，请稍后重试。"}, status_code=502)

    @app.exception_handler(StorageError)
    async def storage_error(request, exc):
        return JSONResponse({"error": "storage_unavailable", "message": "令牌存储不可用，请管理员检查数据目录。"}, status_code=503)

    @app.get("/health")
    async def health():
        return {"status": "ok"}

    @app.post("/admin/authorize")
    async def authorize():
        now = time.monotonic()
        for state in [s for s, expiry in states.items() if expiry <= now]:
            del states[state]
        if len(states) >= 100:
            return JSONResponse({"error": "too_many_authorizations"}, status_code=429)
        state = secrets.token_hex(32)
        states[state] = now + 600
        query = urlencode({"response_type": "code", "client_id": settings.client_id, "redirect_uri": settings.redirect_uri, "scope": "basic,netdisk", "state": state})
        return {"authorizationUrl": "https://openapi.baidu.com/oauth/2.0/authorize?" + query}

    @app.get("/oauth/callback")
    async def callback(request: Request):
        expires = states.pop(request.query_params.get("state", ""), 0)
        if expires <= time.monotonic():
            return JSONResponse({"error": "invalid_state", "message": "授权请求过期或 state 无效，请重新发起授权。"}, status_code=400)
        code = request.query_params.get("code", "")
        if not code.strip():
            return JSONResponse({"error": "missing_code", "message": "百度未返回授权码，授权可能已取消。"}, status_code=400)
        await request.app.state.tokens.authorize(code)
        return HTMLResponse("<!doctype html><meta charset='utf-8'><h2>百度账号授权成功，可以关闭此页面。</h2>")

    @app.get("/api/token")
    async def get_token(request: Request):
        token = await request.app.state.tokens.get()
        request.state.access_token = token.access_token
        return {"accessToken": token.access_token, "expiresAt": datetime.fromtimestamp(token.expires_at, timezone.utc).isoformat()}

    return app
