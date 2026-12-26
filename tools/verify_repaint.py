"""Offline regression: never touch real batches, ask for credentials or send image requests."""
from argparse import Namespace
from contextlib import redirect_stdout
from io import StringIO
import json
from pathlib import Path
from tempfile import TemporaryDirectory
from unittest.mock import patch

from PIL import Image
import repaint_paths as repaint


def report(*, pilot=False, stop=None):
    output = StringIO()
    args = Namespace(pilot=pilot, all=not pilot, interactive=False)
    with redirect_stdout(output):
        try:
            repaint.run(args)
        except SystemExit as exc:
            assert stop and stop in str(exc), exc
        else:
            assert stop is None, f'Expected stop: {stop}'
    return output.getvalue()


def check_model():
    rows = {n: {'title': n, 'sha256': 'fixture'} for n in repaint.PILOT}
    with (TemporaryDirectory() as folder, patch.object(repaint, 'OUT', Path(folder)),
          patch.object(repaint, 'plan', return_value=rows), patch.dict('os.environ', {'ZHINIU_API_KEY': 'fixture-only'}),
          patch.object(repaint, 'edit', side_effect=lambda n, *_: (repaint.SOURCE / f'{n}.png').read_bytes()) as edit):
        assert 'gpt-image-2.5-sunburst' in report(pilot=True)
        assert edit.call_count == len(rows)
        assert all(call.args[2] == 'gpt-image-2.5-sunburst' for call in edit.call_args_list)
        manifest = repaint.OUT / 'plan.json'
        snapshot = json.loads(manifest.read_text('utf8'))
        assert snapshot == {'model': 'gpt-image-2.5-sunburst', 'cards': rows}
        with patch.object(repaint, 'MODEL', 'future-model'):
            report(pilot=True, stop='旧批次')
        assert edit.call_count == len(rows)
        assert json.loads(manifest.read_text('utf8')) == snapshot

    with (TemporaryDirectory() as folder, patch.object(repaint, 'OUT', Path(folder)),
          patch.object(repaint, 'plan', return_value=rows), patch.object(repaint, 'edit') as edit):
        manifest = repaint.OUT / 'plan.json'
        manifest.write_text(json.dumps(rows), encoding='utf8')
        legacy = repaint.OUT / repaint.batch_version(rows, 'gpt-image-2')
        legacy.mkdir()
        report(pilot=True, stop='旧批次')
        assert json.loads(manifest.read_text('utf8')) == rows
        assert not (repaint.OUT / repaint.batch_version(rows)).exists()
        edit.assert_not_called()
    print('PASS: Sunburst requests and manifest, protected prior model and legacy batch')


def check():
    rows = {n: {'title': n, 'sha256': 'fixture'} for n in [*repaint.PILOT, 'Cached', 'Pending']}
    with (TemporaryDirectory() as folder, patch.object(repaint, 'OUT', Path(folder)),
          patch.object(repaint, 'plan', return_value=rows), patch.dict('os.environ', {'ZHINIU_API_KEY': ''}),
          patch.object(repaint, 'edit', side_effect=AssertionError('unexpected paid request')) as edit):
        dest = repaint.OUT / repaint.batch_version(rows)
        no_key = '未提供智纽令牌'
        assert '0/5 张，本次待处理 3 张（复用原图 0 张，需付费请求 3 张）' in report(pilot=True, stop=no_key)
        report(stop='--pilot')
        image = Image.new('RGBA', (500, 380), 'white')
        image.putpixel((0, 0), (0, 0, 0, 255))
        for name in repaint.PILOT:
            image.save(dest / f'{name}.png')
        image.save(dest / 'Cached.original', 'PNG')
        assert '3/5 张，本次待处理 2 张（复用原图 1 张，需付费请求 1 张）' in report(stop=no_key)
        image.save(dest / 'Pending.png')
        assert '4/5 张，本次待处理 1 张（复用原图 1 张，需付费请求 0 张）' in report()
        assert '5/5 张，本次待处理 0 张' in report()
        rows.pop('Pending')
        report(stop='卡牌名单已变')
        edit.assert_not_called()
    print('PASS: pilot, partial resume, cached original, completed batch, changed roster; no requests')


if __name__ == '__main__':
    check_model()
    check()
