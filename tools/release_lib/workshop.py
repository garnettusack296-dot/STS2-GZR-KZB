"""Preserve the live description; never infer approval from a successful upload."""
import json
import os
import re
import urllib.error
import urllib.request
from collections import deque
from datetime import datetime

from . import bundle
from .common import APP, ITEM, LIB, MOD, ROOT, STORE, Stop, digest, encode, local_dir, plain, read_json, require, save_once, version_tuple

FEEDBACK = 'https://docs.qq.com/smartsheet/form/CxqOzufEpqcL%2Ft00i2h%2Fv2JgCS'
HEADLINE = re.compile(r'\A\[h1\][^\n]+\[/h1\]\nv(?P<version>\d+\.\d+\.\d+)(?:｜[^\n]*)?\n\n')
CATALOG = '[h1]蛊真人扩展包[/h1]\n'


def index_catalog(plan, details):
    """Bind the exact Steam readback to a verified upload, not to the working tree version."""
    info = plan['package']
    version = info['version']
    version_tuple(version)
    folder = STORE / 'steam' / version
    token = digest(plan)
    require(details['id'] == ITEM and details['deps'] == [LIB] and details['bytes'] == info['bytes'] and
            details['preview'] == plan['workshop']['before']['preview'] and
            details['description'].startswith(CATALOG) and
            (folder / 'verified.txt').read_text().strip() == token and
            read_json(folder / 'submitted.json') == {'plan': token, 'item': ITEM, 'key': info['key']},
            '清单快照与已验证的上传记录不符。')
    save_once(local_dir('live') / (digest(details) + '.json'), encode({'version': version, 'plan': token}))


def live_version(details):
    m = HEADLINE.match(details['description'])
    if m:
        return m['version']
    # Includes the full text, update time, size, file/preview handles and dependencies.
    snapshot = plain(STORE / 'live' / (digest(details) + '.json'))
    require(details['description'].startswith(CATALOG) and snapshot.is_file(),
            '线上清单没有匹配的已验证快照，无法确定版本，停止发布。')
    record = read_json(snapshot)
    version, token = record['version'], record['plan']
    version_tuple(version)
    require(re.fullmatch('[0-9a-f]{64}', token), '清单回执计划号无效。')
    plan = read_json(STORE / 'plans' / token[:16] / 'plan.json')
    require(digest(plan) == token and plan['package']['version'] == version and
            plan['package']['bytes'] == details['bytes'] and review_key(version) == plan['package']['key'] and
            (STORE / 'steam' / version / 'verified.txt').read_text().strip() == token,
            '清单与历史上传凭证不符，停止发布。')
    return version


def make_text(before, version, title, notes):
    title, notes = title.strip(), notes.strip().replace('\r\n', '\n')
    require(title and not re.search(r'[\[\]\x00-\x1f]', title) and len(title) <= 80,
            '标题只填一行纯文本，最多 80 字。')
    require(not re.search(r'[\[\]\x00-\x09\x0b-\x1f]', notes), '更新说明请用纯文本，可以换行，不填工坊标签。')
    old = before['description']
    require(version_tuple(version) > version_tuple(live_version(before)), '工坊同版或更新，不会重复上传。')
    note = f'{title}\n\nv{version}' + (f'\n{notes}' if notes else '')
    if headline := HEADLINE.match(old):
        # Preserve pre-catalog plans for Verify and Status.
        body = old[headline.end():]
        require(body.startswith('[b]安装：'), '未找到安装说明开头，停止以免覆盖其他内容。')
        summary = '｜' + notes.splitlines()[0] if notes else ''
        description = f'[h1]{title}[/h1]\nv{version}{summary}\n\n{body}'
    else:
        body = description = old
        require(all(part in body for part in ('[h2]扩展内容[/h2]', '[h2]安装说明[/h2]', '[h2]反馈与鸣谢[/h2]',
                                              '龙公战斗立绘原画：B 站 @新邻星')), '清单或原画署名不完整，停止发布。')
    for link in [FEEDBACK, *(f'https://steamcommunity.com/sharedfiles/filedetails/?id={i}'
                             for i in (LIB, 3781723792, 3841944180))]:
        require(link in body and description.count(link) == old.count(link), '反馈或依赖链接缺失/变化，停止发布。')
    require(len(description.encode()) < 7999 and len(note.encode()) < 7999, '简介或更新说明超过 UTF-8 字节限制。')
    return {'before': before, 'description': description, 'note': note}


def receipt(version):
    version_tuple(version)
    return local_dir('steam', version)


def ensure_fresh(version):
    folder = receipt(version)
    require(not any((folder / name).exists() for name in ('attempt.json', 'retry.json', 'submitted.json', 'uploaded_content.txt')),
            f'v{version} 已有尝试或回执，只能 Verify / Status，勿重传。')


def confirm(plan, current):
    data, info = plan['workshop'], plan['package']
    folder = receipt(info['version'])
    require((folder / 'submitted.json').is_file(),
            '没有确认成功的 Steam 回执。若曾中断，请对照线上改动说明人工核查，不自动重传。')
    require(read_json(folder / 'submitted.json') == {'plan': digest(plan), 'item': ITEM, 'key': info['key']},
            '本地 Steam 成功回执与计划不符。')
    require(current['id'] == ITEM and current['deps'] == [LIB] and current['bytes'] == info['bytes'] and
            current['description'] == data['description'] and current['preview'] == data['before']['preview'] and
            current != data['before'],
            '工坊回执已保存，但线上信息未完全匹配。稍后只做 Verify，勿重传。')
    save_once(folder / 'mod_id.txt', f'{ITEM}\n')
    save_once(folder / 'uploaded_content.txt', info['key'] + '\n')
    save_once(folder / 'verified.txt', digest(plan) + '\n')
    if current['description'].startswith(CATALOG) and not HEADLINE.match(current['description']):
        index_catalog(plan, current)
    print(f'工坊已回读：{ITEM}，v{info["version"]}，{info["bytes"]} 字节，完整简介、封面标识和依赖一致。')


def manifest_failure(folder, record):
    """No success, timeout or ambiguous log is permission to resubmit."""
    attempt = plain(folder / 'attempt.json')
    require(attempt.is_file() and read_json(attempt) == record, '没有匹配原计划和原包的首次尝试。')
    require(not any(plain(folder / n).exists() for n in ('retry.json', 'submitted.json', 'mod_id.txt',
                                                        'uploaded_content.txt', 'verified.txt')),
            '已有重试或成功记录，勿重传。')
    log = plain(bundle.game().parent.parent.parent / 'logs' / 'workshop_log.txt')
    with log.open(encoding='utf-8-sig', errors='replace') as stream:
        pair = deque((line.rstrip() for line in stream if f'[AppID {APP}] Upload ' in line and
                      f'workshop item {ITEM} ' in line), maxlen=2)
    require(len(pair) == 2, '未找到 Steam 最近一次上传的完整起止记录。')
    prefix = rf'\[([0-9-]+ [0-9:]+)\] \[AppID {APP}\] Upload '
    start = re.fullmatch(prefix + rf'starting for workshop item {ITEM} by AppID {APP}', pair[0])
    failed = re.fullmatch(prefix + rf'workshop item {ITEM} failed \(Failed to download manifest '
                          rf'"[^"\s]+/depot/{APP}/manifest/(\d+)/[^"\s]+" \(request failed\)\)', pair[1])
    require(start and failed, '日志没有明确证明最近一次下载旧清单失败，勿重传。')
    when = datetime.fromisoformat(start[1]).timestamp()
    require(abs(when - attempt.stat().st_mtime) <= 5 and 0 <= datetime.fromisoformat(failed[1]).timestamp() - when <= 600,
            'Steam 日志与首次尝试时间不匹配，勿重传。')
    return dict(record, started=start[1], failed=failed[1], manifest=failed[2])


def submit(plan, sdk, stage, *, retry_manifest=False):
    data, info = plan['workshop'], plan['package']
    folder = receipt(info['version'])
    record = {'plan': digest(plan), 'item': ITEM, 'key': info['key']}
    if retry_manifest:
        manifest_failure(folder, record)
    else:
        ensure_fresh(info['version'])
    require(sdk.inspect() == data['before'], '线上物品或简介发生变化，停止。请重新预检。')

    def mark():
        # Atomic even across two simultaneous Publish processes, and never auto-cleared on timeout.
        marker = 'retry.json' if retry_manifest else 'attempt.json'
        evidence = manifest_failure(folder, record) if retry_manifest else record
        try:
            with plain(folder / marker).open('xb') as f:
                f.write(encode(evidence))
                f.flush()
                os.fsync(f.fileno())
        except FileExistsError as exc:
            raise Stop('已有提交尝试，不再上传。') from exc

    print('工坊：仅更新原条目，等待 Steam 回执。', flush=True)
    sdk.submit(stage, data['description'], data['note'], mark)
    save_once(folder / 'submitted.json', encode(record))
    save_once(folder / 'mod_id.txt', f'{ITEM}\n')
    save_once(folder / 'uploaded_content.txt', info['key'] + '\n')
    print('Steam 已接收，正在回读。这不代表已通过审核。', flush=True)
    confirm(plan, sdk.inspect())


def review_key(version):
    version_tuple(version)
    folder = STORE / 'steam' / version
    if (folder / 'submitted.json').is_file():
        record = read_json(folder / 'submitted.json')
        require(record['item'] == ITEM, '回执物品不符。')
        expected = record['key']
    else:
        require(not (folder / 'attempt.json').exists(), '该版本曾尝试提交，尚无成功回执；先核对工坊。')
        # Older workspaces encoded 0.10.0 as 0100. Check the manifest to disambiguate.
        suffix = version.replace('.', '')
        folder = ROOT / 'obj' / ('steam' + suffix)
        manifest = ROOT / 'obj' / ('workshop' + suffix) / 'GZR_KZB.json'
        require((folder / 'submitted.txt').is_file() and manifest.is_file() and read_json(manifest)['version'] == version,
                f'没有 v{version} 的有效上传回执，不猜测、不重传。')
        expected = (folder / 'submitted.txt').read_text().strip()
    key = (folder / 'uploaded_content.txt').read_text().strip()
    require((folder / 'mod_id.txt').read_text().strip() == str(ITEM) and key == expected and
            re.fullmatch('[0-9a-f]{64}', key), '物品编号或指纹与成功回执不符。')
    return key


def verify_version(version, current):
    """Compare the archived upload, not a rebuild whose dependencies/commit may have changed."""
    key = review_key(version)
    record = STORE / 'steam' / version / 'submitted.json'
    if record.exists():
        plan_id = read_json(record)['plan']
        require(re.fullmatch('[0-9a-f]{64}', plan_id), '回执计划号无效。')
        plan = read_json(STORE / 'plans' / plan_id[:16] / 'plan.json')
        require(digest(plan) == plan_id and plan['package']['key'] == key and plan['package']['version'] == version,
                '回执对应的原计划已变更。')
        folder = STORE / 'packages' / key / 'content'
        description = plan['workshop']['description']
    else:
        suffix = version.replace('.', '')
        folder = ROOT / 'obj' / ('workshop' + suffix)
        description = (ROOT / 'obj' / ('steam' + suffix) / 'description.txt').read_text('utf-8-sig').strip()
    actual = bundle.fingerprint(bundle.files(folder))
    require(actual['key'] == key and read_json(folder / f'{MOD}.json')['version'] == version, '历史包与上传指纹不符。')
    require(current['description'] == description and current['bytes'] == actual['bytes'],
            '当前工坊简介或大小与历史回执不同；若已经更新，请只查该版本 Status。')
    print(f'工坊 v{version}：归档 {actual["files"]} 个文件，指纹符合上传回执，线上大小、完整简介和依赖已核对。')


def status(version, expected=None):
    key = review_key(version)
    require(expected is None or key == expected, '所选计划与已上传指纹不符。')
    url = f'https://modstatus.megacrit.com/v1/{ITEM}-{key}.json'
    try:
        with urllib.request.urlopen(url, timeout=15) as response:
            require(response.url == url, '审核查询发生重定向，停止。')
            result = json.loads(response.read(8192))
    except urllib.error.HTTPError as e:
        e.close()
        if e.code == 404 and e.url == url:
            print(f'v{version}：审核系统尚未收录（404），请稍后再查，不要重传。')
            return
        raise Stop(f'审核接口 HTTP {e.code}；未知状态，不代表未提交。') from e
    except OSError as e:
        raise Stop('审核服务未连通，请检查网络或 VPN，稍后只查 Status。') from e
    states = {'approved': '已通过', 'waiting': '等待审核，勿重传', 'not-approved': '未通过，请查看规则编号'}
    require(str(result.get('item')) == str(ITEM) and result.get('state') in states, '审核返回值无法核对。')
    print(f'v{version}：{states[result["state"]]}。规则：{result.get("rules", [])}')
