"""Exercise the test driver without touching an installed game, build or cache."""
from contextlib import redirect_stdout
import io
from pathlib import Path
import re
import subprocess
import sys
from tempfile import TemporaryDirectory
import unittest
from unittest.mock import patch

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from tools.test_lib import evidence, matrix, runner, verify_digest, verify_matrix


def load_tests(loader, tests, pattern):
    for module in (verify_matrix, verify_digest):
        tests.addTests(loader.loadTestsFromModule(module))
    return tests


class LocalAcceptance(unittest.TestCase):
    def setUp(self):
        with patch.object(sys, 'path', [str(Path(__file__).resolve().parent), *sys.path]):
            import verify_local
        self.check = verify_local
        self.root = Path(self.enterContext(TemporaryDirectory())).resolve()
        self.enterContext(patch.object(verify_local, 'ROOT', self.root))

    def test_version_change_requires_restore_before_combat(self):
        with patch.object(self.check, 'check_versions', return_value='1.2.3'):
            (self.root / 'README.md').write_text('当前版本：**v1.2.3**', encoding='utf8')
            assets = self.root / 'obj/project.assets.json'
            assets.parent.mkdir()
            for version in (None, '1.2.2'):
                if version:
                    evidence.write_json(assets, {'project': {'version': version}})
                with self.assertRaisesRegex(self.check.Stop, 'dotnet restore'):
                    self.check.versions()
            evidence.write_json(assets, {'project': {'version': '1.2.3'}})
            self.assertIn('1.2.3', self.check.versions())

    def test_equal_sizes_are_not_deployment_proof(self):
        dest = self.root / 'mods/GZR_KZB'
        for folder in ('assets', 'localization'):
            (self.root / folder).mkdir()
        for name in [*self.check.MANIFESTS, 'assets/icon.png', 'localization/zhs/cards.json']:
            for base in (self.root, dest):
                path = base / name
                path.parent.mkdir(parents=True, exist_ok=True)
                path.write_bytes(b'new')
        for dll in evidence.outputs(self.root):
            for path in (dll, dest / dll.relative_to(self.root / 'bin/Release')):
                path.parent.mkdir(parents=True, exist_ok=True)
                path.write_bytes(b'dll')
        self.check.deployed(dest)
        (dest / 'assets/icon.png').write_bytes(b'old')
        with self.assertRaisesRegex(self.check.Stop, 'icon.png'):
            self.check.deployed(dest)


class TestDriver(unittest.TestCase):
    def setUp(self):
        self.root = Path(self.enterContext(TemporaryDirectory())).resolve()
        self.store = self.root / 'obj/test-runs'
        self.text = self.enterContext(redirect_stdout(io.StringIO()))
        self.enterContext(patch.multiple(runner, ROOT=self.root, STORE=self.store))
        self.enterContext(patch.object(subprocess, 'run', side_effect=AssertionError('Unexpected process')))
        self.options = dict(game='test game', workshop='test workshop', shell='powershell.exe', sdk='v1', live=False)
        self.prepare = self.enterContext(patch.object(runner, 'setup', side_effect=lambda live: dict(self.options, live=live)))
        self.source = self.root / 'source.cs'
        self.dep = self.root / 'parent.dll'
        self.source.write_bytes(b'original')
        self.dep.write_bytes(b'parent-1')
        self.enterContext(patch.object(evidence, 'inputs', return_value=[self.source, self.dep]))
        for p in evidence.outputs(self.root):
            p.parent.mkdir(parents=True, exist_ok=True)
            p.write_bytes(b'MZ-release')
        self.step = self.enterContext(patch.object(runner, 'run_step', side_effect=self.fake_step))

    def fake_step(self, log, name, argv, timeout, env):
        out = ['PASS: static']
        if name == 'compat':
            for case in runner.matrix.expected(env['GZR_TEST_LEVEL'], tuple(env['GZR_TEST_FILTERS'].split(','))):
                path = self.root / 'obj' / ('compat-00bb11cc22-' + case.replace('/', '-') + '.log')
                path.write_text('[CombatCheck] PASS\n', encoding='utf8')
                out += [str(path), f'GZR_TEST_PASS|{case.replace("/", "|")}|{path}']
        with log.open('a', encoding='utf8') as f:
            f.write('\n'.join(out) + '\n')
        return 0, '\n'.join(out)

    def test_no_side_effect_preview_and_unknown_feature(self):
        for args in (['--list'], ['--plan'], ['--plan', '--feature', '魂道,阎帝'], ['--plan', '--level', 'L3']):
            self.assertEqual(runner.main(args), 0)
        for args in (['--feature', '不存在'], ['--level', 'L2'], ['--feature', '魂道', '--level', 'L3']):
            with self.assertRaises(ValueError):
                runner.main(args)
        self.prepare.assert_not_called()
        self.step.assert_not_called()
        self.assertFalse(self.store.exists())

    def test_refinement_runs_each_group_once_per_parent(self):
        groups = 'refine,refinecamp,refineevents,refinepool,refinemoves,refinepaths,refineroad'
        self.assertEqual(runner.main(['--feature', '炼道']), 0)
        self.assertEqual(self.step.call_args.args[4]['GZR_TEST_FILTERS'], groups)
        self.assertEqual(evidence.latest(self.store)[1]['passed'], [
            f'{parent}/{group}' for parent in ('MyGuZhenRen', 'GuZhenRen') for group in groups.split(',')
        ])

    def test_static_build_has_no_deploy_or_game(self):
        self.assertEqual(runner.main([]), 0)
        commands = [call.args[2] for call in self.step.call_args_list]
        self.assertEqual(len(commands), len(evidence.STATIC) + 1)
        self.assertEqual(commands[-1][0], 'dotnet')
        self.assertIn('-p:SkipModDeploy=true', commands[-1])
        self.assertNotIn('powershell.exe', [c[0] for c in commands])
        self.assertEqual(runner.main(['--last']), 0)
        self.assertEqual(runner.main([]), 0)
        self.assertEqual(self.step.call_count, len(commands))
        self.assertIn('本次未重跑', self.text.getvalue())

    def test_exact_hit_force_and_changed_inputs(self):
        args = ['--feature', '木道']
        self.assertEqual(runner.main(args), 0)
        cmd = self.step.call_args.args
        self.assertEqual(cmd[1], 'compat')
        self.assertEqual(cmd[4]['GZR_TEST_FILTERS'], ','.join(matrix.select('木道')))
        self.assertNotIn('木道', cmd[2][-1])
        self.step.reset_mock()
        self.assertEqual(runner.main(args), 0)
        self.step.assert_not_called()
        for change, flags in [
                (lambda: None, args + ['--force']),
                (lambda: self.source.write_bytes(b'changed!'), args),
                (lambda: self.dep.write_bytes(b'parent-2'), args),
                (lambda: self.options.update(sdk='v2'), args),
                (lambda: None, ['--feature', '食道'])]:
            self.step.reset_mock()
            change()
            self.assertEqual(runner.main(flags), 0)
            self.assertEqual(self.step.call_count, len(evidence.STATIC) + 1)

    def test_missing_modified_or_corrupt_evidence_reruns(self):
        args = ['--feature', 'wolves']
        self.assertEqual(runner.main(args), 0)
        for target in ('game', 'output', 'dll', 'summary', 'index'):
            folder, data = evidence.latest(self.store)
            if target == 'game':
                Path(data['logs'][0]).unlink()
            elif target == 'dll':
                evidence.outputs(self.root)[1].write_bytes(b'MZ-different')
            else:
                path = {'output': folder / 'output.log', 'summary': folder / 'summary.json',
                        'index': self.store / 'latest.json'}[target]
                path.write_bytes(b'broken')
            self.step.reset_mock()
            self.assertEqual(runner.main(args), 0)
            self.assertTrue(self.step.called)

    def test_failed_and_interrupted_runs_do_not_fall_back(self):
        self.assertEqual(runner.main([]), 0)
        self.step.side_effect = lambda *args: (1, 'error CS1234: fixture')
        self.assertEqual(runner.main(['--force']), 1)
        self.assertIn('CS1234', self.text.getvalue())
        self.assertFalse(evidence.latest(self.store)[1]['ok'])
        self.step.side_effect = self.fake_step
        for _ in range(2):
            self.step.reset_mock()
            self.assertEqual(runner.main([]), 0)
            self.assertTrue(self.step.called)
            evidence.begin(self.store, 'L1')

    def test_zero_exit_code_without_success_evidence(self):
        self.step.side_effect = lambda *args: (0, 'output missing')
        self.assertEqual(runner.main([]), 1)
        self.assertEqual(self.step.call_count, 1)

    def test_inputs_changed_while_running_are_named(self):
        def change(*params):
            self.dep.write_bytes(b'parent-2')
            return self.fake_step(*params)
        self.step.side_effect = change
        self.assertEqual(runner.main([]), 1)
        self.assertIn('parent.dll', self.text.getvalue())
        self.assertFalse(evidence.latest(self.store)[1]['ok'])

    def test_l3_never_skips_and_runs_one_compat_batch(self):
        for _ in range(2):
            self.step.reset_mock()
            self.assertEqual(runner.main(['--level', 'L3']), 0)
            self.assertEqual(len(evidence.latest(self.store)[1]['passed']), len(runner.matrix.expected('L3', ())))
            self.assertEqual(sum(c.args[1] == 'compat' for c in self.step.call_args_list), 1)
            self.assertIn('IncludeRoutes', self.step.call_args.args[2][-1])

    def test_live_inputs_match_isolated_game_copy(self):
        path = Path(__file__).parent / 'check_compat.ps1'
        script = path.read_text('utf-8-sig')
        items = re.search(r'foreach \(\$item in ([^\r\n)]+)\)', script)[1]
        copied = set(re.findall(r"'([^']+)'", items))
        self.assertEqual(copied, set(evidence.RUNTIME) | {'release_info.json', 'data_sts2_windows_x86_64'})
        self.assertIn('--force-steam off --clientId', script)

    def test_concurrent_owner_is_rejected_then_released(self):
        self.store.parent.mkdir()
        with evidence.exclusive(self.store):
            with self.assertRaisesRegex(RuntimeError, '加锁'):
                runner.main([])
        self.assertEqual(runner.main([]), 0)


if __name__ == '__main__':
    unittest.main()
