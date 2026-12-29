"""Black-box regression for the offline locator. Only temporary inputs and caches are changed."""
import hashlib
import json
import os
from pathlib import Path
import re
import shutil
import struct
import subprocess
from tempfile import TemporaryDirectory, TemporaryFile

ROOT = Path(__file__).resolve().parents[1]
TOOL = ROOT / 'tools/Locate/bin/Debug/net10.0/Locate.dll'


def pack(directory, name, title, duplicate=False):
    """Only three tiny local tables; no Workshop data or DLLs needed."""
    directory.mkdir(exist_ok=True, parents=True)
    (directory / (name + '.json')).write_text('{"version":"fixture-1"}', encoding='utf8')
    contents, entries = bytearray(), bytearray()
    for kind in ('cards', 'powers', 'relics'):
        path = f'{name}/localization/zhs/{kind}.json'.encode()
        key = f'BASE_{kind.upper()[:-1]}_EXAMPLE.title'
        data = json.dumps({key: title if kind == 'cards' else kind}).encode()
        if duplicate and kind == 'cards':
            data = data[:-1] + b',' + data[1:]
        entries += struct.pack('<I', len(path)) + path
        entries += struct.pack('<QQ16sI', len(contents), len(data), hashlib.md5(data).digest(), 0)
        contents += data
    head = struct.pack('<4s5I2Q', b'GDPC', 3, 4, 5, 1, 2, 112, 112 + len(contents))
    (directory / (name + '.pck')).write_bytes(head.ljust(112, b'\0') + contents + struct.pack('<I', 3) + entries)


def check(root):
    workshop = root / 'workshop'
    cache = root / 'obj/locate/index.bin'
    for file in ['GZR_KZB.csproj', '逐卡校勘.md', 'docs/蛊虫原著对照.md', 'docs/项目经验.md']:
        (root / file).parent.mkdir(exist_ok=True, parents=True)
        shutil.copyfile(ROOT / file, root / file)
    for folder in ('src', 'localization'):
        shutil.copytree(ROOT / folder, root / folder)

    def run(*query, code=0):
        with TemporaryFile() as stream:
            result = subprocess.run(['dotnet', TOOL, *query, '--root', root, '--workshop', workshop, '--stats'],
                                    stdout=stream, stderr=subprocess.STDOUT, timeout=25)
            stream.seek(0)
            text = stream.read().decode('utf8')
        assert result.returncode == code and len(text.splitlines()) <= 20, (query, result.returncode, text)
        return text

    output = run('find', '吃苦', '--no-write')
    assert not cache.exists() and 'Nourishment.Strike' in output and 'feast' in output, output
    summary = run('check')
    for kind, table in [('card', 'cards'), ('relic', 'relics'), ('power', 'powers')]:
        labels = json.loads((root / f'localization/zhs/{table}.json').read_text('utf-8-sig'))
        count = sum(key.endswith('.title') for key in labels)
        assert f'{kind} {count}/{count}/' in summary, summary
    before = cache.stat().st_mtime_ns
    output = run('balance', '吃苦')
    assert '源码解析=0' in output and '同费同类' in output and '吞食天地' in output, output
    assert '继承标签 MetalGu' in run('find', '金针蛊')
    assert '开局基础牌 奴道' in run('find', '留活口')
    assert '开局基础牌 运道' in run('find', '投签')
    assert '每段伤害7' in run('balance', '贯拳') and 'openplay' in run('find', '贯拳')
    assert '合炼杀招 光道' in run('find', '七杀虹光')
    assert '仅旧档' in run('find', '杀气蛊') and '常规牌 智道' in run('find', '杀心蛊')
    assert '炼蛊诅咒' in run('find', '废蛊材') and '选择预览' in run('find', '推演杀招')
    assert '扩展没有此标签' in run('find', '杀道') and '升炼专属 智道/炼道' in run('find', '断念刃蛊')
    assert 'PiercingHit src/Shazhao/ExtensionShaZhaoCardBase.cs:' in run('find', '春剪')
    assert 'MainDaoResonanceSystem.cs:' in run('find', '共鸣')
    enslavement = run('find', '奴道')
    assert '驭狼蛊' in enslavement and '狼魂蛊' in enslavement, enslavement
    assert 'BenMingGuBridge.cs:' in run('find', '奴隶蛊') and 'GuardVitalRewards' in run('find', '反复出现本命蛊')
    assert '魂蛊' in run('find', '魂道') and '魂道/奴道' in run('find', '狼魂蛊')
    assert '常规牌16' in run('find', '魂道') and '衍生9' in run('find', '魂道')
    assert '衍生 魂道' in run('find', '阎帝·号令')
    human = run('find', '人道')
    assert '常规牌9' in human and '合炼杀招4' in human and '开局基础牌4' in human, human
    assert '常规牌 人道' in run('find', '赤铁舍利蛊') and '常规牌 杂项蛊' in run('find', '白玉蛊')
    assert '常规牌5' in run('find', '蛊虫组') and '升炼专属 人道/炼道' in run('find', '彩茧蛊')
    bone = run('find', '骨道')
    assert '常规牌5' in bone and '衍生1' in bone and '衍生 骨道' in run('find', '碎骨反击'), bone
    assert '衍生 偷道' in run('find', '窃招·还击')
    refining = run('find', '炼道')
    assert '常规牌20' in refining and '升炼专属21' in refining and '合炼杀招7' in refining, refining
    assert '升炼专属 魂道/炼道' in run('find', '冥灯蛊')
    assert '升炼专属' in run('find', '万我仙蛊') and 'refinepaths' in run('find', '铁脊蛊')
    assert '衍生' in run('find', '阎罗子·归袍') and '合炼杀招' in run('find', '落魄印')
    assert '吞食天地' in run('find', 'Nourishment.Strike')
    assert '边界项' in run('canon', '吃苦')
    assert '食道底蕴' in run('canon', '食道')
    assert '关联线索（非标签）' in run('canon', '食道', '--page', '2')
    assert '命中多个' in run('find', '冬裘')
    assert '合炼杀招' in run('find', 'GZR_KZB_CARD_DONG_QIU')
    assert '未命中' in run('find', '不存在的测试名称')
    assert '测试' in run('find', 'ChiKu') and cache.stat().st_mtime_ns == before

    # Uncommitted edits, including changes invisible to a check based solely on HEAD.
    source = root / 'src/Cards/EarthPaths.cs'
    def number(s):
        return int(re.search(r'EarthPaths\.cs:(\d+)-', s)[1])
    source.write_text('\n' + source.read_text('utf-8-sig'), encoding='utf8')
    moved = run('find', '吃苦')
    assert '源码解析=1' in moved and number(moved) == number(output) + 1, moved
    renamed = source.with_name('Renamed.cs')
    source.rename(renamed)
    renamed_result = run('find', '吃苦')
    assert 'Renamed.cs:' in renamed_result and 'EarthPaths.cs:' not in renamed_result
    renamed.rename(source)
    extra = root / 'src/Extra.cs'
    extra.write_text('internal static class Ephemeral {}', encoding='utf8')
    assert 'Extra.cs:' in run('find', 'Ephemeral')
    extra.unlink()
    assert '未命中' in run('find', 'Ephemeral')
    old = source.stat()
    source.write_bytes(source.read_bytes().replace(b'DamageVar(11,', b'DamageVar(13,'))
    os.utime(source, ns=(old.st_atime_ns, old.st_mtime_ns))
    assert 'DamageVar(13,' in run('balance', '吃苦', '--refresh')
    cache.write_bytes(b'broken cache')
    assert '缓存不可用' in run('check')
    labels = root / 'localization/zhs/cards.json'
    saved = labels.read_bytes()
    labels.write_text(labels.read_text('utf-8-sig').replace('{', '{"GZR_KZB_CARD_CHI_KU.title":"dup",', 1), encoding='utf8')
    assert '重复键' in run('check', code=2)
    labels.write_bytes(saved)

    original, kai = workshop / '3781723792', workshop / '3841944180'
    pack(original, 'GuZhenRen', '吃苦')
    assert '未核实' in run('clash', code=2)
    pack(kai, 'MyGuZhenRen', '鸿运齐天蛊')
    pairs = run('clash')
    assert '同名｜吃苦' in pairs and '同名｜鸿运齐天蛊' in pairs, pairs
    assert '本体包重读=0' in run('clash')
    pack(kai, 'MyGuZhenRen', '金针')
    changed = run('clash')
    assert '本体包重读=1' in changed and '近名｜金针蛊' in changed and '鸿运齐天蛊' not in changed, changed
    pack(kai, 'MyGuZhenRen', '金针', duplicate=True)
    assert '覆盖不完整' in run('clash', '--refresh', code=2)
    (kai / 'MyGuZhenRen.pck').write_bytes(b'unknown')
    failed = run('clash', code=2)
    assert '未核实' in failed and '同名｜吃苦' in failed and '近名｜金针蛊' not in failed, failed
    print('PASS: location, tags, lore, shared effects, cache reuse/invalidation, partial coverage, dual pack fixtures')


if __name__ == '__main__':
    if not TOOL.exists():
        raise SystemExit('Build the tool first: dotnet build tools/Locate')
    with TemporaryDirectory(prefix='gzr-locate-') as temp:
        check(Path(temp).resolve())
