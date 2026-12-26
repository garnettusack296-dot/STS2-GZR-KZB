"""只读核对版本；可选逐字节对照本地部署、复核双端 L2 实跑记录。"""
import argparse
from contextlib import redirect_stdout
from pathlib import Path
import re
from subprocess import SubprocessError
import sys
from xml.etree.ElementTree import ParseError

sys.dont_write_bytecode = True
from release_lib.bundle import MANIFESTS, PARENTS, check_versions
from release_lib.common import MOD, ROOT, Stop, plain, read_json, require
from test_lib import digest, evidence, matrix, runner
import verify_parent


def versions():
    version = check_versions()
    intro = (ROOT / 'README.md').read_text('utf-8-sig').partition('\n## ')[0]
    require(re.findall(r'当前版本[：:]\s*\*\*v([^*\s]+)\*\*', intro) == [version],
            f'README 顶部当前版本应为 v{version}')
    # The L2 runner uses --no-restore. Detect a stale build snapshot before spending time
    # on a run that the next regular Release build would invalidate.
    assets = ROOT / 'obj/project.assets.json'
    require(assets.is_file() and read_json(assets)['project']['version'] == version,
            '构建依赖清单缺失或版本不匹配；运行 dotnet restore GZR_KZB.csproj 后再开测')
    return f'v{version} 版本 6/6、构建清单一致'


def deployed(folder):
    # 与 DeployMod 一致，包括尚未提交的资源；不枚举部署目录。
    folder = folder.absolute()
    require(folder.name == MOD and folder.resolve(strict=True) == folder, f'请指定实际的 {MOD} 目录')
    files = {Path(name): ROOT / name for name in MANIFESTS}
    for dll in evidence.outputs(ROOT):
        files[dll.relative_to(ROOT / 'bin/Release')] = dll
    for path in evidence.tree(ROOT / 'assets'):
        if path.name != '.gitkeep':
            files[path.relative_to(ROOT)] = path
    for path in evidence.tree(ROOT / 'localization'):
        if path.suffix.lower() == '.json':
            files[path.relative_to(ROOT)] = path
    for name, source in files.items():
        target = folder / name
        require(target.resolve(strict=True) == target, f'部署路径含链接：{name}')
        require(plain(source).read_bytes() == target.read_bytes(), f'部署内容不同：{name}')
    return f'部署 {len(files)} 个文件逐字节一致'


def summary(path, feature=None):
    require(__debug__, '复核日志不能使用 Python -O，请启用断言')
    path = path.absolute()
    require(path.name == 'summary.json' and path.parent.parent == ROOT / 'obj/test-runs'
            and path.resolve(strict=True) == path, '请指定 obj/test-runs/<轮次>/summary.json')
    data = read_json(path)
    req = data['request']
    require(req['level'] == 'L2', '仅支持双端 L2 战斗场景')
    require(data['ok'] is True and not data['missing'] and not data['error'], '摘要未通过')
    require(data['completed'] == [*evidence.STATIC, 'compat'], '静态校验或战斗阶段不完整')
    if feature:
        require(req == runner.request_for('L2', feature), '最近一次实跑不是该专项，拒绝用其他场景替代')
        require(data['fingerprint'] == runner.stamp(runner.setup(True), None), '实跑后测试输入或环境已发生变化')
    groups = req['filters']
    require(isinstance(groups, list) and set(groups) <= set(matrix.ALL_FILTERS), '未知战斗组')
    expected = matrix.expected('L2', groups)
    require({key.split('/')[0] for key in expected} == set(PARENTS)
            and expected == req['expected'] == data['passed'], '双端预期与通过场景不符')

    # 复用实跑解析器，逐个核验同轮回执与日志中的唯一 [CombatCheck] PASS。
    output = plain(path.with_name('output.log')).read_text('utf-8-sig', errors='replace')
    actual = digest.summarize(output, 0, expected, ROOT / 'obj')
    require(actual['ok'], actual['error'])
    require(actual['logs'] == data['logs'] and actual['passed'] == expected, '摘要与实跑日志不一致')
    for key, log in zip(expected, actual['logs'], strict=True):
        try:
            with redirect_stdout(None):
                verify_parent.check(Path(log).read_text('utf-8-sig', errors='replace'), key.split('/')[0])
        except AssertionError as exc:
            raise Stop(f'{key} 注册核对失败：{exc}') from exc
    require(data['proof'] == evidence.proof(ROOT, path.parent, actual['logs']), '实跑后日志或 Release DLL 已改变')
    return f'{path.parent.name} 静态 {len(evidence.STATIC)}/{len(evidence.STATIC)}、双端注册及战斗 {len(expected)}/{len(expected)}，实跑 {data["seconds"]:.1f} 秒'


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--deployed', type=Path, help='部署的 GZR_KZB 目录')
    selector = parser.add_mutually_exclusive_group()
    selector.add_argument('--summary', type=Path, help='复核指定的双端 L2 历史记录，不对照当前测试输入')
    selector.add_argument('--feature', help='验收最新一次匹配的 L2 专项，同时核对当前工程和游戏输入')
    args = parser.parse_args()
    try:
        results = [versions()]
        if args.deployed:
            results.append(deployed(args.deployed))
        if args.summary:
            results.append(summary(args.summary))
        if args.feature is not None:
            require(args.feature.strip(), '专项名称不能为空')
            folder, _ = evidence.latest(runner.STORE)
            results.append(summary(folder / 'summary.json', args.feature))
        print('PASS:', '；'.join(results))
    except (Stop, OSError, ParseError, ValueError, KeyError, TypeError, ImportError, SubprocessError) as exc:
        sys.exit(f'FAIL: {exc}')
