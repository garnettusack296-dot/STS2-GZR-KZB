"""Scoped GZR_KZB edits. No API requests unless --send N is explicit."""
import argparse
import getpass
import hashlib
import io
import json
import os
from pathlib import Path
import re
import sys
import urllib.error

from PIL import Image, ImageOps

ROOT = Path(__file__).resolve().parents[4]
if not (ROOT / 'GZR_KZB.csproj').is_file():
    sys.exit('请使用 GZR_KZB 仓库内的技能副本。')
sys.path.insert(0, str(ROOT / 'tools'))
import repaint_paths as art

OUTPUT = ROOT / 'obj/gpt-card-art'
SIZE = (500, 380)


def unique(pairs):
    if len({k.casefold() for k, _ in pairs}) != len(pairs):
        sys.exit('清单有重复键，已停止。')
    return dict(pairs)


def digest(data):
    return hashlib.sha256(data).hexdigest()


def prepare(path):
    scenes = json.loads(path.read_text('utf-8-sig'), object_pairs_hook=unique)
    if not isinstance(scenes, dict) or not scenes:
        sys.exit('清单应为非空的「类名: 动作句」对象。')
    cards = json.loads((ROOT / 'localization/zhs/cards.json').read_text('utf-8-sig'))
    rows = {}
    for name, scene in scenes.items():
        if not re.fullmatch('[A-Za-z][A-Za-z0-9_]*', name) or not isinstance(scene, str) or not scene.strip():
            sys.exit('每项只接受卡牌类名和非空动作句。')
        key = 'GZR_KZB_CARD_' + re.sub(r'(?<!^)(?=[A-Z])', '_', name).upper()
        src = art.SOURCE / (name + '.png')
        if (key + '.title' not in cards or key + '.description' not in cards or not src.is_file()
                or src.resolve().parent != art.SOURCE.resolve()):
            sys.exit(f'{name}：找不到已配对的卡图和中文说明。')
        data = src.read_bytes()
        with Image.open(io.BytesIO(data)) as im:
            if (im.format != 'PNG' or im.size != SIZE or im.mode != 'RGBA'
                    or im.getchannel('A').getextrema() != (255, 255)):
                sys.exit(f'{name}：仅支持不透明 500×380 RGBA 横版卡图。')
        title = cards[key + '.title']
        effect = re.sub(r'\{[^}]+\}|\[/?\w+\]|\d+', '', cards[key + '.description'])
        prompt = f'{art.STYLE}\n主题：{title}。{scene.strip()}\n机制仅用来设计画面动势，禁止写字：{effect}'
        rows[name] = dict(title=title, sha256=digest(data), prompt=prompt)
    return rows


def check_image(folder, name, seen):
    raw = folder / (name + '.original')
    png = folder / (name + '.png')
    if not raw.is_file():
        if png.exists() or (folder / (name + '.pending')).exists():
            sys.exit(f'{name}：请求状态不明，先核对智纽用量及原图，停止重发。')
        return False
    if not png.exists():
        art.save_result(raw.read_bytes(), png)
    with Image.open(png) as card, Image.open(raw) as source:
        if card.format != 'PNG' or card.mode != 'RGBA' or card.size != SIZE:
            sys.exit(f'{name}：成品尺寸或格式异常。')
        expected = ImageOps.fit(source.convert('RGBA'), SIZE, method=Image.Resampling.LANCZOS)
        pixels = card.tobytes()
        if pixels != expected.tobytes():
            sys.exit(f'{name}：原始返回与缩图不匹配，需人工核图。')
        fingerprint = digest(pixels)
        if fingerprint in seen:
            sys.exit(f'{name} 与 {seen[fingerprint]} 的成图重复，需人工核图。')
        seen[fingerprint] = name
    return True


def run(args):
    print(f'生图模型：{art.MODEL}', flush=True)
    rows = prepare(args.plan)
    # A changed input must not silently start another paid batch.
    folder = OUTPUT / digest(args.plan.stem.casefold().encode())[:16]
    folder.mkdir(parents=True, exist_ok=True)
    plan = folder / 'plan.json'
    text = json.dumps(dict(model=art.MODEL, endpoint=art.ENDPOINT, cards=rows), ensure_ascii=False, indent=2)
    if plan.exists():
        if plan.read_text('utf8') != text:
            sys.exit(f'模型、接口、清单、原图或提示词有变动。请核对 {plan}，勿重复付费。')
    else:
        with plan.open('x', encoding='utf8') as f:
            f.write(text)
    print('批次目录：', folder, flush=True)
    seen = {}
    todo = [name for name in rows if not check_image(folder, name, seen)]
    print(f'成图 {len(seen)}/{len(rows)}；待处理：', '、'.join(rows[n]['title'] for n in todo) or '无')
    if not args.send or not todo:
        print('本次未发送请求。')
        return
    if args.approved and not seen:
        sys.exit('本批没有试绘结果，先不加 --approved 试绘。')
    allowed = list(rows) if args.approved else list(rows)[:3]
    selected = [n for n in todo if n in allowed][:args.send]
    if not selected:
        sys.exit('请先验收试绘结果。')
    print(f'将付费请求 {len(selected)} 张：{art.MODEL} → {art.ENDPOINT}', flush=True)
    key = os.getenv('ZHINIU_API_KEY')
    if not key and args.interactive and sys.stdin.isatty():
        key = getpass.getpass('本机输入智纽生图令牌（不显示、不保存，回车取消）：').strip()
    if not key:
        sys.exit('无可用令牌，未请求。')
    for i, name in enumerate(selected, 1):
        row = rows[name]
        if digest((art.SOURCE / (name + '.png')).read_bytes()) != row['sha256']:
            sys.exit(f'{name}：原图已变，停止。')
        print(f'[{i}/{len(selected)}] {name} · {row["title"]}', flush=True)
        marker = folder / (name + '.pending')
        marker.touch(exist_ok=False)
        try:
            data = art.edit(name, row, art.MODEL, art.ENDPOINT, key)
            marker.write_bytes(data)
            marker.rename(folder / (name + '.original'))
            check_image(folder, name, seen)
        except urllib.error.HTTPError as exc:
            sys.exit(f'{name}：HTTP {exc.code}，核对用量后再处理。')
        except Exception as exc:
            sys.exit(f'{name}：{type(exc).__name__}，保留现场，不自动重试。')
    print('本批请求已完成，待核图。未替换游戏资源。')


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('plan', type=Path, help='JSON {卡牌类名: 场景动作句}')
    parser.add_argument('--send', type=int, default=0, help='新增请求上限，默认 0')
    parser.add_argument('--approved', action='store_true', help='试绘验收后才可越过首三张')
    parser.add_argument('--interactive', action='store_true', help='允许本人在本机终端隐藏输入令牌')
    args = parser.parse_args()
    if args.send < 0:
        parser.error('--send 必须为非负整数')
    art.OUT.mkdir(parents=True, exist_ok=True)
    with art.batch_lock():
        run(args)
