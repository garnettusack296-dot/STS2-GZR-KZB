"""Release safety regression suite. No network, Steam client, real Git writes or player files."""
import io
import json
import struct
import hashlib
import tempfile
import unittest
import urllib.error
from contextlib import nullcontext, redirect_stdout
from datetime import datetime
from pathlib import Path
from types import SimpleNamespace
from unittest.mock import patch
from zipfile import ZipFile

import release
from release_lib import bundle, common, github, steam, workshop
from release_lib.common import APP, ITEM, LIB, MOD, Stop

OLD, NEW, THIRD = 'a' * 40, 'b' * 40, 'c' * 40
VERSION = '1.2.3'
BODY = ('[b]安装：[/b]\n' + '\n'.join('https://steamcommunity.com/sharedfiles/filedetails/?id=' + str(i)
                                      for i in (LIB, 3781723792, 3841944180)) + '\n' + workshop.FEEDBACK)


def item():
    return dict(id=ITEM, updated=1, bytes=1, deps=[LIB], preview=15, file=16,
                description='[h1]上次标题[/h1]\nv1.2.2｜旧说明\n\n' + BODY)


class FakeSteam:
    def __init__(self):
        self.live = item()
        self.calls = 0
        self.timeout = False

    def inspect(self):
        return self.live.copy()

    def submit(self, stage, description, note, mark):
        mark()
        self.calls += 1
        if self.timeout:
            raise Stop('timeout')
        self.live = dict(self.live, description=description, updated=self.live['updated'] + 1,
                         bytes=bundle.fingerprint(bundle.files(stage))['bytes'])


class ReleaseTests(unittest.TestCase):
    def setUp(self):
        self.root = Path(self.enterContext(tempfile.TemporaryDirectory()))
        self.store = self.root / '.release'
        self.output = self.enterContext(redirect_stdout(io.StringIO()))
        for mod in (common, release, workshop):
            self.enterContext(patch.object(mod, 'STORE', self.store))
        for mod in (common, bundle, workshop):
            self.enterContext(patch.object(mod, 'ROOT', self.root))
        self.enterContext(patch.object(common.subprocess, 'run', side_effect=AssertionError('unmocked command')))
        self.web = self.enterContext(patch.object(workshop.urllib.request, 'urlopen', side_effect=OSError('offline')))
        self.sdk = FakeSteam()
        self.connect = self.enterContext(patch.object(steam, 'client', side_effect=lambda: nullcontext(self.sdk)))
        self.remote = self.enterContext(patch.object(github, 'remote', return_value=OLD))
        self.head = self.enterContext(patch.object(github, 'head', return_value=NEW))
        self.base_check = self.enterContext(patch.object(github, 'check_base'))
        self.push = self.enterContext(patch.object(github, 'push'))
        self.push.side_effect = lambda *args: setattr(self.remote, 'return_value', NEW)
        self.enterContext(patch.object(release, 'current_version', return_value=VERSION))
        self.enterContext(patch.object(bundle, 'check_versions', return_value=VERSION))
        self.game = self.root / 'steamapps' / 'common' / 'game'
        self.enterContext(patch.object(bundle, 'game', return_value=self.game))
        self.src = self.root / 'src.dll'
        self.src.write_bytes(b'MZ-Release')
        self.live = self.game / 'mods' / MOD / 'test.dll'
        self.live.parent.mkdir(parents=True)
        self.live.write_bytes(self.src.read_bytes())
        mapping = {'test.dll': self.src}
        self.info = dict(bundle.fingerprint(mapping), version=VERSION)
        self.stage, self.zip = bundle.location(self.info)
        self.stage.mkdir()
        (self.stage / 'test.dll').write_bytes(self.src.read_bytes())
        with ZipFile(self.zip, 'x') as z:
            z.write(self.src, MOD + '/test.dll')
        self.enterContext(patch.object(bundle, 'sources', return_value=mapping))
        self.prepare = self.enterContext(patch.object(bundle, 'prepare', return_value=self.info))

    def plan(self, target='both'):
        args = ['check', '--target', target]
        if target != 'github':
            args.extend(['--title', '更新标题', '--notes', '第一行\n第二行'])
        release.main(args)
        self.push.assert_not_called()
        self.assertEqual(self.sdk.calls, 0)
        return next((self.store / 'plans').iterdir()).name

    def test_default_and_offline_never_publish(self):
        release.main([])
        self.assertFalse((self.store / 'plans').exists())
        self.connect.reset_mock()
        self.remote.reset_mock()
        release.main(['check', '--offline'])
        self.connect.assert_not_called()
        self.remote.assert_not_called()
        self.push.assert_not_called()
        self.assertEqual(self.sdk.calls, 0)

    def test_requires_plan_and_locks_scope(self):
        for args in (['publish'], ['publish', '--plan', '../oops'], ['publish', '--offline'],
                     ['publish', '--plan', '0'*16, '--target', 'both'], ['verify', '--title', 'test']):
            with self.assertRaises(Stop):
                release.main(args)
        self.push.assert_not_called()

    def test_complete_and_replay(self):
        token = self.plan()
        plan = release.load_plan(token)
        self.assertEqual(plan['workshop']['description'], '[h1]更新标题[/h1]\nv1.2.3｜第一行\n\n' + BODY)
        self.assertEqual(plan['workshop']['note'], '更新标题\n\nv1.2.3\n第一行\n第二行')
        for mode in ('publish', 'verify', 'publish'):
            release.main([mode, '--plan', token])
        self.push.assert_called_once_with(OLD, NEW, False)
        self.assertEqual(self.sdk.calls, 1)
        self.assertEqual(workshop.review_key(VERSION), self.info['key'])
        self.assertEqual(self.web.call_count, 1)
        self.assertIn('审核结果暂不可用', self.output.getvalue())

    def test_single_targets_do_not_cross(self):
        token = self.plan('github')
        release.main(['publish', '--plan', token])
        self.connect.assert_not_called()
        self.prepare.assert_not_called()
        self.push.assert_called_once()

    def test_workshop_only(self):
        token = self.plan('workshop')
        release.main(['publish', '--plan', token])
        self.remote.assert_not_called()
        self.push.assert_not_called()
        self.assertEqual(self.sdk.calls, 1)

    def test_check_current_version_does_not_rebuild(self):
        self.sdk.live['description'] = self.sdk.live['description'].replace('v1.2.2', 'v' + VERSION)
        with patch.object(workshop, 'verify_version') as verify:
            release.main(['check'])
            verify.assert_called_once_with(VERSION, self.sdk.live)
        self.prepare.assert_not_called()
        self.push.assert_not_called()

    def test_offline_warning_is_not_a_publish_bypass(self):
        self.live.write_bytes(b'MZ-other')
        bundle.check_package(self.info, offline=True)
        self.assertIn('不可直接发布', self.output.getvalue())
        with self.assertRaisesRegex(Stop, '不可发布'):
            bundle.check_package(self.info)

    def test_steam_receipt_survives_delayed_readback(self):
        token = self.plan()
        old_inspect = self.sdk.inspect
        with patch.object(self.sdk, 'inspect', return_value=item()):
            with self.assertRaisesRegex(Stop, '勿重传'):
                release.main(['publish', '--plan', token])
        self.assertEqual(workshop.review_key(VERSION), self.info['key'])
        self.assertEqual(old_inspect()['bytes'], self.info['bytes'])
        release.main(['verify', '--plan', token])
        self.assertEqual(self.sdk.calls, 1)

    def test_drift_without_timestamp_change(self):
        token = self.plan()
        self.sdk.live['description'] += 'user edit'
        with self.assertRaisesRegex(Stop, '预检后'):
            release.main(['publish', '--plan', token])
        self.push.assert_not_called()

    def test_tampered_plan_head_package_or_zip(self):
        token = self.plan()
        path = self.store / 'plans' / token
        for filename in ('plan.json', 'note.txt', 'description.txt'):
            f = path / filename
            before = f.read_bytes()
            f.write_bytes(before.replace('更新标题'.encode(), b'bad'))
            with self.assertRaises(Stop):
                release.main(['publish', '--plan', token])
            f.write_bytes(before)
        self.head.return_value = THIRD
        with self.assertRaises(Stop):
            release.main(['publish', '--plan', token])
        self.head.return_value = NEW
        for f in (self.live, self.stage / 'test.dll', self.src):
            before = f.read_bytes()
            f.write_bytes(b'MZ-changed')
            with self.assertRaises(Stop):
                release.main(['publish', '--plan', token])
            f.write_bytes(before)
        with ZipFile(self.zip, 'a') as z:
            z.writestr('unexpected.txt', 'oops')
        with self.assertRaises(Stop):
            release.main(['publish', '--plan', token])
        self.push.assert_not_called()

    def test_github_failure_never_starts_workshop(self):
        token = self.plan()
        self.push.side_effect = Stop('network')
        with self.assertRaises(Stop):
            release.main(['publish', '--plan', token])
        self.assertFalse((self.store / 'steam' / VERSION / 'attempt.json').exists())
        self.assertEqual(self.sdk.calls, 0)

    def test_timeout_is_not_retried_or_claimed(self):
        token = self.plan()
        self.sdk.timeout = True
        for _ in range(2):
            with self.assertRaises(Stop):
                release.main(['publish', '--plan', token])
        self.assertEqual(self.sdk.calls, 1)
        with self.assertRaises(Stop):
            workshop.review_key(VERSION)

    def test_inflight_change_stops_before_submit(self):
        token = self.plan()
        self.push.side_effect = lambda *args: self.sdk.live.update(bytes=222)
        with self.assertRaises(Stop):
            release.main(['publish', '--plan', token])
        self.assertEqual(self.sdk.calls, 0)

    def manifest_failure(self):
        token = self.plan()
        self.sdk.timeout = True
        with self.assertRaisesRegex(Stop, 'timeout'):
            release.main(['publish', '--plan', token])
        self.sdk.timeout = False
        folder = workshop.receipt(VERSION)
        stamp = datetime.fromtimestamp((folder / 'attempt.json').stat().st_mtime).strftime('%Y-%m-%d %H:%M:%S')
        prefix = f'[{stamp}] [AppID {APP}] Upload '
        log = self.root / 'logs' / 'workshop_log.txt'
        log.parent.mkdir()
        log.write_text(f'{prefix}starting for workshop item {ITEM} by AppID {APP}\n'
                       f'{prefix}workshop item {ITEM} failed (Failed to download manifest '
                       f'"cdn/depot/{APP}/manifest/123/5/456" (request failed))\n', encoding='utf8')
        return token, folder, log

    def test_recover_only_proven_manifest_failure(self):
        token, folder, log = self.manifest_failure()
        before = (folder / 'attempt.json').read_bytes()
        with self.assertRaises(Stop):
            release.main(['publish', '--plan', token])
        self.assertEqual(self.sdk.calls, 1)
        self.head.return_value = THIRD
        with patch.object(github, 'git', side_effect=[f'{THIRD} {NEW}'.encode(), b'tools/release.py\0']):
            release.main(['retryworkshop', '--plan', token])
        self.assertEqual((folder / 'attempt.json').read_bytes(), before)
        self.assertEqual(common.read_json(folder / 'retry.json')['manifest'], '123')
        self.assertEqual(workshop.review_key(VERSION), self.info['key'])
        self.assertEqual(self.sdk.calls, 2)
        self.push.assert_called_once()
        release.main(['verify', '--plan', token])

    def test_recovery_rejects_missing_stale_inflight_or_success(self):
        token, folder, log = self.manifest_failure()
        lines = log.read_text(encoding='utf8').splitlines()
        for text in ('', lines[0], '\n'.join(lines).replace('download manifest', 'submit'),
                     '\n'.join(lines).replace(lines[0][1:11], '2000-01-01'), '\n'.join(lines + [lines[0]]),
                     '\n'.join(lines + [lines[0].split('starting')[0] + f'finished for workshop item {ITEM} : OK'])):
            log.write_text(text, encoding='utf8')
            with self.assertRaises(Stop):
                release.main(['retryworkshop', '--plan', token])
        self.assertFalse((folder / 'retry.json').exists())
        self.assertEqual(self.sdk.calls, 1)

    def test_recovery_rejects_changed_inputs(self):
        token, folder, log = self.manifest_failure()
        args = ['retryworkshop', '--plan', token]
        self.head.return_value = THIRD
        with patch.object(github, 'git', side_effect=[f'{THIRD} {NEW}'.encode(), b'src/Core/Entry.cs\0']), self.assertRaises(Stop):
            release.main(args)
        self.head.return_value = NEW
        self.remote.return_value = THIRD
        with self.assertRaises(Stop): release.main(args)
        self.remote.return_value = NEW
        self.sdk.live['updated'] += 1
        with self.assertRaises(Stop): release.main(args)
        self.sdk.live = item()
        for path in (folder / 'attempt.json', self.live, self.stage / 'test.dll'):
            old = path.read_bytes()
            path.write_bytes(b'{}')
            with self.assertRaises(Stop): release.main(args)
            path.write_bytes(old)
        (folder / 'submitted.json').write_bytes(b'{}')
        with self.assertRaises(Stop): release.main(args)
        self.assertEqual(self.sdk.calls, 1)
        self.assertFalse((folder / 'retry.json').exists())

    def test_recovery_timeout_never_repeats(self):
        token, folder, log = self.manifest_failure()
        self.sdk.timeout = True
        for action in ('retryworkshop', 'retryworkshop', 'publish'):
            with self.assertRaises(Stop): release.main([action, '--plan', token])
        self.assertEqual(self.sdk.calls, 2)
        self.assertTrue((folder / 'retry.json').exists())
        self.assertFalse((folder / 'submitted.json').exists())

    def test_catalog_uses_verified_readback_and_preserves_every_line(self):
        token = self.plan()
        release.main(['publish', '--plan', token])
        plan = release.load_plan(token)
        catalog = (workshop.CATALOG + '[h2]扩展内容[/h2]\n[h2]安装说明[/h2]\n' + BODY +
                   '\n[h2]反馈与鸣谢[/h2]\n龙公战斗立绘原画：B 站 @新邻星。版权归原作者。')
        before = dict(self.sdk.live, description=catalog)
        with self.assertRaises(Stop): workshop.live_version(before)
        workshop.index_catalog(plan, before)
        self.assertEqual(workshop.live_version(before), VERSION)
        for change in (dict(updated=99), dict(bytes=99), dict(description=catalog + '变更')):
            with self.assertRaises(Stop): workshop.live_version(dict(before, **change))
        for older in ('1.2.2', VERSION):
            with self.assertRaises(Stop): workshop.make_text(before, older, '标题', '')
        for missing in (workshop.FEEDBACK, '@新邻星'):
            bad = dict(before, description=catalog.replace(missing, ''))
            with patch.object(workshop, 'live_version', return_value=VERSION), self.assertRaises(Stop):
                workshop.make_text(bad, '1.2.4', '标题', '')
        self.sdk.live = before
        self.info['version'] = '1.2.4'
        with patch.object(release, 'current_version', return_value='1.2.4'):
            release.main(['check', '--title', '新标题', '--notes', '只在改动说明'])
        second = next(p.name for p in (self.store / 'plans').iterdir() if p.name != token)
        self.assertEqual(release.load_plan(second)['workshop']['description'], catalog)
        self.assertEqual(release.load_plan(second)['workshop']['note'], '新标题\n\nv1.2.4\n只在改动说明')
        with patch.object(bundle, 'check_package', return_value=self.stage):
            release.main(['publish', '--plan', second])
        self.assertEqual(workshop.live_version(self.sdk.live), '1.2.4')
        release.main(['verify', '--plan', second])
        self.assertEqual(workshop.live_version(before), VERSION)

    def test_same_version_and_downgrade_blocked(self):
        for v in ('1.2.2', '1.2.1', '../1'):
            with self.assertRaises(Stop):
                workshop.make_text(item(), v, '标题', '')
        for bad in ('', '[h1]标题', '标题\n标题'):
            with self.assertRaises(Stop):
                workshop.make_text(item(), VERSION, bad, '')
        missing_link = item()
        missing_link['description'] = missing_link['description'].replace(workshop.FEEDBACK, '')
        with self.assertRaises(Stop):
            workshop.make_text(missing_link, VERSION, '标题', '')

    def test_wrong_owner_or_dependency(self):
        d = SimpleNamespace(status=1, id=ITEM, title='蛊真人扩展包'.encode(), app=APP, owner=12,
                            banned=False, truncated=False, visibility=0)
        for user, deps in ((10, [LIB]), (12, [LIB, 999])):
            with self.assertRaises(Stop):
                steam.validate_item(d, user, deps)

    def test_status_uses_receipt_and_distinguishes_404(self):
        token = self.plan()
        release.main(['publish', '--plan', token])
        key = self.info['key']
        url = f'https://modstatus.megacrit.com/v1/{ITEM}-{key}.json'
        self.web.side_effect = urllib.error.HTTPError(url, 404, '', None, None)
        release.main(['status', '--plan', token])
        self.assertIn('尚未收录', self.output.getvalue())
        self.web.side_effect = None
        for state, word in [('approved', '已通过'), ('waiting', '等待审核'), ('not-approved', '未通过')]:
            reader = io.BytesIO(json.dumps({'item':str(ITEM), 'state':state}).encode())
            reader.url = url
            self.web.return_value = reader
            release.main(['status', '--version', VERSION])
            self.assertIn(word, self.output.getvalue())
        (workshop.receipt(VERSION) / 'uploaded_content.txt').write_text('0'*64)
        with self.assertRaises(Stop):
            workshop.review_key(VERSION)

    def test_content_key_sorted_by_utf8_path(self):
        names = ['路径/b', 'a']
        data = self.src.read_bytes()
        records = [struct.pack('>Q', len(x)) + x + struct.pack('>Q', len(data)) + hashlib.sha256(data).digest()
                   for x in (b'a', '路径/b'.encode())]
        self.assertEqual(bundle.fingerprint(dict.fromkeys(names, self.src))['key'], hashlib.sha256(b''.join(records)).hexdigest())


class GitTests(unittest.TestCase):
    def setUp(self):
        self.enterContext(redirect_stdout(io.StringIO()))

    def test_no_blind_retry_or_auto_switch(self):
        with patch.object(github, 'head', return_value=NEW), patch.object(github, 'check_base'), \
             patch.object(github, 'remote', return_value=OLD) as remote, patch.object(github, 'transfer') as api, \
             patch.object(github, 'git', side_effect=Stop('connection reset')) as call:
            with self.assertRaisesRegex(Stop, 'VPN'):
                github.push(OLD, NEW, False)
            self.assertEqual(call.call_count, 1)
            self.assertEqual(remote.call_count, 2)
            api.assert_not_called()

    def test_normal_transport_readback_after_disconnect(self):
        with patch.object(github, 'head', return_value=NEW), patch.object(github, 'check_base'), \
             patch.object(github, 'remote', side_effect=[OLD, NEW]), patch.object(github, 'git', side_effect=Stop('reset')) as call:
            github.push(OLD, NEW, False)
            self.assertEqual(call.call_count, 1)
            self.assertIn(NEW + ':refs/heads/main', call.call_args.args)
            self.assertNotIn('--force', call.call_args.args)

    def test_remote_already_done_or_changed(self):
        with patch.object(github, 'head', return_value=NEW), patch.object(github, 'git') as git, \
             patch.object(github, 'remote', side_effect=[NEW, THIRD]):
            github.push(OLD, NEW, False)
            with self.assertRaises(Stop):
                github.push(OLD, NEW, False)
            git.assert_not_called()

    def test_wrong_remote_and_nonancestor(self):
        with patch.object(github, 'git', return_value=b'https://example.invalid/not-our-repo'):
            with self.assertRaises(Stop):
                github.check_origin()
            with self.assertRaises(Stop):
                github.check_base(OLD, NEW)

    def test_api_only_moves_ref_after_exact_object_checks(self):
        tree = 'd'*40
        author = 'test <test@example.invalid> 1700000000 +0800'
        commit = f'tree {tree}\nparent {OLD}\nauthor {author}\ncommitter {author}\n\nmessage\n'.encode()
        def fixture(cmd, *args):
            return {'rev-list': NEW.encode(), 'cat-file': commit, 'diff-tree': b'', 'rev-parse': tree.encode()}[cmd]
        with tempfile.TemporaryDirectory() as folder, patch.object(github, 'git', side_effect=fixture), \
             patch.object(github, 'head', return_value=NEW), patch.object(github, 'remote', return_value=OLD), \
             patch.object(github, 'local_dir', return_value=Path(folder)), patch.object(github, 'api') as api:
            api.return_value = {'sha': THIRD}
            with self.assertRaises(Stop):
                github.transfer(OLD, NEW)
            self.assertEqual(api.call_count, 1)
            api.side_effect = [{'sha': NEW}, {'object': {'sha': NEW}}]
            github.transfer(OLD, NEW)
            api.assert_called_with('refs/heads/main', {'sha': NEW, 'force': False}, 'PATCH')

    def test_api_resume_binary_rename_without_reupload(self):
        tree, blob, zero = 'd'*40, 'e'*40, '0'*40
        identity = 'test <test@example.invalid> 1700000000 +0800'
        raw = f'tree {tree}\nparent {OLD}\nauthor {identity}\ncommitter {identity}\n\nrename\n'.encode()
        diff = (f':100644 000000 {blob} {zero} D\0旧图.png\0'
                f':000000 100644 {zero} {blob} A\0新图.png\0').encode()

        def local(cmd, *args):
            if cmd == 'cat-file':
                return raw if args[0] == 'commit' else b'\0image'
            return {'rev-list': NEW.encode(), 'diff-tree': diff, 'rev-parse': OLD.encode()}[cmd]

        with tempfile.TemporaryDirectory() as folder, patch.object(github, 'git', side_effect=local), \
             patch.object(github, 'head', return_value=NEW), patch.object(github, 'remote', return_value=OLD), \
             patch.object(github, 'local_dir', return_value=Path(folder)), patch.object(github, 'api') as api:
            api.side_effect = [{'sha': blob}, Stop('reset')]
            with self.assertRaises(Stop):
                github.transfer(OLD, NEW)
            api.reset_mock()
            api.side_effect = [{'sha': tree}, {'sha': NEW}, {'object': {'sha': NEW}}]
            github.transfer(OLD, NEW)
            self.assertEqual([call.args[0] for call in api.call_args_list], ['trees', 'commits', 'refs/heads/main'])
            entries = api.call_args_list[0].args[1]['tree']
            self.assertEqual([(r['path'], r['sha']) for r in entries], [('旧图.png', None), ('新图.png', blob)])


if __name__ == '__main__':
    unittest.main()
