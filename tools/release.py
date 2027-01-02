"""One release entry point. Check/Doctor/Verify/Status cannot publish."""
import argparse
from contextlib import nullcontext
import re
import sys
from pathlib import Path
from zipfile import BadZipFile
from xml.etree.ElementTree import ParseError

from release_lib import bundle, github, steam, workshop
from release_lib.common import (ITEM, STORE, Stop, current_version, digest, encode, local_dir,
                                plain, read_json, require, save_once)

HELP = '''蛊真人扩展包统一发布工具（PowerShell：.\\tools\\release.ps1）
  -Action Doctor                     仅检查连接、作者和依赖；GitHub 不通先检查 VPN
  -Offline                          仅本地构建、核验和打包（不部署）
  -Title '更新标题' -Notes '更新内容'  预检并生成计划，不推送、不上传；也可用 -NotesFile
  -Action Publish -Plan 计划号        仅按已核准的计划执行，需用户明确授权
  -Action RetryWorkshop -Plan 计划号  仅限 Steam 日志证实清单下载失败，人工核实并获授权后重试一次
  -Action Verify  -Plan 计划号        只回读，不补发；-Version 可改查工坊历史包
  -Action Status [-Version 0.10.0]   只查审核，默认当前版本，也可传 -Plan
  预检目标 -Target Both（默认）/ GitHub / Workshop；-ViaApi 显式选择 gh 备用通道。
  说明书：docs/发布说明书.md'''


def parse(argv):
    parser = argparse.ArgumentParser(description=HELP, formatter_class=argparse.RawDescriptionHelpFormatter,
                                     allow_abbrev=False)
    parser.add_argument('action', choices=['check', 'doctor', 'publish', 'retryworkshop', 'verify', 'status', 'help'],
                        default='check', nargs='?')
    parser.add_argument('--target', type=str.lower, choices=['both', 'github', 'workshop'])
    parser.add_argument('--title')
    group = parser.add_mutually_exclusive_group()
    group.add_argument('--notes')
    group.add_argument('--notesfile', type=Path)
    parser.add_argument('--plan')
    parser.add_argument('--version')
    parser.add_argument('--offline', action='store_true')
    parser.add_argument('--via-api', action='store_true')
    args = parser.parse_args(argv)
    require(not args.plan or args.action in ('publish', 'retryworkshop', 'verify', 'status'), '计划号只用于发布、恢复、回读或审核。')
    require(not args.version or (args.action in ('status', 'verify') and not args.plan), '仅 Status 或 Verify 可单独指定版本。')
    require(not args.target or args.action in ('doctor', 'check'), '发布目标已锁定在计划内，请勿覆盖。')
    require(not (args.notes or args.notesfile) or args.title, '更新说明必须同时指定标题。')
    require(not args.title or (args.action == 'check' and args.target != 'github' and not args.offline),
            '标题仅用于工坊在线预检；GitHub 显示已提交的标题。')
    require(not args.offline or (args.action == 'check' and args.target != 'github' and not args.via_api),
            'Offline 只能单独用于本地包预检。')
    return args


def probe(target, via_api):
    """Run both diagnostics even if the first one fails. Do not attempt any writes."""
    errors = []
    upstream = details = None
    if target != 'workshop':
        try:
            upstream = github.remote(via_api)
            print(f'GitHub：main {upstream[:10]}，通道：{"gh API" if via_api else "Git"}。', flush=True)
        except (Stop, OSError, KeyError, ValueError) as e:
            errors.append('GitHub：' + str(e))
    if target != 'github':
        try:
            with steam.client() as sdk:
                details = sdk.inspect()
            print(f'工坊：{ITEM}，v{workshop.live_version(details)}，{details["bytes"]} 字节；作者、依赖已核对。')
        except (Stop, OSError, KeyError, ValueError, AttributeError) as e:
            errors.append('工坊：' + str(e))
    require(not errors, '\n'.join(errors))
    return upstream, details


def previews(w):
    return {'before.txt': w['before']['description'], 'description.txt': w['description'], 'note.txt': w['note']}


def save_plan(plan):
    token = digest(plan)[:16]
    folder = local_dir('plans', token)
    if 'workshop' in plan:
        w = plan['workshop']
        for name, text in previews(w).items():
            save_once(folder / name, text)
        scope = '线上简介全文不变' if w['description'] == w['before']['description'] else '简介保留安装段及后文'
        print(f'工坊改动说明：\n{w["note"]}\n{scope}。预览：{folder}')
    save_once(folder / 'plan.json', encode(plan))
    print(f'计划号：{token}，目标：{plan["target"]}，提交：{plan["head"][:10]}。尚未发布。')
    return token


def load_plan(token):
    require(token and re.fullmatch('[0-9a-f]{16}', token), '请提供预检产生的 16 位计划号。')
    folder = plain(STORE / 'plans' / token)
    plan = read_json(plain(folder / 'plan.json'))
    require(digest(plan)[:16] == token and plan['schema'] == 1, '计划内容被改变或格式过旧，请重新预检。')
    target = plan['target']
    require(target in ('github', 'workshop', 'both') and ('base' in plan) == (target != 'workshop') and
            ('workshop' in plan) == ('package' in plan) == (target != 'github'), '计划目标不匹配。')
    for sha in (plan['head'], plan.get('base', plan['head'])):
        require(re.fullmatch('[0-9a-f]{40}', sha), '计划中的提交无效。')
    if 'workshop' in plan:
        w = plan['workshop']
        for name, text in previews(w).items():
            require(plain(folder / name).read_text('utf8') == text, '预览文件有变化，请重新预检。')
        require(w == workshop.make_text(w['before'], plan['package']['version'], plan['title'], plan['notes']),
                '计划与说明不一致，请重新预检。')
    return plan


def check(args):
    target = args.target or 'both'
    if args.offline:
        bundle.prepare(offline=True)
        print('离线检查完成，不生成可发布计划。')
        return
    if args.action == 'doctor':
        probe(target, args.via_api)
        return
    head = github.head()
    base, before = probe(target, args.via_api)
    plan = {'schema': 1, 'head': head, 'target': target}
    if base:
        github.check_base(base, head)
        plan['base'] = base
    if before:
        version = current_version()
        if not args.title and version == workshop.live_version(before):
            workshop.verify_version(version, before)
            print('同版本已提交，不重复构建、推送或上传。')
            return
        if args.title:
            notes = args.notesfile.read_text('utf-8-sig') if args.notesfile else args.notes or ''
            text = workshop.make_text(before, version, args.title, notes)
            workshop.ensure_fresh(version)
            plan.update(workshop=text, title=args.title, notes=notes)
        plan['package'] = bundle.prepare()
        if not args.title:
            print('仅检查：未提供工坊标题，不生成计划。')
            return
    elif base == head:
        return
    require(github.head() == head, '预检期间本地提交改变，请重新检查。')
    save_plan(plan)


def verify(plan, via_api):
    if 'base' in plan:
        require(github.remote(via_api) == plan['head'], '远端 main 与计划不一致。')
        print('已核对 GitHub main：' + plan['head'])
    if 'workshop' in plan:
        with steam.client() as sdk:
            current = sdk.inspect()
        print(f'工坊当前：{current["bytes"]} 字节，{current["description"].splitlines()[0]}')
        workshop.confirm(plan, current)


def publish(plan, via_api):
    require(github.head() == plan['head'], '本地 HEAD 与预检不同，请重新预检。')
    has_steam = 'workshop' in plan
    if has_steam:
        folder = workshop.receipt(plan['package']['version'])
        if (folder / 'attempt.json').exists() or (folder / 'submitted.json').exists():
            print('有历史提交记录，仅回读，不重传。')
            return verify(plan, via_api)
        workshop.ensure_fresh(plan['package']['version'])
        stage = bundle.check_package(plan['package'])
    with (steam.client() if has_steam else nullcontext()) as sdk:
        if has_steam:
            require(sdk.inspect() == plan['workshop']['before'], '工坊在预检后已改变。未推送，请重新预检。')
        if 'base' in plan:
            github.push(plan['base'], plan['head'], via_api)
        if has_steam:
            # Git transfer can take minutes. Recheck immutable content and the live page at the boundary.
            require(github.head() == plan['head'] and bundle.fingerprint(bundle.files(stage))['key'] == plan['package']['key'],
                    '推送期间代码或待发文件变化，跳过工坊。')
            workshop.submit(plan, sdk, stage)
    if has_steam:
        report_review(plan)


def report_review(plan):
    try:
        workshop.status(plan['package']['version'], plan['package']['key'])
    except (Stop, OSError, ValueError) as e:
        print(f'工坊已提交并回读，审核结果暂不可用：{e}')
    print('复查审核：.\\tools\\release.ps1 -Action Status -Plan ' + digest(plan)[:16])


def retry_workshop(plan, via_api):
    """Recover only the original immutable package. Never rebuild or push Git here."""
    require('workshop' in plan, '纯 GitHub 计划没有工坊内容。')
    head = github.head()
    if head != plan['head']:
        # A local release-tool repair may be necessary after the original upload failed.
        # Permit only a direct child with no changes outside this tool and its docs/tests.
        allowed = {'tools/release.ps1', 'tools/release.py', 'tools/release_lib/workshop.py',
                   'tools/verify_release.py', 'docs/发布说明书.md', 'docs/项目经验.md'}
        require(github.git('rev-list', '--parents', '-1', head).decode().split() == [head, plan['head']] and
                set(github.git('diff', '--no-renames', '--name-only', '-z', plan['head'], head).decode().split('\0')[:-1]) <= allowed,
                '本地提交不是原发布版本或仅含发布工具维护的直接后继，停止。')
    if 'base' in plan:
        require(github.remote(via_api) == plan['head'], 'GitHub 未处于原计划提交，停止。')
    stage = bundle.check_package(plan['package'])
    with steam.client() as sdk:
        require(sdk.inspect() == plan['workshop']['before'], '工坊已变化，勿重传。')
        require(github.head() == head and bundle.fingerprint(bundle.files(stage))['key'] == plan['package']['key'],
                '本地提交或原包已改变，停止。')
        workshop.submit(plan, sdk, stage, retry_manifest=True)
    report_review(plan)


def main(argv):
    args = parse(argv)
    if args.action == 'help':
        print(HELP)
    elif args.action in ('doctor', 'check'):
        check(args)
    elif args.action == 'status':
        if args.plan:
            plan = load_plan(args.plan)
            require('workshop' in plan, '纯 GitHub 计划没有工坊审核状态。')
            workshop.status(plan['package']['version'], plan['package']['key'])
        else:
            workshop.status(args.version or current_version())
    elif args.action == 'verify' and args.version:
        with steam.client() as sdk:
            workshop.verify_version(args.version, sdk.inspect())
    else:
        plan = load_plan(args.plan)
        if args.action == 'verify':
            verify(plan, args.via_api)
        elif args.action == 'retryworkshop':
            retry_workshop(plan, args.via_api)
        else:
            publish(plan, args.via_api)


if __name__ == '__main__':
    try:
        main(sys.argv[1:])
    except (Stop, OSError, ValueError, KeyError, TypeError, AttributeError, BadZipFile, ParseError) as exc:
        print(f'停止：{exc}', file=sys.stderr)
        sys.exit(1)
