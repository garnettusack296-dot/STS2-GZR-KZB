"""Single owner for the project's build and disposable-game tests."""
import argparse
from collections import Counter
import os
from pathlib import Path
import re
import shutil
import subprocess
import sys
import time
import xml.etree.ElementTree as ET

from . import digest, evidence, matrix

ROOT = Path(__file__).resolve().parents[2]
STORE = ROOT / 'obj/test-runs'
HELP = '''蛊真人扩展包 · 分级测试（在 my-mod 中执行 ./tools/test.ps1）
  不加参数 / -Level L1     编译和静态检查，不启动游戏，不部署
  -Feature 魂道            L2 运行所选功能，可用逗号组合功能或原始组名
  -Level L3               L1 + 双本体全部战斗、实战路线和加载检查，始终实跑
  -Plan                   只看本次分级和覆盖，不构建
  -List                   查看全部功能映射
  -Last                   只读上次实跑摘要，不判断是否仍有效
  -Force                  忽略 L1/L2 可复用结果，强制实跑
  详见 docs/测试说明书.md。L2/L3 请先关闭游戏。'''


def request_for(level, feature):
    level = level or ('L2' if feature is not None else 'L1')
    if level == 'L2':
        if not feature:
            raise ValueError('L2 请指定 -Feature；用 -List 查看功能名。')
        filters = matrix.select(feature)
    else:
        if feature is not None:
            raise ValueError('-Feature 只用于 L2，不能同时指定 L1 或 L3。')
        filters = matrix.ALL_FILTERS if level == 'L3' else ()
    return dict(level=level, filters=list(filters), expected=matrix.expected(level, filters))


def setup(live):
    if not __debug__:
        raise ValueError('请取消 PYTHONOPTIMIZE，不能跳过校验断言。')
    import PIL
    project = ET.parse(ROOT / 'GZR_KZB.csproj').getroot()
    game = Path(project.findtext('.//Sts2Dir', ''))
    workshop = Path(project.findtext('.//WorkshopDir', ''))
    if not game.is_absolute() or not workshop.is_absolute():
        raise ValueError('请先确认工程中的游戏和工坊根目录。')
    shell = shutil.which('powershell.exe') if live else None
    if live and not shell:
        raise ValueError('隔离战斗需要 Windows PowerShell。')
    sdk = subprocess.run(['dotnet', '--version'], cwd=ROOT, stdout=subprocess.PIPE,
                         stderr=subprocess.STDOUT, check=True, timeout=20).stdout.decode().strip()
    options = dict(sdk=sdk, python=sys.version, executable=sys.executable, pillow=PIL.__version__,
                   shell=shell, game=str(game), workshop=str(workshop), live=live)
    return options


def stamp(options, per_file):
    paths = evidence.inputs(ROOT, Path(options['game']), Path(options['workshop']), options['live'])
    return evidence.fingerprint(paths, options, per_file)


# PowerShell 5.1 does not bind a string[] supplied via -File. All paths and group names
# are data in the child environment, never interpolated into the command language.
COMPAT = r"""
$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [Text.UTF8Encoding]::new($false)
$params = @{Game=$env:GZR_TEST_GAME; Workshop=$env:GZR_TEST_WORKSHOP; Python=$env:GZR_TEST_PYTHON; ReportCases=$true}
if ($env:GZR_TEST_LEVEL -eq 'L3') {
    $params['Combat'] = $true
    $params['IncludeRoutes'] = $true
} elseif ($env:GZR_TEST_LEVEL -eq 'L2' -and $env:GZR_TEST_FILTERS) {
    $params['CombatOnly'] = @($env:GZR_TEST_FILTERS -split ',')
} else { throw 'Missing combat filters' }
& .\tools\check_compat.ps1 @params
if (!$?) { exit 1 }
"""


def commands(request, options):
    for script in evidence.STATIC:
        yield script, [sys.executable, '-X', 'utf8', '-B', f'tools/{script}.py'], 90
    if request['level'] == 'L1':
        yield 'build', ['dotnet', 'build', 'GZR_KZB.csproj', '-c', 'Release', '--no-restore', '-v:q',
                        '-p:SkipModDeploy=true', '-p:Sts2Dir=' + options['game'],
                        '-p:WorkshopDir=' + options['workshop']], 150
    else:
        # check_compat builds both parents itself. It owns the timeout per case and cleanup.
        yield 'compat', [options['shell'], '-NoLogo', '-NoProfile', '-NonInteractive', '-Command', COMPAT], None


def run_step(log, name, argv, timeout, env):
    with log.open('ab') as output:
        output.write(f'\n=== {name} ===\n'.encode())
        output.flush()
        start = output.tell()
        result = subprocess.run(argv, cwd=ROOT, env=env, stdin=subprocess.DEVNULL, stdout=output,
                                stderr=subprocess.STDOUT, timeout=timeout)
    with log.open('rb') as f:
        f.seek(start)
        return result.returncode, f.read().decode('utf-8-sig', 'replace')


def execute(request, options, folder, report):
    env = dict(os.environ, PYTHONUTF8='1', PYTHONIOENCODING='utf-8', GZR_TEST_LEVEL=request['level'],
               GZR_TEST_FILTERS=','.join(request['filters']), GZR_TEST_PYTHON=sys.executable,
               GZR_TEST_GAME=options['game'], GZR_TEST_WORKSHOP=options['workshop'])
    env.pop('PYTHONOPTIMIZE', None)
    for name, argv, timeout in commands(request, options):
        report['phase'] = name
        code, output = run_step(folder / 'output.log', name, argv, timeout, env)
        if name == 'compat':
            report.update(digest.summarize(output, code, request['expected'], ROOT / 'obj'))
            if not report['ok']:
                return
        elif code or (name in evidence.STATIC and 'PASS:' not in output):
            lines = [s.strip() for s in output.splitlines() if s.strip()]
            first = next((s for s in lines if re.search(r'\berror\s+\w+\d+|: error |: 错误 ', s, re.I)), None)
            reason = first or ' / '.join(lines[-3:]) or '缺少通过证据'
            report['error'] = f'{name}（退出码 {code}）：{reason[:380]}'
            return
        report['completed'].append(name)
    report['phase'] = '检查正式构建输出'
    for dll in evidence.outputs(ROOT):
        data = evidence.regular(dll).read_bytes()
        if not data.startswith(b'MZ') or b'CombatSmokeCheck' in data:
            raise ValueError(f'{dll.name} 非正式构建或未恢复正式版。')
    report['ok'] = True


def counts(expected, passed=None):
    totals = Counter(x.split('/')[0] for x in expected)
    good = Counter(x.split('/')[0] for x in (passed or []))
    labels = {'GuZhenRen': '原版', 'MyGuZhenRen': 'Kai', 'none': '全关', 'both': '双开'}
    return '，'.join(f'{labels[k]} {good[k]}/{n}' if passed is not None else f'{labels[k]} {n}'
                     for k, n in totals.items())


def show(folder, report, mode):
    req = report['request']
    status = '通过' if report['ok'] else '未通过'
    print(f'{req["level"]} · {mode} · {status} | 实跑用时 {report["seconds"]:.1f} 秒')
    game = '游戏场景：' + counts(req['expected'], report['passed']) if req['expected'] else (
        '双端编译通过，无游戏场景' if 'build' in report['completed'] else '双端编译未通过或未执行')
    print(f'静态检查 {len(set(evidence.STATIC).intersection(report["completed"]))}/{len(evidence.STATIC)}；' + game)
    if not report['ok']:
        print(f'首个问题 [{report["phase"]}]：{report["error"]}\n执行日志：{folder / "output.log"}')
    print(f'摘要：{folder / "summary.json"}')


def run(request, force):
    started = time.monotonic()
    evidence.directory(ROOT / 'obj')
    with evidence.exclusive(STORE):
        options = setup(bool(request['expected']))
        before, after = {}, {}
        initial = stamp(options, before)
        hit = evidence.reusable(ROOT, STORE, request, initial, force)
        if hit:
            show(*hit, '复用上次通过记录，本次未重跑')
            return 0
        folder = evidence.begin(STORE, request['level'])
        report = dict(request=request, fingerprint=initial, options=options, ok=False, completed=[],
                      logs=[], passed=[], missing=request['expected'], error='', phase='启动')
        print(f'实跑 {request["level"]}：{len(request["expected"])} 个游戏场景。日志：{folder / "output.log"}', flush=True)
        try:
            execute(request, options, folder, report)
            if report['ok']:
                report['phase'] = '核对输入与日志'
                if stamp(options, after) != initial:
                    changed = sorted(str(p) for p in before.keys() | after.keys() if before.get(p) != after.get(p))
                    raise ValueError('执行期间输入变化，本次结果作废。待改动完成后再测：' + '、'.join(changed[:3]))
                report['proof'] = evidence.proof(ROOT, folder, report['logs'])
                report['phase'] = '完成'
        except (OSError, ValueError, subprocess.SubprocessError) as e:
            report.update(ok=False, error=str(e)[:400])
        report['seconds'] = round(time.monotonic() - started, 2)
        evidence.finish(STORE, folder, report)
        show(folder, report, '本次实跑')
        return 0 if report['ok'] else 1


def main(argv):
    parser = argparse.ArgumentParser(description=HELP, formatter_class=argparse.RawDescriptionHelpFormatter,
                                     allow_abbrev=False)
    parser.add_argument('--level', choices=['L1', 'L2', 'L3'])
    parser.add_argument('--feature')
    parser.add_argument('--force', action='store_true')
    action = parser.add_mutually_exclusive_group()
    for flag in ('list', 'last', 'plan'):
        action.add_argument('--' + flag, action='store_true')
    args = parser.parse_args(argv)
    if args.list or args.last:
        if args.level or args.feature is not None or args.force:
            raise ValueError('-List 和 -Last 请分别单独使用。')
        if args.list:
            for title, groups in matrix.FEATURES.items():
                print(title + '：' + ', '.join(groups))
            print('也可直接指定组名（all 不是 L3）：' + ', '.join(matrix.ALL_FILTERS))
        else:
            show(*evidence.latest(STORE), '历史记录，未核对当前输入')
        return 0
    request = request_for(args.level, args.feature)
    if args.plan:
        print(request['level'] + ' 预览，不执行。静态检查 + 双端编译。')
        if request['filters']:
            print('组：' + ', '.join(request['filters']))
            print(f'{len(request["expected"])} 个游戏场景：' + counts(request['expected']))
        return 0
    return run(request, args.force)


if __name__ == '__main__':
    try:
        sys.exit(main(sys.argv[1:]))
    except (KeyError, TypeError, ValueError, RuntimeError, OSError, ET.ParseError, ImportError, subprocess.SubprocessError) as e:
        print(f'未执行或未完成：{str(e)[:400]}', file=sys.stderr)
        sys.exit(2)
