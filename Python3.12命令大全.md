# Python 3.12 命令大全

适用版本：CPython 3.12.x。面向 Linux 服务端和 Windows 开发环境，按“查环境 → 运行程序 → 安装依赖 → 测试排错 → 部署”组织。

这里讲的是终端命令。`print()`、`for`、`def` 等属于 Python 代码语法；`cd`、`ls`、`systemctl` 等属于操作系统命令。第三方包可以继续增加自己的命令，本文覆盖解释器参数及日常开发、运维常用工具。

## 1. 先分清三类参数

```text
python [解释器参数] [-c 代码 | -m 模块 | 脚本文件 | -] [交给程序的参数]
```

示例：

```bash
python -u run.py --port 8000
```

- `python`：启动解释器。
- `-u`：解释器参数，控制输出缓冲。
- `run.py`：运行哪个文件。
- `--port 8000`：传给 run.py，只有脚本实现了这个选项才有效。

你当前项目的 `run.py` **没有实现 --port 参数**，监听地址和端口固定为 `127.0.0.1:5080`；上面的端口示例只是通用说明。

另一个例子：

```bash
python -m unittest discover -s tests -v
```

`-m` 属于 Python；`discover -s tests -v` 属于 unittest。不同工具的同名参数含义可能不同：`python -v` 是导入日志，`unittest -v` 是详细测试结果，`pip -V` 是 pip 版本。

## 2. Python、python3、python3.12、py 的区别

| 写法 | 含义 |
| --- | --- |
| `python` | PATH 中名为 python 的程序，不保证是3.12 |
| `python3` | 一般指系统默认 Python3，不保证是3.12 |
| `python3.12` | 明确使用3.12，前提是安装了该命令 |
| `py -3.12` | Windows Python 启动器选择3.12，前提是安装了启动器及对应解释器 |
| `.venv/bin/python` | Linux 当前项目虚拟环境的解释器 |
| `.venv/Scripts/python.exe` | Windows 当前项目虚拟环境的解释器 |

Linux 项目创建环境时建议用 `python3.12`；日常运行使用虚拟环境中的解释器，避免用错版本或依赖。

## 3. 查看版本、路径和帮助

### 3.1 版本与帮助

```bash
python --version
python -V
python -VV
python --help
python --help-all
python --help-env
python --help-xoptions
```

| 命令 | 用途 |
| --- | --- |
| `--version`、`-V` | Python版本 |
| `-VV` | 版本及构建信息 |
| `--help`、`-h`、`-?` | 基本帮助 |
| `--help-all` | 完整命令行帮助 |
| `--help-env` | PYTHON 开头的环境变量帮助 |
| `--help-xoptions` | 实现相关的 -X 选项 |

### 3.2 查当前解释器

```bash
python -c "import sys; print(sys.executable)"
python -c "import sys; print(sys.version)"
python -c "import platform; print(platform.python_implementation())"
python -c "import platform; print(platform.platform())"
python -c "import platform; print(platform.machine())"
python -c "import struct; print(struct.calcsize('P') * 8)"
```

最后一条显示当前解释器的指针位数，常见结果为64。

查命令来自哪里：

```bash
# Linux Bash
command -v python3.12
command -v python
```

```powershell
# Windows PowerShell
Get-Command python
where.exe python
```

### 3.3 查工作目录和导入路径

```bash
python -c "import os; print(os.getcwd())"
python -c "import sys; print(*sys.path, sep='\n')"
python -m site
python -m sysconfig
```

工作目录影响相对路径。`sys.path` 是 Python 查找模块的位置；`site` 查看包目录，`sysconfig` 查看解释器安装配置。

## 4. 运行 Python 的六种方式

### 4.1 交互模式

```bash
python
```

看到 `>>>` 后输入 Python 代码：

```python
print("你好，Python")
1 + 2
exit()
```

不要把 `>>>` 提示符复制进去。Linux 可用 Ctrl+D 结束输入；Windows 通常用 Ctrl+Z 后回车。Ctrl+C 一般中断当前运算，不等同于退出解释器。

### 4.2 执行文件

```bash
python main.py
python /opt/myapp/main.py
python "my scripts/main.py"
```

路径有空格时加引号。文件名只是示例，实际执行前应存在对应文件。

### 4.3 执行一行代码：-c

```bash
python -c "print('Hello Python')"
python -c "import sys; print(sys.version_info[:2])"
python -c "from pathlib import Path; print(Path.cwd())"
```

分号可以分隔简单语句；复杂程序通常写成 .py 文件更易维护。

### 4.4 运行模块：-m

```bash
python -m pip --version
python -m unittest --help
python -m venv --help
```

`-m` 后写模块名，不写 `.py`。并非所有模块都能直接运行，包通常需要提供 `__main__.py`。

脚本与模块示例：

```text
project/
  mypackage/
    __init__.py
    worker.py
```

在 project 目录运行：

```bash
python -m mypackage.worker
```

这有助于包内相对导入正确工作。不要机械地把任何脚本文件路径都改写为模块名。

### 4.5 从标准输入读取：-

Linux Bash：

```bash
printf 'print(1 + 2)\n' | python -

python - <<'PY'
from pathlib import Path
print(Path.cwd())
print("多行 Python")
PY
```

PowerShell：

```powershell
@'
from pathlib import Path
print(Path.cwd())
print("多行 Python")
'@ | python -
```

`<<'PY'` 是 Bash 语法，`@' ... '@` 是 PowerShell 语法，不能混用。

### 4.6 运行可执行包、目录或 pyz

若目录或 ZIP 内有入口 `__main__.py`，可按其结构运行：

```bash
python my_application/
python application.pyz
```

普通目录或普通ZIP不一定具备可执行入口。

## 5. 给脚本传参数

创建 `args_demo.py`：

```python
import sys
print(sys.argv)
```

执行：

```bash
python args_demo.py hello 123 --name Alice
```

程序收到的是字符串列表：

```text
['args_demo.py', 'hello', '123', '--name', 'Alice']
```

`sys.argv[0]` 是脚本名，后面才是参数。`--name` 不会自动变成变量，需要程序自己解析，常用标准库 argparse：

```python
import argparse

parser = argparse.ArgumentParser()
parser.add_argument("--name", default="World")
parser.add_argument("--count", type=int, default=1)
args = parser.parse_args()
for _ in range(args.count):
    print("Hello", args.name)
```

保存为 hello.py 后：

```bash
python hello.py --help
python hello.py --name Alice --count 3
```

注意：`python --help` 查看解释器帮助，`python hello.py --help` 查看脚本自己实现的帮助。

## 6. 解释器常用参数速查

这些参数放在脚本名或 `-m` 前面：

| 参数 | 作用 | 示例 |
| --- | --- | --- |
| `-c` | 执行代码字符串 | `python -c "print(123)"` |
| `-m` | 将模块作为程序运行 | `python -m unittest` |
| `-i` | 脚本结束后进入交互模式 | `python -i demo.py` |
| `-u` | 标准输出和错误输出不缓冲 | `python -u demo.py` |
| `-B` | 不写入导入模块的 .pyc 缓存 | `python -B demo.py` |
| `-q` | 交互启动不显示版本横幅 | `python -q` |
| `-v` | 输出模块导入过程 | `python -v demo.py` |
| `-vv` | 更详细的导入搜索信息 | `python -vv demo.py` |
| `-W` | 设置警告规则 | `python -W default demo.py` |
| `-E` | 忽略 PYTHON 开头的环境变量 | `python -E demo.py` |
| `-s` | 不加载用户级 site-packages | `python -s demo.py` |
| `-S` | 启动时不自动导入 site | `python -S demo.py` |
| `-P` | 不自动在导入路径前加入潜在不安全路径 | `python -P demo.py` |
| `-I` | 隔离模式，包含 -E、-s、-P 的效果 | `python -I -c "import sys; print(sys.path)"` |
| `-O` | 去掉 assert 及依赖 __debug__ 的代码 | `python -O demo.py` |
| `-OO` | 在 -O 基础上去掉文档字符串 | `python -OO demo.py` |
| `-b` | 对部分 bytes/str 混用发出警告 | `python -b demo.py` |
| `-bb` | 将上述相关警告升级为错误 | `python -bb demo.py` |
| `-x` | 跳过源文件第一行 | `python -x demo.py` |
| `-d` | 解析器调试，通常仅调试构建有效 | `python -d demo.py` |

`-O` 不保证程序更快，且不能把必须执行的校验写在 assert 中。`-I`、`-P`、`-S` 会影响导入环境，不要在没确认模块路径的情况下直接加到现有服务启动命令。

与哈希校验的字节码缓存相关的高级选项：

```bash
python --check-hash-based-pycs always demo.py
python --check-hash-based-pycs default demo.py
python --check-hash-based-pycs never demo.py
```

这个选项控制相应 .pyc 的校验策略，不是 Python 包完整性校验。

## 7. Python 3.12 的 -X 高级选项

`-X` 用于 CPython 的实现选项，其他 Python 实现不一定相同。以下按3.12整理，不混入更新版本才提供的选项。

| 选项 | 用途 |
| --- | --- |
| `-X dev` | 开发模式，增加运行期检查和诊断 |
| `-X faulthandler` | 原生崩溃等故障时输出 Python 堆栈 |
| `-X importtime` | 输出导入耗时 |
| `-X tracemalloc` | 跟踪 Python 内存分配 |
| `-X tracemalloc=10` | 内存跟踪保留10层堆栈 |
| `-X utf8` 或 `-X utf8=1` | 开启UTF-8模式 |
| `-X utf8=0` | 关闭UTF-8模式 |
| `-X warn_default_encoding` | 提醒未显式指定文本编码的相关用法 |
| `-X pycache_prefix=路径` | 将字节码缓存写到指定目录树 |
| `-X no_debug_ranges` | 减少代码对象中的细粒度位置信息 |
| `-X frozen_modules=on` 或 `off` | 控制是否使用冻结模块 |
| `-X int_max_str_digits=N` | 限制受影响的整数与字符串转换长度 |
| `-X perf` | Linux perf 分析支持，取决于平台和构建 |
| `-X showrefcount` | 引用计数调试，通常需调试构建 |

示例：

```bash
python -X dev demo.py
python -X faulthandler demo.py
python -X importtime -c "import json"
python -X utf8 -c "print('中文输出')"
python -X warn_default_encoding demo.py
python -X pycache_prefix=.python-cache demo.py
```

`-X tracemalloc` 只开启跟踪，不自动生成完整内存报告，需要程序调用 tracemalloc 的快照等接口。整数转换上限设为0会关闭相应保护，日常项目通常无需修改。

## 8. 虚拟环境 venv

### 8.1 创建

Linux：

```bash
python3.12 -m venv .venv
.venv/bin/python --version
```

Windows：

```powershell
python --version
python -m venv .venv
& .venv/Scripts/python.exe --version
```

先确认 Windows 的 python 是3.12；安装了启动器时，也可以用 `py -3.12 -m venv .venv`。

### 8.2 激活与退出

```bash
# Linux Bash
source .venv/bin/activate
python --version
deactivate
```

```powershell
# Windows PowerShell
.\.venv\Scripts\Activate.ps1
python --version
deactivate
```

Windows CMD 的激活命令是 `.venv\Scripts\activate.bat`，与 PowerShell 不同。

激活只是让当前终端优先找到环境中的命令，**不激活也能运行**：

```bash
.venv/bin/python main.py
.venv/bin/python -m pip list
```

如果 PowerShell 阻止执行激活脚本，可以直接使用 `.venv/Scripts/python.exe`，不必为了运行项目调整系统执行策略。

### 8.3 判断是否在虚拟环境

```bash
python -c "import sys; print(sys.prefix != sys.base_prefix)"
```

输出 True 表示当前解释器处于虚拟环境。

### 8.4 venv 进阶参数

| 参数 | 含义 |
| --- | --- |
| `--prompt 名称` | 自定义激活后的提示名称 |
| `--without-pip` | 创建时不安装 pip |
| `--upgrade-deps` | 升级环境中的核心引导依赖 |
| `--system-site-packages` | 允许读取系统级包，降低隔离程度 |
| `--copies` | 尽量使用复制方式创建解释器文件 |
| `--symlinks` | 尝试使用符号链接，需平台支持 |
| `--upgrade` | 基础解释器原地升级后更新环境 |
| `--clear` | 先清空目标目录，谨慎使用 |

```bash
python -m venv --prompt baidupan .venv
python -m venv --help
```

虚拟环境不应跨Windows/Linux复制，也不应与项目源码一起提交；在目标平台根据依赖清单重建。

## 9. pip 包管理

以下命令建议在已激活的虚拟环境执行，或把 `python` 换成虚拟环境解释器完整路径。

### 9.1 为什么使用 python -m pip

```bash
python -m pip --version
```

它会使用当前 python 对应的 pip，减少“包装到另一个解释器里”的问题。

### 9.2 安装依赖

```bash
python -m pip install httpx
python -m pip install fastapi uvicorn httpx cryptography
python -m pip install "httpx==0.28.1"
python -m pip install "httpx>=0.28,<0.29"
python -m pip install -r requirements.txt
```

指定版本范围时加引号，避免 `>`、`<` 被终端解释成重定向。

从官方HTTPS源安装：

```bash
python -m pip install --index-url https://pypi.org/simple -r requirements.txt
```

你当前服务端已固定依赖版本，部署时使用 requirements.txt，不要随意逐个升级其中的包。

### 9.3 查看与检查

```bash
python -m pip list
python -m pip list --outdated
python -m pip show httpx
python -m pip check
python -m pip freeze
python -m pip inspect
```

| 子命令 | 用途 |
| --- | --- |
| `list` | 已安装包及版本 |
| `list --outdated` | 查询哪些包有更新，需要联网 |
| `show` | 一个包的位置、版本、依赖等 |
| `check` | 检查已安装依赖约束是否满足，不等于漏洞扫描 |
| `freeze` | 将环境中的包版本输出为依赖清单格式 |
| `inspect` | 输出JSON形式的环境与包元数据，需相应 pip 版本支持 |

保存当前环境快照：

```bash
python -m pip freeze > requirements-current.txt
```

重定向会覆盖同名文件，示例使用新文件名，避免覆盖项目原依赖清单。freeze 是当前环境快照，不等于跨平台通用的完整锁定方案。

### 9.4 升级、重装与卸载

```bash
python -m pip install --upgrade pip
python -m pip install --upgrade httpx
python -m pip install --force-reinstall "httpx==0.28.1"
python -m pip uninstall httpx
```

这些操作会修改当前环境。生产项目先在独立环境验证，再更新清单和部署，不要在运行中的服务环境随意升级。`uninstall -y` 可以跳过询问，仅在明确要卸载时使用。

### 9.5 pip 缺失

```bash
python -m ensurepip --upgrade
```

部分Linux发行版单独打包 pip、venv，ensurepip 可能不可用；按发行版安装相应组件。例如本项目Ubuntu24.04使用 `python3.12-venv` 创建项目环境。

### 9.6 配置、网络及缓存

```bash
python -m pip config list
python -m pip config debug
python -m pip cache dir
python -m pip cache info
python -m pip cache list
python -m pip debug --verbose
```

配置输出可能包含私有源地址或凭据，分享日志前先检查。临时设置超时和重试次数：

```bash
python -m pip install --timeout 60 --retries 3 -r requirements.txt
```

### 9.7 下载、wheel 和离线安装

```bash
python -m pip download -r requirements.txt -d packages
python -m pip wheel -r requirements.txt -w wheelhouse
python -m pip install --no-index --find-links=wheelhouse -r requirements.txt
```

download 可能下载源码包；wheel 会尝试构建wheel，可能需要编译器。离线安装必须先准备齐全部依赖，而且文件要兼容目标Python版本、CPU和操作系统。Windows下载的原生wheel通常不能直接给Linux用。

查看某个分发文件的SHA256：

```bash
python -m pip hash packages/example.whl
```

`example.whl` 是占位文件名，应替换为实际存在的wheel。

### 9.8 安装本地项目

```bash
python -m pip install .
python -m pip install -e .
```

第二条是可编辑安装。前提是项目配置了相应构建后端和包结构；当前百度服务端的部署方式是安装 requirements.txt 再执行 run.py，不需要这两条。

pip 的版本独立于Python版本，使用前可查看 `python -m pip 子命令 --help`。不要把终端里的每个pip新功能都理解为Python3.12解释器自带功能。

## 10. unittest 自动测试

### 10.1 自动发现

```bash
python -m unittest discover -s tests -v
```

| 部分 | 含义 |
| --- | --- |
| `-m unittest` | 运行标准库测试工具 |
| `discover` | 查找测试 |
| `-s tests` | 从tests目录开始 |
| `-v` | 显示每项结果 |

默认匹配 `test*.py`。项目中的测试文件一般写成 `test_server.py` 这类名字。

### 10.2 常用选项

```bash
python -m unittest discover -s tests -p "test_server.py" -v
python -m unittest discover -s tests -p "test_*.py" -v
python -m unittest discover -s tests -k concurrent -v
python -m unittest discover -s tests -f -v
python -m unittest discover -s tests -b -v
python -m unittest discover -s tests -q
```

| 选项 | 含义 |
| --- | --- |
| `-p` | 文件名匹配模式 |
| `-k` | 按测试名称筛选；上例匹配名称包含concurrent的测试 |
| `-f` | 首次失败或错误后停止 |
| `-b` | 缓冲测试输出，失败时显示 |
| `-q` | 简洁输出 |
| `-t` | 指定项目顶层目录，影响模块导入 |
| `-c` | 对Ctrl+C做测试友好的处理 |

按模块或单个方法运行的通用写法：

```bash
python -m unittest tests.test_math
python -m unittest tests.test_math.MathTests
python -m unittest tests.test_math.MathTests.test_add -v
```

这些名字是假设的示例，要求对应模块可导入，通常需正确的目录结构及 `__init__.py`。当前百度项目直接使用 discover 命令最方便。

### 10.3 看结果

| 输出 | 含义 |
| --- | --- |
| `ok` | 通过 |
| `FAIL` | 断言不符合预期 |
| `ERROR` | 出现未处理异常或测试初始化等错误 |
| `skipped` | 被跳过 |
| `OK` | 整体测试运行成功；仍需留意是否存在跳过项 |
| `Ran 0 tests` | 没找到测试，不能当作功能验证成功 |

测试只是执行测试代码，不等于启动生产服务，也不能代替真实环境验收。

## 11. 调试与警告

### 11.1 pdb 单步调试

```bash
python -m pdb demo.py
```

进入 `(Pdb)` 后：

| 命令 | 用途 |
| --- | --- |
| `l` | 查看附近代码 |
| `n` | 执行下一行，不主动进入调用函数 |
| `s` | 单步，可进入函数 |
| `c` | 继续运行 |
| `b 20` | 当前文件第20行设断点 |
| `p variable` | 显示变量 |
| `pp variable` | 更易读地显示变量 |
| `where` 或 `bt` | 调用堆栈 |
| `q` | 退出调试 |

也可以在代码中写 `breakpoint()`。不要把断点留在无人值守的生产服务中。

### 11.2 脚本结束后检查现场

```bash
python -i demo.py
```

适合检查脚本运行后的变量状态。

### 11.3 警告控制

```bash
python -W default demo.py
python -W error demo.py
python -W ignore::DeprecationWarning demo.py
python -W error::ResourceWarning demo.py
```

`-W error` 会把相关警告作为异常处理，适合测试排错；不能为了隐藏问题统一把生产警告全部忽略。

## 12. 性能与诊断

### 12.1 timeit 小片段计时

```bash
python -m timeit "sum(range(1000))"
python -m timeit -n 1000 -r 5 "sum(range(1000))"
python -m timeit -s "values = list(range(1000))" "sum(values)"
```

`-n` 指每轮执行次数，`-r` 指重复轮数，`-s` 是不计时的初始化代码。不适合直接拿网络请求时延做稳定基准。

### 12.2 cProfile 函数耗时

```bash
python -m cProfile -s cumulative demo.py
python -m cProfile -o profile.prof demo.py
python -m pstats profile.prof
```

在pstats交互界面可以执行 `sort cumulative`、`stats 20`、`quit`。

### 12.3 导入耗时

```bash
python -X importtime -c "import json"
```

可用于分析启动时哪些模块导入慢。

### 12.4 trace 执行跟踪

```bash
python -m trace --trace demo.py
python -m trace --count --summary --coverdir coverage-output demo.py
```

第一条逐行显示执行过程；第二条统计执行次数并生成报告。它会实际执行程序，不是只做静态检查，也不是完整专业覆盖率工具的替代。

## 13. 语法与字节码

```bash
python -m py_compile demo.py
python -m compileall -q src
python -m tabnanny demo.py
python -m dis demo.py
```

| 工具 | 用途 |
| --- | --- |
| `py_compile` | 将指定文件编译为字节码，可发现语法错误 |
| `compileall` | 批量编译目录，通常生成__pycache__ |
| `tabnanny` | 检查部分缩进歧义 |
| `dis` | 查看字节码反汇编 |

编译成功不表示运行一定成功，也不是把Python编译成独立原生可执行文件。

## 14. 常用标准库命令行工具

### 14.1 JSON格式化与校验

```bash
python -m json.tool input.json
python -m json.tool input.json output.json
python -m json.tool --no-ensure-ascii input.json
python -m json.tool --sort-keys input.json
```

无效JSON会报错。`--no-ensure-ascii` 便于直接阅读中文；不要用同一个文件同时作为输入和输出。

### 14.2 临时静态文件服务器

```bash
python -m http.server 8000 --bind 127.0.0.1
python -m http.server 8000 --bind 127.0.0.1 --directory public
```

浏览器访问 `http://127.0.0.1:8000`，Ctrl+C停止。它只用于临时文件分享或调试，不是FastAPI服务，也不能替代你项目的 run.py。绑定回环地址可避免把当前目录无意暴露给其他机器。

### 14.3 ZIP压缩包

```bash
python -m zipfile -l archive.zip
python -m zipfile -t archive.zip
python -m zipfile -c archive.zip file1.txt folder
python -m zipfile -e archive.zip extracted
```

依次为列表、完整性测试、创建和解压。压缩前确认文件范围，避免把 `.env`、Token数据和虚拟环境一起打包。

### 14.4 TAR压缩包

```bash
python -m tarfile -l archive.tar.gz
python -m tarfile -t archive.tar.gz
python -m tarfile -c archive.tar.gz file1.txt folder
python -m tarfile --filter data -e archive.tar.gz extracted
```

Python3.12支持提取过滤器；示例显式使用data过滤器。不可信压缩包仍需额外检查，过滤器不是对任意输入的全面安全保证。

### 14.5 gzip

```bash
python -m gzip --help
python -m gzip -d sample.txt.gz
```

gzip是单个数据流压缩，不等于能够存放多个目录文件的ZIP或TAR。

### 14.6 查看文档

```bash
python -m pydoc json
python -m pydoc pathlib.Path
```

也可以在交互解释器中使用：

```python
help(str)
help("json")
```

### 14.7 检查文档中的示例

```bash
python -m doctest -v demo.py
```

它执行符合doctest格式的文档示例，并检查输出是否符合预期。

### 14.8 将纯Python程序组织为pyz

```bash
python -m zipapp application_dir -o application.pyz
python application.pyz
```

目录需有 `__main__.py`。pyz通常仍依赖Python解释器，也不会自动解决原生扩展和全部第三方依赖，当前服务端无需采用此方式。

## 15. 常用Python环境变量

| 变量 | 用途或对应参数 |
| --- | --- |
| `PYTHONUNBUFFERED=1` | 关闭输出缓冲，类似-u |
| `PYTHONDONTWRITEBYTECODE=1` | 不写.pyc，类似-B |
| `PYTHONUTF8=1` | 开启UTF-8模式 |
| `PYTHONIOENCODING=utf-8` | 控制标准输入输出的文本编码 |
| `PYTHONWARNINGS=default` | 控制警告，类似-W |
| `PYTHONFAULTHANDLER=1` | 启用故障堆栈 |
| `PYTHONDEVMODE=1` | 开发模式 |
| `PYTHONPROFILEIMPORTTIME=1` | 导入耗时日志 |
| `PYTHONTRACEMALLOC=10` | 开启内存分配跟踪并设置堆栈深度 |
| `PYTHONPYCACHEPREFIX=路径` | 字节码缓存目录 |
| `PYTHONNOUSERSITE=1` | 禁用用户包目录 |
| `PYTHONSAFEPATH=1` | 调整启动时自动添加路径的行为 |
| `PYTHONPATH` | 额外模块搜索目录，Linux用冒号、Windows用分号分隔 |
| `PYTHONHASHSEED` | 控制相关哈希随机种子，日常无需固定 |
| `PYTHONBREAKPOINT=0` | 禁用默认breakpoint处理 |
| `PYTHONMALLOC=debug` | 启用相关内存调试钩子 |

Linux当前终端设置和单条命令设置：

```bash
export PYTHONUNBUFFERED=1
python demo.py

PYTHONUNBUFFERED=1 python demo.py
```

第二种只对这一条命令生效。PowerShell：

```powershell
$env:PYTHONUNBUFFERED = '1'
python demo.py
Remove-Item Env:PYTHONUNBUFFERED
```

新开的独立终端不会自动继承另一个终端临时设置的变量。生产项目通常由systemd等进程管理器注入配置。

`BAIDU_CLIENT_ID`、`ADMIN_KEY` 等是你项目自己定义的配置，Python不会替其他程序自动识别这些名字。`-E` 仅忽略Python自己的相关环境变量，不会删除项目的业务环境变量。

## 16. 输出日志、错误输出和退出码

### 16.1 Bash重定向

```bash
python -u demo.py > output.log
python -u demo.py 2> error.log
python -u demo.py > all.log 2>&1
python -u demo.py >> all.log 2>&1
```

| 写法 | 含义 |
| --- | --- |
| `>` | 输出到文件，覆盖原内容 |
| `>>` | 追加 |
| `2>` | 错误输出到文件 |
| `2>&1` | 错误输出合并到当前标准输出位置 |

PowerShell合并全部输出流可以写：

```powershell
python -u demo.py *> all.log
python -u demo.py *>> all.log
```

日志不要包含真实的应用密钥、Bearer密钥或Token正文。

### 16.2 退出码

Python代码：

```python
import sys
sys.exit(0)  # 成功
```

`sys.exit(1)` 常用于表示失败，具体退出码由程序约定。

```bash
# Bash：紧接程序结束后查看
python demo.py
echo $?
```

```powershell
# PowerShell：紧接原生命令结束后查看
python demo.py
$LASTEXITCODE
```

自动部署不要只看最后一行文字，还要检查退出码及程序是否完成预期功能。

## 17. 你这个百度Token服务最常用的命令

以下Linux命令假设当前目录为 `/opt/baidupan/app`，生产环境已按部署文档设置服务账号、权限及环境文件。

### 17.1 查Python版本和依赖

```bash
.venv/bin/python --version
.venv/bin/python -m pip --version
.venv/bin/python -m pip check
```

### 17.2 安装项目依赖

```bash
.venv/bin/python -m pip install --index-url https://pypi.org/simple -r requirements.txt
```

安装权限由部署目录归属决定，不要为了解决所有权限问题统一改成全目录可写。

### 17.3 运行全部测试

```bash
.venv/bin/python -m unittest discover -s tests -v
```

### 17.4 只测试并发刷新

```bash
.venv/bin/python -m unittest discover -s tests -p "test_server.py" -k concurrent -v
```

### 17.5 手工启动

```bash
.venv/bin/python run.py
```

先在Server/config.py填写百度凭据和Token加密密钥；也可通过BAIDU_CLIENT_ID、BAIDU_CLIENT_SECRET、BAIDU_REDIRECT_URI、ADMIN_KEY、CLIENT_KEYS、TOKEN_ENCRYPTION_KEY、DATA_DIR等环境变量覆盖。项目不会自动读取server.env或.env，systemd可通过EnvironmentFile注入变量。

如果systemd实例已在运行，不要再手工启动第二份。生产使用systemd，无需激活虚拟环境：

```bash
sudo systemctl start baidupan-token
sudo systemctl status baidupan-token --no-pager
sudo systemctl restart baidupan-token
sudo journalctl -u baidupan-token -n 100 --no-pager
```

这四条是Linux系统管理命令，不是Python语法。不要把它们粘贴到 `>>>` 提示符后。

### 17.6 检查HTTP健康

```bash
curl --fail http://127.0.0.1:5080/health
```

curl也是独立工具。健康检查不等于百度授权仍有效；真实业务需验证取Token与文件操作。

### 17.7 Windows测试命令

在项目 Server 目录执行：

```powershell
& .venv/Scripts/python.exe --version
& .venv/Scripts/python.exe -m pip check
& .venv/Scripts/python.exe -m unittest discover -s tests -v
```

## 18. 常见错误与排查顺序

| 错误或现象 | 先检查什么 |
| --- | --- |
| `python: command not found` | 是否安装、命令是否叫python3.12、PATH是否正确 |
| `can't open file` | 当前目录、文件名及路径是否正确 |
| `No module named pip` | 是否使用正确环境，是否安装了pip或venv支持 |
| `ModuleNotFoundError` | 依赖是否装进当前sys.executable对应环境 |
| `SyntaxError` | Python语法、版本、引号，是否把终端命令放进了Python解释器 |
| `IndentationError` | 代码缩进层级，是否混用制表符 |
| `PermissionError` | 目标目录归属、运行账号和访问权限 |
| `Address already in use` | 端口已有程序占用，是否重复启动 |
| pip提示不支持的Python版本 | 包的requires-python限制，本项目是否确实使用3.12 |
| pip找不到版本 | 源是否可达、是否支持该Python和平台、版本是否存在 |
| pip提示externally-managed-environment | 先创建项目虚拟环境，不要直接破坏系统Python环境 |
| 测试显示Ran 0 tests | -s目录、文件匹配模式、测试方法名和导入结构 |
| 手工能跑，systemd失败 | ExecStart解释器、WorkingDirectory、环境变量、服务账号权限 |
| 改了环境变量却没变化 | 是否改到正确进程，是否重启了服务 |
| `import`到错误的模块 | 是否存在json.py、httpx.py等与库同名的本地文件 |

优先收集这几项：

```bash
python --version
python -c "import sys; print(sys.executable)"
python -c "import os; print(os.getcwd())"
python -m pip --version
python -m pip check
```

## 19. 最值得先记住的十条

| 命令 | 用途 |
| --- | --- |
| `python --version` | 看版本 |
| `python -c "import sys; print(sys.executable)"` | 看实际解释器 |
| `python main.py` | 跑脚本 |
| `python -m 模块名` | 跑模块 |
| `python3.12 -m venv .venv` | 创建Linux项目虚拟环境 |
| `python -m pip install -r requirements.txt` | 安装依赖 |
| `python -m pip list` | 查看依赖 |
| `python -m pip check` | 检查依赖关系 |
| `python -m unittest discover -s tests -v` | 跑测试 |
| `python --help-all` | 看完整解释器帮助 |

这些命令中的python应指向你需要的环境。对于当前服务端，Linux优先使用 `.venv/bin/python`，Windows优先使用 `.venv/Scripts/python.exe`。

## 20. 官方查询入口

- [Python3.12解释器命令行与环境变量](https://docs.python.org/3.12/using/cmdline.html)
- [Python3.12虚拟环境venv](https://docs.python.org/3.12/library/venv.html)
- [Python3.12 unittest](https://docs.python.org/3.12/library/unittest.html)
- [Python3.12标准库目录](https://docs.python.org/3.12/library/index.html)
- [pip命令参考](https://pip.pypa.io/en/stable/cli/)

本手册结合上述官方参考和本机Python3.12命令帮助整理；示例脚本名和测试模块名需替换为实际文件。没有将每条安装、卸载、网络服务或调试命令实际执行一遍，阅读时按目的选择，不要把整份文档当成一个脚本顺序运行。
