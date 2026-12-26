"""Fast-forward only. Alternative transport uses the authenticated gh CLI, never a raw token."""
import base64
from datetime import datetime
import json
import re

from .common import REPO, Stop, encode, git, local_dir, require, run, save_once

BRANCH = 'refs/heads/main'
URL = f'https://github.com/{REPO}'


def check_origin():
    for flags in ([], ['--push']):
        urls = git('remote', 'get-url', *flags, '--all', 'origin').decode().splitlines()
        require(urls in ([URL], [URL + '.git']), 'origin 须唯一且指向 ' + URL + '，已停止。')
    require(git('config', '--type=bool', '--default', 'false', '--get', 'remote.origin.mirror').strip() == b'false',
            'origin 配置为镜像，拒绝发布。')


def head():
    require(git('symbolic-ref', 'HEAD').decode().strip() == BRANCH, '仅允许从 main 发布。')
    require(not git('status', '--porcelain=v1', '--untracked-files=all'),
            '工作区有未提交文件。请先检查、存档；发布工具不自动提交。')
    return git('rev-parse', 'HEAD').decode().strip()


def api(path, data=None, method='POST'):
    args = ['gh', 'api', '--hostname', 'github.com', f'repos/{REPO}/git/{path}']
    if data is not None:
        args.extend(['-X', method, '--input', '-'])
    return json.loads(run(args, data=encode(data) if data is not None else b'',
                          timeout=60 if data is not None else 15, network=True))


def remote(via_api):
    check_origin()
    if via_api:
        result = api('ref/heads/main')['object']['sha']
    else:
        reply = git('ls-remote', '--exit-code', 'origin', BRANCH, timeout=15, network=True).decode().split()
        require(len(reply) == 2 and reply[1] == BRANCH, 'GitHub 未返回唯一 main。')
        result = reply[0]
    require(re.fullmatch('[0-9a-f]{40}', result), 'GitHub 返回了未知提交格式。')
    return result


def check_base(base, tip):
    if base == tip:
        print(f'GitHub：main 已是 {tip[:10]}，无需推送。')
        return
    try:
        ancestor = git('merge-base', base, tip).decode().strip()
    except Stop:
        ancestor = None
    require(ancestor == base, '远端 main 不是 HEAD 的已知祖先；请先 fetch 并核对差异，不强推。')
    print('GitHub 待推送：\n' + git('log', '--oneline', '--max-count=20', base + '..' + tip).decode().strip())


def identity(raw):
    m = re.fullmatch(r'(.+) <(.*)> (\d+) ([+-]\d{4})', raw)
    require(m, '不支持的提交身份格式，请改用正常 Git 推送。')
    name, email, timestamp, offset = m.groups()
    date = datetime.fromtimestamp(int(timestamp), datetime.strptime(offset, '%z').tzinfo)
    return {'name': name, 'email': email, 'date': date.isoformat()}


def transfer(base, tip):
    """Resume content-addressed objects, advancing the only ref after verifying the entire chain."""
    cache = local_dir('git-objects')
    commits = git('rev-list', '--reverse', base + '..' + tip).decode().splitlines()
    parent = base
    for sha in commits:
        raw = git('cat-file', 'commit', sha).decode()
        header, msg = raw.split('\n\n', 1)
        rows = [line.split(' ', 1) for line in header.splitlines()]
        require([r[0] for r in rows] == ['tree', 'parent', 'author', 'committer'] and rows[1][1] == parent,
                '备用通道只支持普通线性提交，不能重写合并或签名提交。')
        fields = dict(rows)
        marker = cache / ('commit-' + sha)
        if marker.exists():
            parent = sha
            continue
        changes = git('diff-tree', '--no-commit-id', '--raw', '--no-abbrev', '--no-renames', '-z', '-r', parent, sha).split(b'\0')
        tree = []
        for record, path in zip(changes[0:-1:2], changes[1::2]):
            oldmode, mode, _, blob, op = record.decode().split()
            entry = {'path': path.decode(), 'mode': oldmode[1:] if op == 'D' else mode, 'type': 'blob'}
            require(entry['mode'] in ('100644', '100755') and op in ('A', 'M', 'D'), '特殊文件请改用 Git 推送。')
            if op == 'D':
                entry['sha'] = None
            else:
                data = git('cat-file', 'blob', blob)
                try:
                    text = data.decode('utf-8') if b'\0' not in data and len(data) <= 190000 else None
                except UnicodeDecodeError:
                    text = None
                if text is not None:
                    entry['content'] = text
                else:
                    sent = cache / ('blob-' + blob)
                    if not sent.exists():
                        response = api('blobs', {'content': base64.b64encode(data).decode(), 'encoding': 'base64'})
                        require(response['sha'] == blob, 'GitHub 文件标识不匹配。')
                        save_once(sent, blob)
                    entry['sha'] = blob
            tree.append(entry)
        previous = git('rev-parse', parent + '^{tree}').decode().strip()
        actual = api('trees', {'base_tree': previous, 'tree': tree})['sha'] if tree else previous
        require(actual == fields['tree'], 'GitHub 文件树不同，停止更新分支。')
        posted = api('commits', {'message': msg, 'tree': actual, 'parents': [parent],
                                 'author': identity(fields['author']), 'committer': identity(fields['committer'])})
        require(posted['sha'] == sha, 'GitHub 提交标识不同，停止更新分支。')
        save_once(marker, sha)
        parent = sha
    require(parent == tip and head() == tip and remote(True) == base, '本地或上游已变化，重新预检。')
    response = api('refs/heads/main', {'sha': tip, 'force': False}, 'PATCH')
    require(response['object']['sha'] == tip, 'GitHub 分支回执不匹配。')


def push(base, tip, via_api):
    now = remote(via_api)
    require(now in (base, tip) and head() == tip, '本地或 GitHub 已变化，请重新预检。')
    if now != tip:
        check_base(base, tip)
        try:
            if via_api:
                transfer(base, tip)
            else:
                git('-c', 'remote.origin.mirror=false', '-c', 'push.followTags=false', 'push',
                    '--recurse-submodules=no', 'origin', tip + ':' + BRANCH, network=True, timeout=120)
        except (Stop, OSError, ValueError, KeyError) as e:
            print(f'推送未取得正常回执：{e}。只回读一次，不重复推送。')
        require(remote(via_api) == tip, 'GitHub 未确认成功，不进入工坊提交。先检查网络或 VPN，恢复后用原计划继续。')
        if via_api:
            # Match git push's tracking update without clobbering a concurrent fetch.
            if git('branch', '-r', '--list', 'origin/main').strip():
                tracking = git('rev-parse', 'refs/remotes/origin/main').decode().strip()
                if tracking == base:
                    git('update-ref', 'refs/remotes/origin/main', tip, base)
    print(f'GitHub 已核对：{URL}/commit/{tip}', flush=True)
