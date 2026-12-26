"""Summarize one check_compat invocation, never inputs discovered by scanning obj/."""
from pathlib import Path
import re
import stat


_LOG = re.compile(r'compat-([0-9a-f]{10})-((?:My)?GuZhenRen|both|none)-([a-z][a-z0-9-]*)\.log')
_LOAD = {'only', 'extension-first', 'parent-first'}
_ANSI = re.compile(r'\x1b\[[0-?]*[ -/]*[@-~]')
_NOISE = re.compile(r'sentry|csharp_interop_is_main_thread|leaked at exit|still in use at exit', re.I)
_ERROR = re.compile(r'\b(?:error|fail(?:ed)?|timeout|\w+Exception|AssertionError)\b|'
                    r'^(?:Wrong |Unsafe |Missing |Close Slay|Test path already)|错误|失败|超时', re.I)


def _events(lines, expected, root):
    paths, starts, markers, invalid = {}, set(), set(), set()
    run = issue = ''
    for line in lines:
        marker = line.startswith('GZR_TEST_PASS')
        if marker:
            parts = line.split('|')
            if len(parts) != 4 or parts[0] != 'GZR_TEST_PASS':
                issue = issue or '成功标记格式错误'
                continue
            _, parent, group, raw = parts
        elif line.endswith('.log') and 'compat-' in line and Path(line).is_absolute():
            raw = line  # Announced before launch, even if the game later fails.
        else:
            continue

        path = Path(raw)
        match = _LOG.fullmatch(path.name)
        if not match or path.parent != root or str(path) != raw:
            issue = issue or '日志路径或文件名不符合本次测试约定'
            continue
        token, owner, name = match.groups()
        key = f'{owner}/{name}'
        if key not in expected or (marker and key != f'{parent}/{group}'):
            issue = issue or f'意外场景或标记与日志不符：{key}'
            continue
        run = run or token
        if token != run:
            issue = issue or f'混入其他轮次日志：{path.name}'
            invalid.add(key)
            continue
        seen = markers if marker else starts
        if key in seen or (not marker and key in markers):
            issue = issue or f'重复场景或成功标记：{key}'
            invalid.add(key)
        seen.add(key)
        paths[key] = path
    return paths, markers - invalid, run, issue


def _evidence(path, key, run, output_error):
    """Return a contradiction, and a diagnostic hint usable only on failure."""
    problem = hint = progress = ''
    passes = 0
    parent, group = key.split('/')
    with path.open(encoding='utf-8-sig', errors='replace') as stream:
        for n, raw in enumerate(stream, 1):
            line = raw.strip()
            if '[CombatCheck] FAIL' in line:
                if line.endswith(('FAIL', 'FAIL:')):
                    line += ' ' + next(stream, '').strip()
                return f'{path.name}:{n}: {line}', ''
            if line.startswith('[CombatCheck]'):
                passes += line == '[CombatCheck] PASS'
                progress = f'{path.name}:{n}: {line}'
            elif 'Found release_info.json at:' in line:
                stage = re.search(r'[/\\]compat-([0-9a-f]{10})[/\\]release_info\.json', line)
                if stage and stage[1] != run:
                    return f'{path.name}:{n}: 日志内容来自其他轮次', ''
            elif '[GZR_KZB] Selected ' in line and f'Selected {parent} ' not in line:
                problem = problem or f'{path.name}:{n}: 本体不符：{line}'
            elif ('[ERROR]' in line or line.startswith(('ERROR:', 'Unhandled exception'))) and not _NOISE.search(line):
                hint = hint or f'{path.name}:{n}: {line}'
                if 'GZR_KZB' in line:
                    problem = problem or f'{path.name}:{n}: {line}'
    if group not in _LOAD and passes != 1 and not problem:
        problem = hint or output_error or f'{path.name}: 需要唯一的 [CombatCheck] PASS，实际 {passes} 条'
        if progress and not hint:
            problem += f'；最后阶段 {progress}'
    return problem, hint


def _output_error(lines):
    for line in lines:
        line = line.lstrip('| ')
        if _NOISE.search(line) or re.match(r'^(?:\d+\s*\||Exception: .*\.ps1:\d+|at |PASS:|GZR_TEST_PASS)', line):
            continue
        if re.match(r'^0\s*(?:error|个?错误)', line, re.I) or (line.endswith('.log') and Path(line).is_absolute()):
            continue
        if _ERROR.search(line):
            return line
    return ''


def summarize(output: str, returncode: int, expected: list[str], log_dir: Path) -> dict:
    """Require the process, the per-case verifiers and the corresponding logs to agree."""
    lines = [_ANSI.sub('', line).strip() for line in output.lstrip('\ufeff').splitlines()]
    root = log_dir.absolute()
    paths, markers, run, issue = _events(lines, expected, root)
    detail = _output_error(lines)
    passed, logs = [], []
    problem = ''
    if not expected or len(set(expected)) != len(expected):
        issue = '预期场景为空或重复'
    for key, path in paths.items():
        try:
            if root.is_symlink() or root.resolve(strict=True) != root:
                raise ValueError('日志目录不能是链接')
            info = path.lstat()
            if (not stat.S_ISREG(info.st_mode) or info.st_nlink != 1 or
                    getattr(info, 'st_file_attributes', 0) & stat.FILE_ATTRIBUTE_REPARSE_POINT):
                raise ValueError('必须是普通文件且不能是链接')
            if not info.st_size:
                raise ValueError('日志为空')
            failure, hint = _evidence(path, key, run, detail)
            logs.append(str(path))
            if key in markers and not failure:
                passed.append(key)
            else:
                problem = problem or failure or hint
        except (OSError, ValueError) as exc:
            problem = problem or f'{path.name}: {exc}'

    missing = [key for key in expected if key not in passed]
    ok = not (returncode or missing or issue or problem)
    error = ''
    if not ok:
        reason = problem or issue or detail
        if returncode:
            reason = f'退出码 {returncode}' + (f'；{reason}' if reason else '')
        if missing:
            remaining = ', '.join(missing[:4]) + (f' 等 {len(missing)} 项' if len(missing) > 4 else '')
            reason = (reason[:275] + '；' if reason else '') + '未执行或未通过：' + remaining
        error = _ANSI.sub('', reason)[:400]
    return dict(ok=ok, passed=passed, missing=missing, logs=logs, error=error)
