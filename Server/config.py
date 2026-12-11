"""本地测试配置：直接修改这里，然后用 Python 3.12 执行 run.py。

同名环境变量优先于本文件。填写真实凭据后不要公开此文件。
"""

from pathlib import Path

# 百度应用凭据：填写这两项。
BAIDU_CLIENT_ID = "bskApfx2wyEWRw8Ma2wrRE0Qmz3fIMyP"
BAIDU_CLIENT_SECRET = "yG8pMz1Cc3QuXVGjc6PTv20ds9BcyM89"

# 必须与百度应用后台允许的回调地址一致。
BAIDU_REDIRECT_URI = "http://127.0.0.1:5080/oauth/callback"

# 本机测试不检查接口接入密钥；正式部署需要认证时改为 True。
AUTH_ENABLED = False
ADMIN_KEY = ""
CLIENT_KEYS = []

# 生成一次后粘贴到这里，后续重启、升级都保留相同值：
# .venv/bin/python -c 'from cryptography.fernet import Fernet; print(Fernet.generate_key().decode())'
# Windows 将 .venv/bin/python 换为 .venv/Scripts/python.exe。
TOKEN_ENCRYPTION_KEY = "Bv0PatZhHsfOKKIzes9XHz6WkZp7AUGRbu-QeQ-zF-E="

# 相对脚本定位数据目录，不受启动终端所在目录影响。
DATA_DIR = Path(__file__).resolve().parent / "data"

# Linux 访问日志。部署前创建目录并交给服务用户：
# sudo install -d -o baidupan -g baidupan -m 750 /var/log/baidupan
ACCESS_LOG_PATH = Path("/home/BaiduPanServer/yunpanserver/access.log")
