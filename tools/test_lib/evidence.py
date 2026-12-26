"""A single most-recent physical run. No old PASS fallback after a failed or interrupted run."""
from contextlib import contextmanager
from datetime import datetime
import hashlib
import json
import os
from pathlib import Path
import re
import uuid


STATIC = ('verify_canon', 'verify_paths', 'verify_lineages', 'verify_year_beast')
RUNTIME = ('SlayTheSpire2.exe', 'SlayTheSpire2.pck', 'fmod.dll', 'fmodstudio.dll',
           'libGodotFmod.windows.template_release.x86_64.dll', 'libspine_godot.windows.template_release.x86_64.dll',
           'crashpad_handler.exe', 'crashpad_wer.dll')
PARENTS = ('GuZhenRen', 'MyGuZhenRen')


def regular(path):
    if path.is_symlink() or path.is_junction():
        raise ValueError(f'测试证据不得通过链接读取：{path}')
    return path


def directory(path):
    regular(path).mkdir(exist_ok=True)
    return path


@contextmanager
def exclusive(folder):
    """Nonblocking OS lock; the OS releases it even when the runner is interrupted."""
    with regular(directory(folder) / 'run.lock').open('a+b') as f:
        f.seek(0)
        try:
            if os.name == 'nt':
                import msvcrt
                msvcrt.locking(f.fileno(), msvcrt.LK_NBLCK, 1)
            else:
                import fcntl
                fcntl.flock(f, fcntl.LOCK_EX | fcntl.LOCK_NB)
        except OSError as e:
            raise RuntimeError('本项目已有测试在执行或无法加锁，请等现有任务结束；不要删锁文件。') from e
        yield


def tree(path):
    """Only walk test inputs, never a player's mods/saves or project output trees."""
    for p in regular(path).iterdir():
        if regular(p).is_dir():
            yield from tree(p)
        elif p.is_file():
            yield p


def inputs(root, game, workshop, live):
    for name in ('GZR_KZB.csproj', 'GZR_KZB.json', '逐卡校勘.md', 'docs/蛊虫原著对照.md', 'docs/本命开局牌谱.md',
                 'tools/test.ps1', 'tools/check_compat.ps1', 'tools/verify_parent.py', 'obj/project.assets.json'):
        yield root / name
    for name in STATIC:
        yield root / f'tools/{name}.py'
    for folder in ('src', 'loader', 'localization', 'assets', 'compat'):
        yield from tree(root / folder)
    for module in (root / 'tools/test_lib').glob('*.py'):
        if not module.name.startswith('verify_'):
            yield module
    yield from (root / 'obj').glob('GZR_KZB.csproj.nuget.g.*')
    for parent in (root, root.parent):
        for name in ('Directory.Build.props', 'Directory.Build.targets', 'Directory.Packages.props', 'global.json'):
            if (parent / name).is_file():
                yield parent / name
    for pkg in ('3747602295', '3781723792', '3841944180'):
        yield from tree(workshop / pkg)
    yield game / 'release_info.json'
    yield from tree(game / 'data_sts2_windows_x86_64')
    if live:
        for name in RUNTIME:
            yield game / name


def checksum(path):
    with regular(path).open('rb') as f:
        return hashlib.file_digest(f, 'sha256').hexdigest()


def fingerprint(paths, settings, per_file=None):
    h = hashlib.sha256(json.dumps(settings, sort_keys=True).encode())
    for p in sorted(paths, key=str):
        value = checksum(p)
        if per_file is not None:
            per_file[p] = value
        h.update(str(p).encode('utf-8') + b'\0' + value.encode('ascii'))
    return h.hexdigest()


def outputs(root):
    base = root / 'bin/Release'
    return [base / 'GZR_KZB.dll', *(base / f'compat/GZR_KZB.{p}.dll' for p in PARENTS)]


def proof(root, folder, logs):
    paths = [folder / 'output.log', *outputs(root)]
    for name in logs:
        p = Path(name)
        if p.parent != root / 'obj' or not p.name.startswith('compat-') or p.suffix != '.log':
            raise ValueError('用例日志不在项目 obj 目录。')
        paths.append(p)
    return fingerprint(paths, {})


def write_json(path, data):
    tmp = path.with_suffix('.tmp')
    regular(tmp).write_text(json.dumps(data, ensure_ascii=False, indent=2) + '\n', encoding='utf8')
    tmp.replace(regular(path))


def begin(store, level):
    name = datetime.now().strftime('%Y%m%d-%H%M%S-') + uuid.uuid4().hex[:10]
    folder = store / name
    folder.mkdir()
    write_json(store / 'latest.json', {'run': name, 'level': level, 'state': 'running'})
    return folder


def finish(store, folder, report):
    path = folder / 'summary.json'
    write_json(path, report)
    write_json(store / 'latest.json', {'run': folder.name, 'state': 'done', 'checksum': checksum(path)})


def latest(store):
    pointer = json.loads(regular(store / 'latest.json').read_text('utf8'))
    if pointer['state'] != 'done':
        raise ValueError('上次测试未结束或被中断，不能复用。')
    if not re.fullmatch(r'\d{8}-\d{6}-[0-9a-f]{10}', pointer['run']):
        raise ValueError('测试记录位置异常。')
    folder = regular(store / pointer['run'])
    path = folder / 'summary.json'
    if checksum(path) != pointer['checksum']:
        raise ValueError('测试摘要已变化。')
    return folder, json.loads(path.read_text('utf8'))


def reusable(root, store, request, stamp, force):
    # Exact requests only. A subset is not a final acceptance run, even with identical files.
    if force or request['level'] == 'L3':
        return None
    try:
        folder, data = latest(store)
        if (data['ok'] is True and data['request'] == request and data['fingerprint'] == stamp and
                data['passed'] == request['expected'] and len(data['logs']) == len(data['passed']) and
                data['proof'] == proof(root, folder, data['logs'])):
            return folder, data
    except (OSError, ValueError, KeyError, TypeError):
        pass  # Missing/corrupt evidence is a cache miss, never a PASS.
    return None
