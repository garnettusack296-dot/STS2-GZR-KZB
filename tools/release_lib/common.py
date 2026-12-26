"""Shared release primitives. Nothing here invokes a shell or writes to a remote."""
import hashlib
import json
import os
from pathlib import Path
import re
import subprocess
import tempfile
import xml.etree.ElementTree as ET

ROOT = Path(__file__).resolve().parents[2]
STORE = ROOT / '.release'
MOD = 'GZR_KZB'
APP, ITEM, LIB = 2868840, 3854360901, 3747602295
REPO = 'garnettusack296-dot/STS2-GZR-KZB'
GIT = r'D:\Program Files\Git\cmd\git.exe' if os.name == 'nt' else 'git'
NETWORK = '请先检查网络；平时靠 VPN 访问 GitHub 的话，请确认已连接。不会自动重试或修改代理。'


class Stop(Exception):
    """Expected, user-actionable release failure."""


def require(ok, message):
    if not ok:
        raise Stop(message)


def version_tuple(value):
    require(isinstance(value, str) and re.fullmatch(r'(?:0|[1-9][0-9]*)\.(?:0|[1-9][0-9]*)\.(?:0|[1-9][0-9]*)', value),
            '版本须为三段数字，例如 0.10.1。')
    return tuple(map(int, value.split('.')))


def read_json(path):
    return json.loads(path.read_text('utf-8-sig'))


def encode(obj):
    return json.dumps(obj, sort_keys=True, ensure_ascii=False, indent=2).encode('utf-8')


def digest(obj):
    return hashlib.sha256(encode(obj)).hexdigest()


def project():
    return ET.parse(ROOT / f'{MOD}.csproj').getroot()


def game():
    folder = Path(project().findtext('.//Sts2Dir', ''))
    require(folder.is_absolute() and folder.is_dir(), '工程中的 Sts2Dir 不存在，请核对游戏安装位置。')
    return folder


def current_version():
    value = read_json(ROOT / f'{MOD}.json')['version']
    version_tuple(value)
    return value


def plain(path):
    require(not path.is_symlink() and not path.is_junction(), f'不接受链接或目录联接：{path}')
    return path


def local_dir(*parts):
    path = STORE
    for part in ('', *parts):
        path = plain(path / part)
        path.mkdir(exist_ok=True)
    return path


def save_once(path, data):
    """Never overwrite saved evidence; allow identical repeat checks."""
    data = data.encode('utf-8') if isinstance(data, str) else data
    if plain(path).exists():
        require(path.read_bytes() == data, f'已有不同内容，请核对本地记录：{path}')
        return
    with path.open('xb') as f:
        f.write(data)
        f.flush()
        os.fsync(f.fileno())


def run(args, *, data=b'', timeout=30, network=False):
    # File-backed I/O works under the desktop runner and avoids pipe deadlocks.
    env = dict(os.environ, GIT_TERMINAL_PROMPT='0', GCM_INTERACTIVE='Never', GH_PROMPT_DISABLED='1',
               GIT_NO_REPLACE_OBJECTS='1', PYTHONUTF8='1')
    label = Path(args[0]).stem + ' ' + (Path(args[1]).name if len(args) > 1 else '')
    with tempfile.TemporaryFile() as inp, tempfile.TemporaryFile() as out, tempfile.TemporaryFile() as err:
        inp.write(data)
        inp.seek(0)
        try:
            p = subprocess.run(args, cwd=ROOT, stdin=inp, stdout=out, stderr=err, env=env, timeout=timeout)
        except FileNotFoundError as e:
            raise Stop(f'未找到 {args[0]}，请核对安装。') from e
        except subprocess.TimeoutExpired as e:
            raise Stop(f'{label} 超时。' + (NETWORK if network else '检查本机构建环境。')) from e
        out.seek(0)
        raw = out.read()
        if p.returncode:
            err.seek(0)
            text = (err.read() or raw).decode('utf-8', 'replace').strip()
            if network:
                # Don't print transport diagnostics: URLs may contain credentials.
                if re.search(r'403|401|authentication|permission denied|gh auth login|protected branch|forbidden', text, re.I):
                    raise Stop(f'{label}：请检查 GitHub 登录、写入权限或分支保护。')
                if re.search(r'timed? out|timeout|could not resolve|TLS|SSL|connection|connect to|network|reset|unexpected EOF', text, re.I):
                    raise Stop(f'{label} 连接失败。{NETWORK}')
                raise Stop(f'{label} 被拒绝或未完成（退出码 {p.returncode}），请检查上游、登录和网络。')
            raise Stop(f'{label} 失败：{text[-450:]}')
        return raw


def git(*args, **kw):
    return run([GIT, *args], **kw)
