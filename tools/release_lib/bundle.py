"""Assemble only tracked mod resources and the three verified Release assemblies."""
import hashlib
import re
import struct
import sys
from pathlib import Path
from zipfile import ZipFile, ZIP_DEFLATED

from .common import MOD, ROOT, current_version, game, git, local_dir, plain, project, read_json, require, run, save_once

PARENTS = ('GuZhenRen', 'MyGuZhenRen')
MANIFESTS = [f'{MOD}.json', *(f'compat/{MOD}.{p}.json' for p in PARENTS)]
# CardSmokeCheck/LineageSmokeCheck are the normal on-demand registration checks.
BLOCKED = (b'CombatSmokeCheck', b'BalanceSmokeCheck', b'ComfortSmokeCheck', b'AssemblyLoadContext',
           b'LoadFromAssemblyPath', b'NativeLibrary', b'DynamicMethod', b'godotsharp_game_main_init',
           b'SetRestartOnExit', b'ParentPickerCheck')  # Local-only desktop build and offline test harness.


def check_versions():
    version = current_version()
    source = (ROOT / 'src/Core/Entry.cs').read_text('utf-8-sig')
    require(project().findtext('.//Version') == version and
            re.findall(r'public const string Version\s*=\s*"([^"]+)"', source) == [version],
            '入口源码、工程版本和主清单不一致。')
    for name in MANIFESTS:
        meta = read_json(ROOT / name)
        require(meta['id'] == Path(name).stem and meta['version'] == version and meta['has_dll'] is True,
                f'组件标识或版本不一致：{name}')
        deps = {d['id']: d['min_version'] for d in meta['dependencies']}
        expected = {MOD, Path(name).stem.split('.')[-1]} if name.startswith('compat/') else {'STS2-RitsuLib'}
        require(set(deps) == expected and len(deps) == len(meta['dependencies']) and deps.get(MOD, version) == version,
                f'组件依赖不正确：{name}')
    return version


def files(folder):
    result = {}
    for p in plain(folder).rglob('*'):
        if plain(p).is_file():
            result[p.relative_to(folder).as_posix()] = p
    return result


def sources():
    names = {Path(m).with_suffix('.dll').as_posix() for m in MANIFESTS}
    tracked = set(git('ls-files', '-z', '--', 'assets', 'localization').decode().strip('\0').split('\0'))
    for path in tracked:
        require(path.endswith('/.gitkeep') or (path.startswith('assets/images/') and path.endswith('.png')) or
                (path.startswith('localization/') and path.endswith('.json')), f'未确认的资源类型：{path}')
    table = {n: ROOT / 'bin/Release' / n for n in names}
    table.update({n: ROOT / n for n in [*MANIFESTS, *tracked] if not n.endswith('/.gitkeep')})
    return table


def fingerprint(table):
    # Match Mega Crit ContentKey.cs: sorted UTF-8 paths and big-endian 64-bit lengths.
    h = hashlib.sha256()
    total = 0
    for name, p in sorted(table.items(), key=lambda v: v[0].encode('utf-8')):
        key = name.encode('utf-8')
        data = plain(p).read_bytes()
        h.update(struct.pack('>Q', len(key)) + key + struct.pack('>Q', len(data)) + hashlib.sha256(data).digest())
        total += len(data)
    return {'key': h.hexdigest(), 'bytes': total, 'files': len(table)}


def location(info):
    require(re.fullmatch('[0-9a-f]{64}', info['key']), '包指纹错误。')
    directory = local_dir('packages', info['key'])
    return directory / 'content', directory / f'GZR_KZB-{info["version"]}.zip'


def check_package(info, *, offline=False):
    require(check_versions() == info['version'], '当前版本和计划不一致。')
    stage, archive = location(info)
    actual = files(stage)
    src = sources()
    require(actual.keys() == src.keys() and dict(fingerprint(actual), version=info['version']) == info,
            '发布目录缺件、有多余文件或内容已变更。')
    deployed = game() / 'mods' / MOD
    mismatches = []
    with ZipFile(plain(archive)) as z:
        require(sorted(z.namelist()) == sorted(f'{MOD}/{n}' for n in src), 'ZIP 文件清单不一致。')
        for name, path in src.items():
            data = plain(path).read_bytes()
            require(data == actual[name].read_bytes() == z.read(f'{MOD}/{name}'), f'包与正式输出不一致：{name}')
            if not (deployed / name).is_file() or plain(deployed / name).read_bytes() != data:
                mismatches.append(name)
            if name.endswith('.dll'):
                require(data.startswith(b'MZ') and not any(token in data for token in BLOCKED),
                        f'非正式 DLL 或含测试、动态加载标识：{name}')
    if mismatches:
        message = f'本机部署有 {len(mismatches)} 个文件与候选包不同（如 {mismatches[0]}）。'
        require(offline, message + '不可发布。请先存档，再构建部署并验收正式版。')
        print('注意：' + message + '只保留离线候选包，不可直接发布。')
    else:
        print('与本机部署逐文件一致。')
    return stage


def prepare(*, offline=False):
    version = check_versions()
    print(f'本地：构建 v{version}，不改游戏目录。', flush=True)
    run(['dotnet', 'build', f'{MOD}.csproj', '-c', 'Release', '--no-restore', '-p:SkipModDeploy=true', '-v:q'], timeout=120)
    src = sources()
    info = dict(fingerprint(src), version=version)
    stage, archive = location(info)
    plain(stage).mkdir(exist_ok=True)
    for name, path in src.items():
        p = stage
        for part in Path(name).parts[:-1]:
            p = plain(p / part)
            p.mkdir(exist_ok=True)
        save_once(p / Path(name).name, path.read_bytes())
    if not plain(archive).exists():
        with ZipFile(archive, 'x', compression=ZIP_DEFLATED, compresslevel=3) as z:
            for name in sorted(src):
                z.write(stage / name, f'{MOD}/{name}')
    check_package(info, offline=offline)
    for task in ('verify_year_beast', 'verify_lineages', 'verify_paths'):
        run([sys.executable, '-X', 'utf8', '-B', f'tools/{task}.py', '--deployed', str(stage)], timeout=90)
    print(f'候选包：{info["files"]} 个文件，{info["bytes"]} 字节；已核对 ZIP、组件和资源。\n{archive}')
    return info
