"""Synthetic check_compat output only; no game, deployment or repository logs."""
from pathlib import Path
from tempfile import TemporaryDirectory
import unittest

from .digest import summarize


KAI = 'MyGuZhenRen/arts'
BASE = 'GuZhenRen/arts'
PASS = '[CombatCheck] PASS\n'
SENTRY = "ERROR: Unable to find an entry point in DLL 'sentry-godot'.\n"


def marker(key, path):
    return f"GZR_TEST_PASS|{key.replace('/', '|')}|{path}"


class DigestTests(unittest.TestCase):
    def setUp(self):
        tmp = TemporaryDirectory()
        self.addCleanup(tmp.cleanup)
        self.root = Path(tmp.name).resolve() / '中文 obj'
        self.root.mkdir()

    def log(self, key=KAI, text=PASS, run='0123456789'):
        path = self.root / f"compat-{run}-{key.replace('/', '-')}.log"
        path.write_text(text, encoding='utf-8-sig')
        return path

    def test_success(self):
        cases = [KAI, BASE, 'GuZhenRen/only', 'GuZhenRen/parent-first',
                 'MyGuZhenRen/extension-first', 'none/extension-first', 'both/extension-first']
        lines, paths = [], []
        for key in cases:
            body = PASS if key.endswith('/arts') else '[INFO] Steam initialization skipped\n'
            path = self.log(key, SENTRY + body + 'ERROR: 4 resources still in use at exit')
            paths.append(str(path))
            lines.extend([str(path), 'PASS: registration', marker(key, path)])
        result = summarize('\r\n'.join(lines), 0, cases, self.root)
        self.assertEqual(result, dict(ok=True, passed=cases, missing=[], logs=paths, error=''))

    def test_no_marker_or_incomplete_batch(self):
        path = self.log()
        self.log(BASE)  # Existing file not announced by this invocation.
        for text in (f'{path}\nPASS: verifier', PASS, 'prefix ' + marker(KAI, path)):
            result = summarize(text, 0, [KAI], self.root)
            self.assertFalse(result['ok'])
            self.assertEqual(result['missing'], [KAI])
        result = summarize(marker(KAI, path), 0, [KAI, BASE], self.root)
        self.assertEqual(result['passed'], [KAI])
        self.assertEqual(result['missing'], [BASE])
        self.assertEqual(result['logs'], [str(path)])
        self.assertIn(BASE, result['error'])

    def test_process_and_output_error(self):
        output = marker(KAI, self.log()) + '\n\x1b[31m | Build failed\x1b[0m'
        result = summarize(output, 7, [KAI], self.root)
        self.assertFalse(result['ok'])
        self.assertIn('Build failed', result['error'])
        self.assertIn('7', result['error'])
        self.assertNotIn('\x1b', result['error'])
        self.assertNotIn('GZR_TEST_PASS', result['error'])

    def test_timeout_reports_last_stage_and_real_diagnostic(self):
        path = self.log(text=SENTRY + '[CombatCheck] scheduled')
        output = f'0 Error(s)\n0 个错误\n{path}\nException: script.ps1:49\n | Timeout: {path}'
        result = summarize(output, 1, [KAI], self.root)
        self.assertIn('Timeout:', result['error'])
        self.assertIn('scheduled', result['error'])
        self.assertNotIn('sentry', result['error'])

    def test_failure_after_pass_uses_first_failing_log_not_sentry(self):
        first = self.log(text=SENTRY + PASS)
        second = self.log(BASE, SENTRY + '[CombatCheck] FAIL:\n实际伤害少 2 点' + 'x' * 500)
        output = f'{first}\n{marker(KAI, first)}\n{second}\nCombat failed: {second}'
        result = summarize(output, 1, [KAI, BASE, 'GuZhenRen/soul'], self.root)
        self.assertFalse(result['ok'])
        self.assertEqual(result['passed'], [KAI])
        self.assertEqual(result['logs'], [str(first), str(second)])
        self.assertIn(f'{second.name}:2: [CombatCheck] FAIL: 实际伤害少 2 点', result['error'])
        self.assertNotIn('sentry', result['error'])
        self.assertIn('GuZhenRen/soul', result['error'])
        self.assertLessEqual(len(result['error']), 400)

    def test_combat_evidence(self):
        for text in ('', 'PASS', 'quoted [CombatCheck] PASS', '[CombatCheck] PASSED',
                     PASS * 2, SENTRY + '[CombatCheck] scheduled',
                     PASS + '[CombatCheck] FAIL: stale', PASS + '[ERROR] GZR_KZB crashed',
                     PASS + '[INFO] [GZR_KZB] Selected GuZhenRen via game manifest.',
                     PASS + '[INFO] Found release_info.json at: D:/obj/compat-012345678a/release_info.json'):
            with self.subTest(text=text):
                result = summarize(marker(KAI, self.log(text=text)), 0, [KAI], self.root)
                self.assertFalse(result['ok'])
                self.assertEqual(result['passed'], [])
                self.assertTrue(result['error'])

    def test_duplicate_malformed_and_extra_cases(self):
        path = self.log()
        good = marker(KAI, path)
        for extra in (good, marker(BASE, path), marker(BASE, self.log(BASE)), 'GZR_TEST_PASS|oops', str(path)):
            with self.subTest(extra=extra):
                self.assertFalse(summarize(good + '\n' + extra, 0, [KAI], self.root)['ok'])
        self.assertFalse(summarize('', 0, [], self.root)['ok'])
        self.assertFalse(summarize(good, 0, [KAI, KAI], self.root)['ok'])

    def test_reject_mixed_runs(self):
        first = self.log()
        other = self.log(BASE, '[CombatCheck] FAIL: stale', run='fffffffffe')
        output = f'{first}\n{marker(KAI, first)}\n{other}\n{marker(BASE, other)}'
        result = summarize(output, 0, [KAI, BASE], self.root)
        self.assertFalse(result['ok'])
        self.assertEqual(result['logs'], [str(first)])
        self.assertNotIn('stale', result['error'])

    def test_canonical_regular_files_only(self):
        path = self.log()
        outside = self.root.parent / path.name
        outside.write_text('[CombatCheck] FAIL: outside', encoding='utf-8')
        for wrong in (outside, path.name, self.root / '..' / self.root.name / path.name,
                      self.log(BASE), self.log(run='not-a-guid'), self.log(run='bad')):
            with self.subTest(wrong=wrong):
                result = summarize(marker(KAI, wrong), 0, [KAI], self.root)
                self.assertFalse(result['ok'])
                self.assertEqual(result['logs'], [])
                self.assertNotIn('outside', result['error'])
        missing = self.root / 'compat-012345678a-MyGuZhenRen-arts.log'
        self.assertFalse(summarize(marker(KAI, missing), 0, [KAI], self.root)['ok'])
        missing.hardlink_to(outside)
        result = summarize(marker(KAI, missing), 0, [KAI], self.root)
        self.assertFalse(result['ok'])
        self.assertEqual(result['logs'], [])
        self.assertNotIn('outside', result['error'])
