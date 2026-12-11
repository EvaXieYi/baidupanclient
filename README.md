# 百度网盘共享账号客户端与 Token 服务

当前服务端为 **Python 3.12 + FastAPI + Uvicorn**，部署到 Linux。Windows 客户端继续使用 C# WPF。

```text
Windows 客户端 ── HTTPS + ClientKey ──> Python Token 服务
Windows 客户端 ── access_token ──> 百度网盘上传、下载
Python Token 服务 ──> 百度 OAuth 授权、刷新
```

多个客户端共享一个百度账号。服务端保存 refresh_token，在客户端请求 Token 时提前五分钟检查并刷新，进程内异步锁避免重复刷新。Fernet 加密保存令牌，原子替换文件；操作系统文件锁拒绝多个进程操作同一数据目录。生产环境只启动一个实例。

## 服务端文件

| 文件 | 用途 |
| --- | --- |
| Server/app.py | FastAPI 接口、配置校验、授权、刷新、加密存储 |
| Server/config.py | 直接填写的 Python 配置，环境变量可覆盖同名项 |
| Server/run.py | 固定单进程、回环地址 5080、关闭访问日志的启动入口 |
| Server/requirements.txt | 已验证并锁定的 Python 依赖 |
| Server/.env.example | 生产配置示例，应用不会自动读取此文件 |
| Server/tests/ | 标准库 unittest 测试，包括真实 HTTP 启动验证 |

## 本地开发

在 Server 目录使用 Python **3.12.x** 创建虚拟环境：

```bash
python3.12 -m venv .venv
.venv/bin/python -m pip install --index-url https://pypi.org/simple -r requirements.txt
.venv/bin/python -m unittest discover -s tests -v
```

Windows 对应解释器为 `.venv/Scripts/python.exe`。本机直接在config.py填写 BAIDU_CLIENT_ID、BAIDU_CLIENT_SECRET 和 TOKEN_ENCRYPTION_KEY，然后运行虚拟环境中的 `python run.py`，无需设置环境变量。config.py默认AUTH_ENABLED=False。生产环境也可用环境变量覆盖配置，详见 [服务端部署流程.md](服务端部署流程.md)。

## 保持兼容的 API

### 本地测试：免接口认证

config.py默认 `AUTH_ENABLED=False`，可省略 ADMIN_KEY 和 CLIENT_KEYS，也可以用环境变量 `AUTH_ENABLED=false` 显式选择此模式。run.py默认只监听本机127.0.0.1:5080。

```bash
export AUTH_ENABLED=false
.venv/bin/python run.py
```

其他百度应用配置及原 TOKEN_ENCRYPTION_KEY 仍需保留。首次用 `curl -X POST http://127.0.0.1:5080/admin/authorize` 获取授权链接并完成百度账号授权；之后直接请求：

```bash
curl http://127.0.0.1:5080/api/token
```

客户端 ClientKey 可以留空，此时不发送 Authorization 请求头。免掉的是 Python 接口接入认证，不是百度账号首次 OAuth 授权。需要认证时，在config.py设置AUTH_ENABLED=True或用环境变量AUTH_ENABLED=true覆盖，并配置接入密钥。

| 接口 | 鉴权 | 功能 |
| --- | --- | --- |
| GET /health | 无 | 返回进程健康状态 |
| POST /admin/authorize | 管理员 Bearer 密钥 | 返回 authorizationUrl |
| GET /oauth/callback | 十分钟有效的一次性 state | 完成百度授权 |
| GET /api/token | 设备 Bearer 密钥 | 返回 accessToken、expiresAt |

401 表示密钥不匹配，409 表示需要授权，502 表示百度请求失败，503 表示令牌存储不可用。API 返回字段与原客户端兼容，不向客户端发送 refresh_token。

## 客户端

配置程序旁的 `clientsettings.json`：

```json
{
  "ServerUrl": "https://你的服务端域名/",
  "ClientKey": "分配给设备的客户端密钥"
}
```

启动客户端并点击“连接服务端”。远程地址必须使用 HTTPS，同机调试允许回环 HTTP。所有设备拥有同一百度账号在应用权限范围内的网盘访问权，ClientKey 不提供按目录隔离。

## 从原服务端迁移

原 ASP.NET Core 服务端源码、项目配置及测试入口已由 Python 替代。服务端不再使用 .NET、appsettings.json 或 Data Protection。旧编译缓存不会参与 Python 启动或发布，请只上传部署文档指定的 Python 文件。

原环境变量需按部署文档更名；旧 `token.enc` 与 `data/keys` 不能直接转换为 Fernet 数据。备份旧目录，停止旧服务，用新的 DATA_DIR 启动 Python，再由管理员重新授权。禁止新旧服务同时刷新同一账号的授权凭据。

新数据文件为 `DATA_DIR/tokens.fernet`，解密密钥在 `TOKEN_ENCRYPTION_KEY` 环境配置中。两者必须成套备份，重启或升级不能重新生成加密密钥。原源码暴露过的百度 SecretKey 应在控制台重置。

测试不调用真实百度账号。真实授权、Linux systemd 部署和文件传输需要在目标环境按部署文档验收。
