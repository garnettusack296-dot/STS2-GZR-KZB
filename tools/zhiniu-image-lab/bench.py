"""Offline preflight and review. This script never obtains credentials or sends requests."""
import json
from pathlib import Path
from random import SystemRandom
import sys

from PIL import Image, ImageDraw, ImageFont

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
sys.path.insert(0, str(ROOT / '.agents/skills/gzr-gpt-art/scripts'))
import repaint as cards

OUT = ROOT / 'obj/dragon-five'
SLOTS = 'ABCDE'
MODELS = ['gpt-image-2', 'gpt-image-2.5-flare', 'gpt-image-2.5-sunburst',
          'gpt-image-2.6-flare', 'gpt-image-2.6-sunburst']
NAME = 'JinLongGu'


def prepare():
    row = cards.prepare(HERE / 'scene.json')[NAME]
    expected = dict(card=NAME, source=row['sha256'], prompt=row['prompt'], endpoint=cards.art.ENDPOINT)
    OUT.mkdir(parents=True, exist_ok=True)
    path = OUT / 'plan.json'
    if not path.exists():
        if any(OUT.iterdir()):
            sys.exit('目录有历史记录但没有清单，停止。')
        order = SystemRandom().sample(MODELS, len(MODELS))
        with path.open('x', encoding='utf8') as f:
            json.dump(dict(expected, slots=dict(zip(SLOTS, order))), f, indent=2, ensure_ascii=False)
    plan = json.loads(path.read_text('utf8'))
    slots = plan.pop('slots')
    if plan != expected or set(slots) != set(SLOTS) or sorted(slots.values()) != sorted(MODELS):
        sys.exit('底图、提示词、接口或型号变动，保留旧清单，停止。')
    print('金龙蛊 | 同题 5 款 | 仅离线核对 | 清单指纹', cards.digest(path.read_bytes()))
    return slots


def board(slots, reveal=False):
    normal, bold = (Path('C:/Windows/Fonts') / f for f in ('msyh.ttc', 'msyhbd.ttc'))
    canvas = Image.new('RGB', (1600, 1036), '#101722')
    draw = ImageDraw.Draw(canvas)
    def label(x, y, text, size, color='#F5F0E7', heavy=False, anchor='lm'):
        draw.text((x, y), text, fill=color, font=ImageFont.truetype(str(bold if heavy else normal), size), anchor=anchor)
    gold = '#F1BE6E'
    label(32, 46, '金龙蛊  /  ' + ('型号揭晓' if reveal else '五款模型盲选'), 31, heavy=True)
    label(1568, 47, '同一底图与提示词    ·    500 × 380 居中裁切    ·    每款一张', 19, '#BDCAD9', anchor='rm')
    for i, key in enumerate(['原图', *SLOTS]):
        x, y = 32 + (i % 3) * 518, 88 + (i // 3) * 444
        src = cards.art.SOURCE / f'{NAME}.png' if not i else OUT / f'{key}.png'
        with Image.open(src) as im:
            canvas.paste(im.convert('RGB'), (x, y))
        label(x + 1, y + 405, key, 24, gold, True)
        if reveal and i:
            label(x + 45, y + 405, slots[key], 21)
    draw.line((32, 973, 1568, 973), fill='#364355', width=1)
    label(32, 1001, '看点：蓝眼与红珠是否保留  /  龙身是否连贯  /  能否看清一次重撞  /  缩小后主体是否清楚', 19, '#BDCAD9')
    label(1568, 1001, '智纽请求型号，不代表上游引擎鉴定' if reveal else '先选 A–E，再看型号', 18, gold, anchor='rm')
    canvas.save(OUT / ('揭晓.png' if reveal else '盲选.png'))


def review(slots):
    source = cards.art.SOURCE / f'{NAME}.png'
    with Image.open(source) as ref:
        seen = {cards.digest(ref.convert('RGBA').tobytes()): '原图'}
    done = []
    for slot in SLOTS:
        raw = OUT / f'{slot}.original'
        sent = OUT / f'{slot}.sent'
        if not raw.exists():
            if sent.exists():
                print(slot, '请求结果待核实，不要重发')
            continue
        if not sent.exists():
            sys.exit(f'{slot} 缺少本批请求记录，请核对。')
        receipt = json.loads(sent.read_text('utf8'))
        if receipt['model'] != slots[slot] or receipt['plan'] != cards.digest((OUT / 'plan.json').read_bytes()):
            sys.exit(f'{slot} 请求与盲测清单不符。')
        cards.check_image(OUT, slot, seen)
        with Image.open(raw) as img:
            print(f'{slot}: {img.width}×{img.height} → 500×380，非重复，像素匹配')
            img.convert('RGB').save(OUT / f'{slot}-full.png')
        done.append(slot)
    print(f'已核对 {len(done)}/5，目录：{OUT}')
    if len(done) == len(SLOTS):
        board(slots)
        board(slots, reveal=True)


if __name__ == '__main__':
    review(prepare())
