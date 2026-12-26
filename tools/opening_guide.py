"""Make a portable copy of 万道开窍 with only this extension's own illustrations."""
import base64
from io import BytesIO
import json
from pathlib import Path
import re

from PIL import Image


ROOT = Path(__file__).resolve().parents[1]


def portable():
    page = (ROOT / 'docs/万道开窍.html').read_text(encoding='utf-8-sig')
    zh = json.loads((ROOT / 'localization/zhs/cards.json').read_text(encoding='utf-8-sig'))
    keys = re.findall(r'public sealed class (Start\w+)\(\)',
                      (ROOT / 'src/Cards/OpeningCatalog.cs').read_text(encoding='utf-8-sig'))
    if len(set(keys)) != 83 or len(keys) != 83:
        raise ValueError('开局卡面清单不完整')
    images = {}
    for key in keys:
        stem = re.sub(r'(?<!^)(?=[A-Z])', '_', key).upper()
        name = zh['GZR_KZB_CARD_' + stem + '.title']
        with Image.open(ROOT / f'assets/images/cards/{key}.png') as art, BytesIO() as data:
            if name in images or art.size != (500, 380):
                raise ValueError(key)
            art.convert('RGB').save(data, format='WEBP', quality=90, method=5)
            images[name] = 'data:image/webp;base64,' + base64.b64encode(data.getvalue()).decode('ascii')
    # The repository page uses relative links. Embed the same titles in the export
    # so the player can save just this file without the game's assets directory.
    start = page.index('const paintKeys=')
    end = page.index('function picture(', start)
    return page[:start] + 'const paint=' + json.dumps(images, ensure_ascii=False) + ';\n' + page[end:]


if __name__ == '__main__':
    version = json.loads((ROOT / 'GZR_KZB.json').read_text(encoding='utf-8-sig'))['version']
    output = ROOT / f'bin/万道开窍-v{version}-离线图鉴.html'
    output.parent.mkdir(exist_ok=True)
    output.write_text(portable(), encoding='utf-8')
    print(output)
