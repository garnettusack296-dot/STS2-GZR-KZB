"""Offline checks of the skill runner. No remote calls, real batches or real credentials."""
from argparse import Namespace
from contextlib import redirect_stdout
import io
import json
from pathlib import Path
from tempfile import TemporaryDirectory
import unittest
from unittest.mock import patch

import repaint as runner


class SkillTests(unittest.TestCase):
    def setUp(self):
        tmp = TemporaryDirectory()
        self.addCleanup(tmp.cleanup)
        self.root = Path(tmp.name)
        self.plan = self.root / 'test.json'
        example = Path(__file__).resolve().parents[1] / 'examples/pilot.json'
        self.scenes = json.loads(example.read_text('utf8'))
        self.assertEqual(self.scenes, runner.art.SCENES)
        self.scenes['JinLongGu'] = '四爪金龙扑击。'
        self.plan.write_text(json.dumps(self.scenes), encoding='utf8')
        self.folder = self.root / runner.digest(b'test')[:16]
        self.enterContext(patch.object(runner, 'OUTPUT', self.root))
        self.enterContext(patch.dict('os.environ', {'ZHINIU_API_KEY': 'fixture-only'}, clear=True))
        self.edit = self.enterContext(patch.object(runner.art, 'edit', side_effect=self.mock_edit))
        self.enterContext(redirect_stdout(io.StringIO()))

    def mock_edit(self, name, row, model, endpoint, key):
        self.assertEqual(key, 'fixture-only')
        self.assertEqual(model, runner.art.MODEL)
        self.assertEqual(endpoint, 'https://ai.apizn.com/v1/images/edits')
        self.assertIn(self.scenes[name], row['prompt'])
        self.assertIn(runner.art.STYLE, row['prompt'])
        return (runner.art.SOURCE / (name + '.png')).read_bytes()

    def invoke(self, send=0, approved=False):
        runner.run(Namespace(plan=self.plan, send=send, approved=approved, interactive=False))

    def test_limits_and_resume(self):
        self.invoke()
        self.edit.assert_not_called()
        self.assertEqual(json.loads((self.folder / 'plan.json').read_text('utf8'))['model'], 'gpt-image-2.6-sunburst')
        with self.assertRaisesRegex(SystemExit, '试绘结果'):
            self.invoke(4, True)
        self.invoke(1)
        self.assertEqual(self.edit.call_count, 1)
        self.invoke(9)
        self.assertEqual(self.edit.call_count, 3)
        self.invoke(9, True)
        self.invoke(9, True)
        self.assertEqual(self.edit.call_count, 4)
        self.assertNotIn('fixture-only', (self.folder / 'plan.json').read_text('utf8'))

    def test_model_change_does_not_resend(self):
        with patch.object(runner.art, 'MODEL', 'gpt-image-2.5-sunburst'):
            self.invoke()
        plan = self.folder / 'plan.json'
        original = plan.read_bytes()
        with self.assertRaisesRegex(SystemExit, '模型'):
            self.invoke(1)
        self.assertEqual(plan.read_bytes(), original)
        self.edit.assert_not_called()

    def test_cached_bytes_and_changed_input(self):
        self.invoke()
        (self.folder / 'ChaYunGu.original').write_bytes((runner.art.SOURCE / 'ChaYunGu.png').read_bytes())
        self.invoke()
        self.assertTrue((self.folder / 'ChaYunGu.png').exists())
        self.scenes['ChaYunGu'] += '改稿'
        self.plan.write_text(json.dumps(self.scenes), encoding='utf8')
        with self.assertRaisesRegex(SystemExit, '有变动'):
            self.invoke(1)
        self.edit.assert_not_called()

    def test_failed_call_not_retried(self):
        self.edit.side_effect = TimeoutError()
        with self.assertRaisesRegex(SystemExit, 'TimeoutError'):
            self.invoke(2)
        with self.assertRaisesRegex(SystemExit, '状态不明'):
            self.invoke(2)
        self.assertEqual(self.edit.call_count, 1)

    def test_bad_roster(self):
        for text in ['{}', '{"../x":"a"}', '{"GuYiGu":"a","GuYiGu":"b"}', '{"JuLunGuang":"竖图"}']:
            self.plan.write_text(text, encoding='utf8')
            with self.assertRaises(SystemExit):
                self.invoke(1)
        self.edit.assert_not_called()


if __name__ == '__main__':
    unittest.main()
