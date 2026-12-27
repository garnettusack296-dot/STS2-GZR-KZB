"""Build the offline 万道升炼谱 from the two in-game RefineTree inventories.

    python -B tools/refine_atlas.py [--input obj/refine/tree.json] [--output book.html]

Only the inventory creates edges. The editorial notes below describe them, never
add recipes. An adjacent refine_cards.json adds the illustrated card guide.
No source tree, server, local storage or network is needed to read the book.
"""

import argparse
import base64
from io import BytesIO
import json
from pathlib import Path
import re

from PIL import Image


ROOT = Path(__file__).resolve().parents[1]
WORK = ROOT / 'obj/refine'
ART = ROOT / 'assets/images/cards'
CARDS = Path(__file__).with_name('refine_cards.json')
PARENTS = {'GuZhenRen': '原版', 'MyGuZhenRen': 'Kai 版'}
# ModSettingsPage.Paths. The trace gives the *source* tags, not the product's.
PATHS = {
    'light': '光道', 'refine': '炼道', 'kill': '杀道', 'wind': '风道', 'theft': '偷道',
    'food': '食道', 'human': '人道', 'gu': '杂项蛊', 'luck': '运道', 'rule': '律道', 'metal': '金道',
    'wood': '木道', 'earth': '土道', 'bone': '骨道', 'time': '宙道', 'change': '变化道',
    'wisdom': '智道', 'strength': '力道', 'blood': '血道', 'fire': '炎道', 'sword': '剑道',
    'soul': '魂道', 'enslavement': '奴道',
}

# Keep this allowlist in sync with RefinedBranchesA/B/C. Only these branches,
# WanJiao and immortal endpoints are marked unique, not every campfire product.
BRANCHES = {
    'DuanNianRenGu': '敌人生命不高于一半时先施易伤，否则先蓄意。',
    'LiFengDieGu': '先抽牌，再连击。抽到风道牌会多打一击。',
    'KongNangGu': '偷取格挡护身，没偷到就抽牌。',
    'ManZhanGu': '先防守，再增强下次攻击。进补越多，增伤越高，最多计三次。',
    'CaiJianGu': '格挡并抽牌，本场战斗中升级抽到的手牌。',
    'ZhuanFuGu': '攻击后有机会抽牌，失手则提高其他手牌的成功率。',
    'LiangYiChiGu': '攻击后暂时增加自身力量、削弱敌方力量。',
    'JinLinGu': '格挡并得金道道痕，已有格挡则抽牌。',
    'LingYaGu': '格挡并获得回春。',
    'CengLuanGu': '积土后攻击，原有积土则先得格挡。',
    'BaiGuZhenGu': '补足第一层骨道道痕，借自身荆棘增伤。',
    'LiuCaiGu': '得格挡和闪耀，从抽牌堆取一张光道攻击牌。',
    'DongShiGu': '推迟自身后患，催动敌方倒计时。',
    'HuanLinGu': '若有格挡，暂将变化道道痕转为金道道痕，再攻击。',
    'MingJingGu': '抽牌并保留首张，有智道道痕则多抽。',
    'TieJiGu': '连击两次，力量为正则改为三次。',
    'FeiXueGu': '先得血道道痕，再攻击。',
    'XinHuoDieGu': '群攻后施加焚烧。',
    'QueFengGu': '攻击后施加剑痕，目标原有剑痕则抽牌。',
    'MingDengGu': '格挡并得魂，出牌前已有魂压则抽牌。',
    'YuShouLingGu': '借魂兽、狼群和出战奴隶增伤。三者皆无则召来魂兽。',
}

# Notes follow 逐卡校勘.md, docs/蛊虫原著对照.md and PromotionRoutes.cs.
# Key by pair where a product has different traditions for different sources.
NOTES = {
    'YueMangGu': '原著需两只小光蛊，本作带一张即可。重在单次高伤。',
    'YueNiShang': '原著由月光蛊与玉皮蛊合炼。本作只换选中的那张，先防后攻。',
    'YueXuanGu': '原著以旋风蛊令月刃转弯，本作表现为绕过格挡。',
    'YueHenGu': '原著用痕石蛊延长射程，本作改用磐石蛊，命中后施加易伤。',
    'DouShuaiDengGu': '原著提及兜率花可升为兜率灯蛊。本作以保留新抽的牌表现储物。',
    'JianJiaoXianGu': '原著提出将杀招凝成仙蛊的设想。本作改为三连击后施加剑痕。',
    'BuGuaGuiXianGu': '原著提出凝蛊设想。本作化为即时格挡、抽牌与保留。',
    'BaiBaShiNuXianGu': '原著提出凝蛊设想。本作改为召来魂兽并群攻。',
    'WanWoXianGu': '原著有七转万我仙蛊。本作凝蛊后获得格挡，唤来我力虚影。',
    'WanJiao': '取自原著双仙蛊驱动万蛟的设想。本作只换所选仙蛊，另一张留下。',
    'YueNiShang>BaoYueGuangWangGu': '原著中此路可到五转。本作省去中间步骤，一次升炼即可。',
    'JinGangGu>JinZhongZhaoGu': '原著记有三转金罡蛊升为四转金钟罩蛊的路线。',
    'JiuChong>SiWeiJiuChong': '取自原著酒虫一脉。本作简化了用料。',
    'JiuChong>BaiChongJian': '原著中，白虫茧是酒虫升炼蒙汗蝶的过渡。此处只列游戏可选的步骤。',
    'SiWeiJiuChong>JiuYanJiuChong': '本作省去原著中的三转七香酒虫，直接升至九眼酒虫。',
}
PORTRAITS = set(BRANCHES) | {k.split('>')[-1] for k in NOTES} | set('''
    CuiHuoGu RongCaiGu FengXiangGu JingLianGu WenLuGu NingCuiGu LengCuiGu DingHuoGu
    BaiZhanBuDaiGu XuanFengGu PanShiGu JiuChong JinGangGu DouShuaiHua
'''.split())


def inventory(path):
    raw = json.loads(path.read_text(encoding='utf-8-sig'))
    if not isinstance(raw, list) or not raw:
        raise ValueError('请先准备非空的实机升炼清单。')
    unique = {}
    for n, row in enumerate(raw, 1):
        try:
            if row['parent'] not in PARENTS:
                raise ValueError('本体名称不符')
            edge = {'parent': row['parent']}
            for key in ('source', 'result', 'sourceId', 'resultId', 'catalyst'):
                value = row[key]
                if not isinstance(value, str) or (key != 'catalyst' and not value.strip()):
                    raise ValueError(f'{key} 应为文字')
                edge[key] = value.strip()
            for key in ('sourceRank', 'resultRank'):
                edge[key] = int(row[key])
            if not isinstance(row['paths'], list) or any(p not in PATHS for p in row['paths']):
                raise ValueError(f"不认识的主材流派：{row['paths']!r}")
            edge['paths'] = sorted(set(row['paths']))
            # Replaying a run must not inflate the route count.
            identity = (edge['parent'], edge['sourceId'], edge['resultId'], edge['catalyst'])
            if unique.setdefault(identity, edge) != edge:
                raise ValueError(f'同一条路线的牌名、转数或流派不一致：{identity}')
        except (KeyError, TypeError, ValueError) as exc:
            raise ValueError(f'第 {n} 条：{exc}') from exc
    return list(unique.values())


def catalogue(path):
    cards = json.loads(path.read_text(encoding='utf-8-sig'))
    if not isinstance(cards, list) or len(cards) != 60:
        raise ValueError('新牌图鉴应收录 60 张牌。')
    seen = set()
    for n, card in enumerate(cards, 1):
        if not isinstance(card, dict) or not all(isinstance(card.get(k), str) for k in
                ('id', 'title', 'kind', 'type', 'text', 'plus', 'how')):
            raise ValueError(f'新牌第 {n} 项的资料不完整。')
        key = card['id']
        if not re.fullmatch(r'[A-Za-z][A-Za-z0-9]*', key) or key in seen:
            raise ValueError(f'新牌第 {n} 项的插画名无效或重复：{key}')
        if card['kind'] not in ('本命', '炉火', '常规', '杀招', '升炼', '化蛊') or not isinstance(card.get('cost'), int):
            raise ValueError(f'请核对 {key} 的类别或费用。')
        seen.add(key)
    return cards


def portrait(name, width):
    # Names are from PORTRAITS or a validated card identifier, never a path.
    with Image.open(ART / f'{name}.png') as original:
        image = original.convert('RGB')
        image.thumbnail((width, width), Image.Resampling.LANCZOS)
        buffer = BytesIO()
        image.save(buffer, 'JPEG', quality=85, optimize=True)
    return 'data:image/jpeg;base64,' + base64.b64encode(buffer.getvalue()).decode('ascii')


def build(edges, cards=()):
    ids = {e[k] for e in edges for k in ('sourceId', 'resultId')}
    # Both sections share the same embedded portrait. Older route-only cards
    # need a small stamp, while the gallery shows the entire painting.
    art = {c['id']: portrait(c['id'], 470) for c in cards}
    for name in sorted((ids & PORTRAITS) - art.keys()):
        art[name] = portrait(name, 188)
    data = dict(edges=edges, names=PARENTS, paths=PATHS, branches=BRANCHES, notes=NOTES, art=art, cards=cards)
    # HTML parses a script end tag even in a JSON string. Escape before insertion;
    # the reader uses textContent, not HTML interpolation, for all inventory text.
    payload = json.dumps(data, ensure_ascii=False, separators=(',', ':')).translate({
        ch: f'\\u{ch:04x}' for ch in (38, 60, 62, 0x2028, 0x2029)
    })
    return HTML.replace('@@COVER@@', portrait('ShengLianGu', 500)).replace('@@BOOK@@', payload)


HTML = r'''<!doctype html>
<html lang="zh-CN">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width,initial-scale=1">
<meta http-equiv="Content-Security-Policy" content="default-src 'none'; img-src data:; style-src 'unsafe-inline'; script-src 'unsafe-inline'; base-uri 'none'; form-action 'none'">
<title>万道升炼谱 · 蛊真人扩展包</title>
<style>
:root {
  color-scheme:light; --desk:#e8dcc1; --paper:#fff9e9; --wash:#f5ecd6; --ink:#2c291e;
  --soft:#655b48; --rule:#cebb91; --red:#983b23; --jade:#18584f; --active:#1c5148;
  --gold:#ffda90; --song:"STKaiti","KaiTi","Kaiti SC","Songti SC","Noto Serif CJK SC","SimSun",serif;
}
:root.night {
  color-scheme:dark; --desk:#141c1d; --paper:#222d2d; --wash:#2d3a39; --ink:#fff3d4;
  --soft:#d1c7b1; --rule:#635e50; --red:#ffab83; --jade:#8ce2c8; --active:#285c52;
}
* {box-sizing:border-box}
body {margin:0;color:var(--ink);background:radial-gradient(ellipse at top,#b87b3427,transparent 75%),var(--desk);
  font:16px/1.6 "PingFang SC","Microsoft YaHei","Noto Sans CJK SC",sans-serif;min-height:100vh}
main,header {width:min(1150px,95%);margin:auto}
button,input,select {font:inherit;color:inherit;min-width:0;border-radius:6px}
button,select,summary {cursor:pointer;touch-action:manipulation}
button {background:transparent;border:1px solid transparent;padding:6px 11px;line-height:1.45}
button:disabled {opacity:.42;cursor:default}
button:not(:disabled):hover,select:hover {border-color:var(--red);color:var(--red)}
:focus-visible {outline:3px solid #d9822d;outline-offset:2px}
[hidden] {display:none!important}
h1,h2,h3,p {margin:0}
h1,h2,h3,.face,.seal,.glyph {font-family:var(--song);font-weight:bold;line-height:1.25}
.line {display:flex;align-items:center;gap:10px;flex-wrap:wrap}
.spread {justify-content:space-between}
.muted,small {color:var(--soft);font-size:14px}
.ink {color:var(--red)}
.banner {background:#192829;box-shadow:0 4px 16px #24150022;border-bottom:3px solid #ac7535}
header {position:relative;isolation:isolate;padding:24px 12px;color:#fff4d9;overflow:hidden}
header:before {content:"";position:absolute;z-index:-1;inset:0 4% 0 auto;width:43%;
  background:linear-gradient(90deg,#192829,transparent 30% 67%,#192829),url("@@COVER@@") center 48%/cover}
h1 {font-size:clamp(32px,4.4vw,49px);letter-spacing:.1em;text-shadow:0 2px 5px #0007}
.seal {color:#fff0c4;font-size:16px;writing-mode:vertical-rl;letter-spacing:3px;transform:rotate(-4deg);
  background:#963d26;padding:4px 4px 2px;border:3px double #e1ae6b;border-radius:4px}
header p {color:var(--gold);font-size:14px;letter-spacing:.09em;margin-top:5px}
#light {color:#fff1d6;background:#192829cc;border-color:#c89751;font-size:14px;padding:8px 12px}
#light:hover {color:var(--gold);border-color:var(--gold)}
.rules {margin:18px 0 16px;display:flex;align-items:baseline;gap:8px 22px;flex-wrap:wrap;font-size:15px}
.rules strong {color:var(--red)}
.rules details {flex:1;min-width:186px;color:var(--soft)}
summary {color:var(--jade);font-weight:bold;white-space:nowrap}
.rules details[open] {flex-basis:100%}
.rules ul {padding-left:1.4em;margin:6px 0}
.book {display:grid;grid-template-columns:310px minmax(0,1fr);background:var(--paper);border:1px solid var(--rule);
  border-radius:10px;box-shadow:0 12px 32px #26190013,0 4px 0 var(--wash),0 5px 0 var(--rule);overflow:hidden}
aside {padding:22px 18px;background:var(--wash);border-right:1px solid var(--rule);min-width:0}
.switch,.filters {display:flex;gap:6px}
.switch {background:var(--paper);padding:4px;border:1px solid var(--rule);border-radius:8px}
.switch button {flex:1;font-weight:bold;padding:8px 2px}
button[aria-pressed=true],button[aria-current=true],button[aria-pressed=true]:hover,button[aria-current=true]:hover {
  background:var(--active);color:#fff4d9;border-color:var(--active)}
.filters {margin:12px 0;gap:10px}
.filters label {display:block;flex:2;color:var(--soft);font-size:14px}
.filters label+label {flex:3}
select,input {display:block;margin-top:4px;padding:9px 8px;background:var(--paper);color:var(--ink);
  border:1px solid var(--rule);width:100%;height:43px;font-size:16px}
input {padding-left:12px}
input::placeholder {color:var(--soft);opacity:1}
.pager {display:flex;align-items:center;gap:6px;font-size:14px;color:var(--soft)}
.pager button {border-color:var(--rule);height:36px;width:36px;font:22px/1 sans-serif;padding:0}
.shelf {margin:14px 0 10px}
#choices {display:grid;gap:4px}
#choices button {display:flex;align-items:center;justify-content:space-between;text-align:left;gap:4px;
  overflow-wrap:anywhere;min-height:41px;border-bottom-color:var(--rule)}
#choices small {color:inherit;opacity:.92;white-space:nowrap}
#choices .alternative {color:var(--jade);border:1px solid var(--jade);justify-content:center}
#page {padding:24px 26px;min-width:0;scroll-margin:12px}
.quick {color:var(--soft);font-size:14px;gap:6px}
.quick button,.back {color:var(--jade);border-color:var(--rule);padding:6px 10px}
.back {font-size:14px}
.heading {display:flex;align-items:center;gap:16px;margin:22px 0 6px;overflow-wrap:anywhere}
.heading h2 {font-size:clamp(28px,3vw,37px);margin:3px 0;color:var(--ink)}
.caption {color:var(--red);font-size:14px;font-weight:bold;letter-spacing:.12em}
.medallion {display:grid;place-items:center;flex:none;width:80px;height:80px;background:var(--wash);border-radius:50%;
  border:4px double var(--rule);overflow:hidden;color:var(--jade);font-size:42px}
.medallion img {height:100%;width:100%;object-fit:cover}
.section {display:flex;align-items:center;gap:12px;margin:18px 0 14px;font-size:16px;color:var(--jade)}
.section:after {content:"";height:1px;flex:1;background:var(--rule)}
#routes {display:grid;grid-template-columns:repeat(2,minmax(0,1fr));gap:13px}
.route {position:relative;display:flex;flex-direction:column;gap:10px;padding:15px;border:1px solid var(--rule);
  border-radius:7px;background:linear-gradient(135deg,#c3944a0b,transparent 50%),var(--paper);overflow-wrap:anywhere}
.route .line {flex-wrap:nowrap;gap:12px}
.face {font-size:24px;letter-spacing:.03em}
.picture {width:84px;aspect-ratio:25/19;border:1px solid var(--rule);padding:2px;border-radius:5px;object-fit:cover;flex:none}
.glyph {display:grid;place-items:center;font-size:26px;width:50px;height:50px;color:var(--jade);border:3px double var(--rule);border-radius:50%;flex:none}
.material {font-size:15px;background:var(--wash);border-radius:4px;padding:6px 9px;color:var(--jade)}
.material strong {color:var(--red)}
.note {font-size:14px;line-height:1.65;color:var(--soft)}
.note b {color:var(--red);margin-right:6px}
.route button {width:100%;margin-top:auto;border-top:1px solid var(--rule);border-radius:0;padding:9px 0 0;
  color:var(--jade);text-align:left;font-weight:bold;font-size:15px}
.route button:after {content:"›";float:right;line-height:20px;font-size:22px}
.route button:before {content:"";position:absolute;inset:0}
.route:focus-within,.route:hover {border-color:var(--jade);box-shadow:0 3px 12px #1d392918}
#leaves {justify-content:center;margin-top:16px}
#empty {padding:42px 0}
#empty p {margin:15px 0}
#reset {background:var(--active);color:#fff4d9}
footer {display:flex;gap:4px 20px;justify-content:space-between;flex-wrap:wrap;margin:20px 0 32px;color:var(--soft);font-size:14px}
#chapters {margin:16px 0 12px;max-width:368px}
#chapters button {letter-spacing:.04em}
#album {margin-bottom:36px;padding:20px;background:var(--paper);border-radius:10px;border:1px solid var(--rule);box-shadow:0 4px 0 var(--wash),0 5px 0 var(--rule)}
#finder {margin:0;flex:1 1 235px;max-width:400px}
#kinds {display:flex;flex-wrap:wrap;gap:6px}
#kinds button,.jump {border:1px solid var(--rule);color:var(--jade);font-size:15px}
#kinds button[aria-pressed=true] {color:#fff4d9;border-color:var(--active)}
.album-body {display:grid;grid-template-columns:minmax(0,1.5fr) minmax(0,1fr);gap:24px;margin-top:16px}
#plates {display:grid;grid-template-columns:repeat(4,minmax(0,1fr));gap:13px 10px;margin-top:14px}
.plate {padding:4px 4px 5px;border:1px solid var(--rule);background:var(--wash);font-weight:bold;text-align:center;overflow-wrap:anywhere}
.plate img,#painting {display:block;width:100%;object-fit:contain;border-radius:4px}
.plate img {aspect-ratio:25/19;margin-bottom:5px}
.plate span {font-size:15px}
#entry {background:var(--wash);padding:14px;border:1px solid var(--rule);border-radius:8px;scroll-margin-top:10px;overflow-wrap:anywhere}
#painting {margin:0 auto 14px;max-width:470px;max-height:420px}
#entry h2 {font-size:28px;color:var(--ink);margin:5px 0 10px}
#entry p {white-space:pre-line;line-height:1.65}
#entry p+p {margin-top:10px}
#entry b {color:var(--jade);margin-right:8px}
#entry .upgrade b {color:var(--red)}
#cross {margin-top:14px;gap:6px}
#cross:empty {display:none}
.jump {background:var(--paper)}
#noCards {margin:28px 0 8px}
#noCards button {margin-left:8px}
.heading .jump {margin-left:auto;font-size:14px}
@media(max-width:980px) {
  .book {grid-template-columns:275px minmax(0,1fr)}
  aside,#page {padding:16px}
  .picture {width:65px}
  .route {padding:12px}
  .face {font-size:21px}
  .route .line {gap:8px}
  .album-body {grid-template-columns:minmax(0,1.25fr) minmax(0,1fr);gap:14px}
  #plates {gap:8px}
  .plate span {font-size:14px}
}
@media(max-width:820px) {
  .book {display:block}
  aside {border:none;border-bottom:1px solid var(--rule)}
  #choices {grid-template-columns:repeat(3,minmax(0,1fr))}
  #choices button {justify-content:center;padding:5px;text-align:center;background-color:var(--paper);border:1px solid var(--rule)}
  #choices button[aria-current=true] {background:var(--active)}
  #choices .alternative {grid-column:1/-1}
  #choices small {display:none}
  .filters {margin:8px 0}
  .shelf {margin:8px 0}
  .rules {margin:12px 0;gap:4px 12px}
  header {padding:16px 4px}
  header:before {width:48%;right:0;opacity:.65}
  header p {text-shadow:0 1px 3px #000;letter-spacing:.02em}
  #album {padding:12px}
  #finder {max-width:none}
  .album-body {display:block;margin-top:12px}
  #entry {margin-top:14px}
  #plates {grid-template-columns:repeat(3,minmax(0,1fr));gap:8px;margin-top:10px}
  #kinds {gap:4px}
  #kinds button {padding:7px;font-size:14px}
  #chapters {margin:10px 0;max-width:none}
  .heading {flex-wrap:wrap}
  .heading .jump {padding:7px}
}
@media(max-width:570px) {
  #routes {grid-template-columns:1fr}
  .route {gap:8px}
  .picture {width:84px}
  .face {font-size:24px}
  .medallion {width:60px;height:60px;font-size:31px}
  #page,aside {padding:12px}
  .heading {margin-top:14px;gap:10px}
  .section {margin:12px 0}
  .rules {font-size:14px}
  .quick {gap:4px}
  .quick button {padding:6px}
  #light {padding:7px}
  h1 {letter-spacing:.04em}
  .seal {font-size:13px}
}
@media(max-width:355px) {
  h1 {font-size:28px}
  header p {font-size:12px;letter-spacing:0}
  header.line {gap:4px}
  #light {padding:6px 4px;font-size:13px}
}
</style>
</head>
<body>
<div class="banner"><header class="line spread">
  <div><div class="line"><span class="seal">炼道</span><h1>万道升炼谱</h1></div>
  <p>蛊真人扩展包　·　0.15.0　/　低费兼修</p></div>
  <button id="light"></button>
</header></div>
<main>
  <nav id="chapters" class="switch" hidden aria-label="选择篇章">
    <button id="roadTab" aria-pressed="true">篝火升炼</button>
    <button id="albumTab" aria-pressed="false">图鉴 · 60 张</button>
  </nav>
  <section id="road" aria-label="篝火升炼">
  <div class="rules">
    <div><strong>单人方源 · 篝火选「升炼」</strong>　成功占 1 次篝火行动，取消不消耗。<br>
    只换选中的 1 张主材，辅材留在牌组。主材已升级时，能升级的成品也会升级。</div>
    <details><summary>为什么有些牌不能炼？</summary>
      <ul>
        <li>不用专修炼道。先选主材，再选成品；有辅材要求时，牌组里须另有那张牌。</li>
        <li>只能选自己牌组里可移除、未附魔的牌。本命蛊、蛊屋、虚影、复制牌都不能作主材。</li>
        <li>普通路线只收未标转数或一至五转的合适牌。升级可能改变转数；特定杀招凝蛊和双仙蛊炼万蛟另算。</li>
        <li>本局禁用的成品不会出现。各流派专属分支、万蛟、六转及以上的成品和升级能成仙蛊的普通成品，牌组里已有这张牌就不能再炼。</li>
        <li>这里列的是可走的路线，不是本局现有选项。转数按未升级牌面列出；查来路不是把成品拆回材料。</li>
      </ul>
    </details>
  </div>
  <noscript>请在浏览器里打开本册，并允许页面运行脚本，即可离线查牌。</noscript>
  <div class="book">
    <aside aria-label="选牌查谱">
      <div class="switch"><button id="source">有主材 · 查去向</button><button id="result">想炼成 · 查来路</button></div>
      <div class="filters">
        <label>本体<select id="parent"></select></label>
        <label>主材流派<select id="path"></select></label>
      </div>
      <input id="query" type="search" placeholder="搜牌名、拼音或首字母" aria-label="搜牌名、拼音或首字母" autocomplete="off" maxlength="60">
      <div class="line spread shelf"><span class="muted" id="count"></span><div class="pager" id="index"></div></div>
      <div id="choices"></div>
    </aside>
    <section id="page" aria-label="升炼路线">
      <div class="line spread"><div class="quick line" id="quick"></div><button class="back" id="back" hidden>↶ 上一步</button></div>
      <div id="empty" hidden><h2>这页没找到</h2><p id="hint"></p><button id="reset">重新选牌</button></div>
      <div id="detail">
        <div id="heading" class="heading" aria-live="polite"></div>
        <h3 id="title" class="section"></h3>
        <div id="routes"></div>
        <div class="pager" id="leaves"></div>
      </div>
    </section>
  </div>
  <footer><span id="total"></span><span>原著线索仅说明出处；用料、转数与效果以游戏为准。</span></footer>
  </section>
  <section id="album" aria-label="卡牌图鉴" hidden>
    <p class="muted">想把 3 费留给主修？选「常规」搜「0费」，看 13 张不靠升炼蛊也能用的牌。费用按基础牌面筛选。</p>
    <div class="line spread">
      <input id="finder" type="search" autocomplete="off" maxlength="60" aria-label="搜索图鉴" placeholder="搜牌名、拼音、效果或费用，如「0费」">
      <div id="kinds" role="group" aria-label="牌的类别"></div>
    </div>
    <div class="album-body" id="albumBody">
      <div id="sheets">
        <div class="line spread"><strong id="found" class="ink" aria-live="polite"></strong><div class="pager" id="sheetsPager"></div></div>
        <div id="plates"></div>
      </div>
      <article id="entry" aria-live="polite">
        <img id="painting" alt="">
        <div class="line spread"><strong class="ink" id="stats"></strong><div class="pager" id="flip"></div></div>
        <h2 id="cardName"></h2>
        <div id="rulesText"></div>
        <div class="line" id="cross"></div>
      </article>
    </div>
    <p id="noCards" hidden>没找到这张牌，试试其他名字或类别。<button class="jump" id="clearCards">查看全部</button></p>
  </section>
</main>
<script type="application/json" id="book">@@BOOK@@</script>
<script>
'use strict';
const $ = id => document.getElementById(id);
const {edges, names, paths, branches, notes, art, cards} = JSON.parse($('book').textContent);
const own = (o,k) => Object.prototype.hasOwnProperty.call(o,k) ? o[k] : '';
const other = role => role === 'source' ? 'result' : 'source';
const compact = matchMedia('(max-width:820px)');
const samples = ['YueGuangGu','JiuChong','CuiHuoGu','WanJiao'];
const trail = [];
const state = {role:'source', id:'YueGuangGu', page:0};
const pageSize = 6;
function make(tag, text, cls) {
  const n = document.createElement(tag);
  if (text) n.textContent = text;
  if (cls) n.className = cls;
  return n;
}
function button(label, action, cls) {
  const b = make('button',label,cls);
  b.onclick = action;
  return b;
}
function pager(el, current, count, go, label) {
  el.replaceChildren();
  el.hidden = count < 2;
  if (el.hidden) return;
  const prev = button('‹', () => go(current-1)), next = button('›', () => go(current+1));
  prev.disabled = !current;
  next.disabled = current >= count-1;
  prev.setAttribute('aria-label',label+'上一页');
  next.setAttribute('aria-label',label+'下一页');
  el.append(prev, make('span',`${current+1} / ${count}`), next);
}
function theme(dark) {
  document.documentElement.classList.toggle('night',dark);
  $('light').textContent = dark ? '切换日间' : '切换夜间';
}
theme(matchMedia('(prefers-color-scheme:dark)').matches);
$('light').onclick = () => theme(!document.documentElement.classList.contains('night'));
for (const [id,label] of Object.entries(names)) {
  if (edges.some(e => e.parent === id)) $('parent').add(new Option(label,id));
}
function filterPaths(selected) {
  const tags = new Set(edges.filter(e => e.parent === $('parent').value).flatMap(e => e.paths));
  $('path').replaceChildren(new Option('全部流派',''));
  for (const [id,label] of Object.entries(paths)) if (tags.has(id)) $('path').add(new Option(label,id));
  $('path').value = tags.has(selected) ? selected : '';
}
filterPaths('');
const clean = s => s.normalize('NFKC').toLowerCase().replace(/[\s·・，。_+\-]/g,'');
function score(name, id, q) {
  if (!q) return 1;
  const words = [clean(name),clean(id),clean(id.replace(/[^A-Z]/g,''))];
  if (words.includes(q)) return 5;
  if (words.some(w => w.startsWith(q))) return 4;
  if (words.some(w => w.includes(q))) return 3;
  for (const word of words) {
    let i=0;
    for (const letter of word) if (letter === q[i]) i++;
    if (i === q.length) return 2;
  }
  return 0;
}
function group(rows, role, q) {
  const groups = new Map();
  for (const row of rows) {
    const id = row[role+'Id'], name = row[role];
    if (!groups.has(id)) groups.set(id,{id,name,rows:[],score:score(name,id,q)});
    groups.get(id).rows.push(row);
  }
  const priority = id => samples.includes(id) ? samples.indexOf(id) : samples.length;
  return [...groups.values()].filter(g => g.score).sort((a,b) => b.score-a.score ||
    priority(a.id)-priority(b.id) || a.name.localeCompare(b.name,'zh-CN'));
}
function step(role,id) {
  trail.push({...state, path:$('path').value, query:$('query').value});
  if (trail.length > 40) trail.shift();
  $('path').value = $('query').value = '';
  choose(role,id,true);
}
function choose(role,id,scroll=false) {
  Object.assign(state,{role,id,page:0});
  draw();
  if (scroll && (compact.matches || $('page').getBoundingClientRect().top < 0)) $('page').scrollIntoView();
}
$('back').onclick = () => {
  const {path,query,...saved} = trail.pop();
  $('path').value=path; $('query').value=query;
  Object.assign(state,saved);
  draw();
};
$('parent').onchange = () => {
  trail.length=0;
  filterPaths($('path').value);
  choose(state.role,state.id);
};
$('path').onchange = () => choose(state.role,state.id);
$('query').oninput = () => choose(state.role,'');
for (const role of ['source','result']) $(role).onclick = () => choose(role,state.id);
$('reset').onclick = () => {
  $('query').value=$('path').value='';
  choose('source','YueGuangGu');
};
function stamp(id,name,large) {
  const uri = own(art,id);
  const mark = make('div',uri ? '' : Array.from(name)[0],large ? 'medallion' : 'glyph');
  mark.setAttribute('aria-hidden','true');
  if (!uri) return mark;
  const img = make('img'); img.alt=''; img.src=uri;
  if (large) {mark.append(img); return mark;}
  img.className='picture';
  return img;
}
function rank(n) {return n>0 ? ('一二三四五六七八九'[n-1] || n)+'转' : '';}
function tags(row) {return row.paths.map(p => paths[p]).join('、');}
function limit(row) {
  return own(branches,row.resultId) || row.resultId==='WanJiao' || row.resultRank>=6 ? '已有则不可再炼' : '';
}
function route(row, all) {
  const role=state.role, next=other(role), id=row[next+'Id'], name=row[next];
  const card=make('article','','route'), top=make('div','','line'), label=make('div');
  const branch=own(branches,row.resultId);
  label.append(make('h3',name,'face'));
  const extra = [rank(row[next+'Rank']), next==='source' ? tags(row) : limit(row)].filter(Boolean);
  if (extra.length) label.append(make('div',extra.join(' · '),'muted'));
  top.append(stamp(id,name,false),label);
  const cost=make('div','','material');
  if (row.catalyst) cost.append('辅材：',make('strong',row.catalyst),' · 保留');
  else cost.textContent='无需辅材';
  const note=own(notes,row.sourceId+'>'+row.resultId) || own(notes,row.resultId);
  const desc=make('p','','note');
  desc.append(make('b',branch ? '扩展原创' : note ? '原著线索' : '游戏改编'));
  if (branch || note) desc.append(branch || note);
  const onward=all.some(e => e[role+'Id']===id);
  const action=role==='source' ? (onward ? '继续升炼' : '查它的来路') : (onward ? '再往前查' : '查它的去向');
  const link=button(action,() => step(onward ? role : next,id));
  link.setAttribute('aria-label',name+' · '+action);
  card.append(top,cost,desc,link);
  return card;
}
function draw() {
  const role=state.role, forward=role==='source', q=clean($('query').value), path=$('path').value;
  const all=edges.filter(e => e.parent===$('parent').value);
  const scoped=all.filter(e => !path || e.paths.includes(path));
  const matches=group(scoped,role,q);
  const aux=!matches.length && q ? scoped.filter(e => e.catalyst && score(e.catalyst,'',q)) : [];
  if (aux.length) matches.push(...group(aux,role,''));
  const current=matches.find(g => g.id===state.id) || matches[0];
  const size=compact.matches ? 3 : 8;
  const at=Math.floor(matches.indexOf(current)/size);
  state.id=current ? current.id : '';
  for (const r of ['source','result']) $(r).setAttribute('aria-pressed',String(r===role));
  $('count').textContent=aux.length ? '按辅材找到' : `${forward?'主材':'成品'} · ${matches.length} 种`;
  $('total').textContent=`${names[$('parent').value]} · 收录 ${all.length} 条升炼路线`;
  $('back').hidden=!trail.length;
  $('quick').replaceChildren(make('span','试查'));
  for (const id of samples) {
    const r=all.find(e => e.sourceId===id) || all.find(e => e.resultId===id);
    if (!r) continue;
    const mode=r.sourceId===id ? 'source' : 'result';
    $('quick').append(button(r[mode],() => step(mode,id)));
  }
  $('choices').replaceChildren();
  pager($('index'),at,Math.ceil(matches.length/size),n => choose(role,matches[n*size].id),'牌名');
  $('empty').hidden=!!current;
  $('detail').hidden=!current;
  if (!current) {
    const alt=group(scoped,other(role),q);
    if (alt.length) {
      const label=forward ? '改查来路' : '改查去向';
      $('choices').append(button(`${label} · ${alt.length} 种`,() => choose(other(role),alt[0].id,true),'alternative'));
      $('hint').textContent=`换个方向试试？选「${label}」可找到${alt[0].name}。`;
    } else $('hint').textContent='试试少输几个字，或将主材流派切回「全部流派」。';
    return;
  }
  for (const g of matches.slice(at*size,(at+1)*size)) {
    const item=button(g.name,() => choose(role,g.id,true));
    item.setAttribute('aria-current',String(g===current));
    item.append(make('small',`${g.rows.length} 条`));
    $('choices').append(item);
  }
  const heading=make('div'), first=current.rows[0];
  const info=[rank(first[role+'Rank']),forward ? tags(first) : limit(first),aux.length ? '辅材：'+first.catalyst : ''].filter(Boolean);
  heading.append(make('div',forward ? '所选主材' : '想炼的成品','caption'),make('h2',current.name),make('div',info.join(' · '),'muted'));
  $('heading').replaceChildren(stamp(current.id,current.name,true),heading);
  if (cards.some(c => c.id===current.id)) $('heading').append(button('看牌面',() => showAlbum(current.id),'jump'));
  const rows=current.rows;
  $('title').textContent=(forward ? '可炼成' : '可用主材')+` · ${rows.length} 种`;
  const start=state.page*pageSize;
  $('routes').replaceChildren(...rows.slice(start,start+pageSize).map(r => route(r,all)));
  pager($('leaves'),state.page,Math.ceil(rows.length/pageSize),n => {
    state.page=n; draw(); $('heading').scrollIntoView({block:'start'});
  },'路线');
}
// The illustrated catalogue is independent of both parent inventories. A link
// back to a route always uses the selected edition, never a guessed recipe.
const album = {kind:'全部', id:''};
function chapter(showCards) {
  $('road').hidden=showCards;
  $('album').hidden=!showCards;
  $('roadTab').setAttribute('aria-pressed',String(!showCards));
  $('albumTab').setAttribute('aria-pressed',String(showCards));
}
function showAlbum(id) {
  chapter(true);
  if (id) {
    $('finder').value='';
    album.kind='全部';
    album.id=id;
  }
  drawAlbum();
  if (id) (compact.matches ? $('entry') : $('chapters')).scrollIntoView();
}
function drawAlbum() {
  const q=clean($('finder').value);
  const byCost=/^\d+费$/.test(q);
  const list=cards.filter(c => album.kind==='全部' || c.kind===album.kind)
    .map(c => ({card:c, score:byCost ? Number(`${c.cost}费`===q) :
      score(c.title,c.id,q) || Number(clean([c.type,c.kind,c.text,c.plus,c.how].join(' ')).includes(q))}))
    .filter(item => item.score).sort((a,b) => b.score-a.score).map(item => item.card);
  const at=Math.max(0,list.findIndex(c => c.id===album.id)), card=list[at];
  const size=compact.matches ? 6 : 12;
  const index=Math.floor(at/size);
  function open(n, focus) {
    album.id=list[n].id;
    drawAlbum();
    if (compact.matches && focus) $('entry').scrollIntoView();
  }
  for (const b of $('kinds').children) b.setAttribute('aria-pressed',String(b.textContent===album.kind));
  $('noCards').hidden=!!card;
  $('albumBody').hidden=!card;
  if (!card) return;
  album.id=card.id;
  $('found').textContent=`${album.kind} · ${list.length} 张`;
  pager($('sheetsPager'),index,Math.ceil(list.length/size),n => open(n*size,false),'图鉴');
  $('plates').replaceChildren();
  for (const [i,c] of list.slice(index*size,(index+1)*size).entries()) {
    const tile=button('',() => open(index*size+i,true),'plate');
    const image=make('img'); image.src=art[c.id]; image.alt='';
    tile.setAttribute('aria-current',String(c.id===card.id));
    tile.append(image,make('span',c.title));
    $('plates').append(tile);
  }
  $('painting').src=art[card.id];
  $('painting').alt=card.title+'插画';
  $('stats').textContent=`${card.kind} · ${card.type} · ${card.cost} 费`;
  $('cardName').textContent=card.title;
  pager($('flip'),at,list.length,n => open(n,false),'图鉴');
  $('rulesText').replaceChildren();
  for (const [label,text,cls] of [['效果',card.text,''],['升级',card.plus,'upgrade'],['获取',card.how,'']]) {
    if (!text) continue;
    const line=make('p','',cls);
    line.append(make('b',label),text);
    $('rulesText').append(line);
  }
  $('cross').replaceChildren();
  for (const role of ['result','source']) {
    if (!edges.some(e => e.parent===$('parent').value && e[role+'Id']===card.id)) continue;
    const label=role==='result' ? '查升炼来路' : '查升炼去向';
    $('cross').append(button(label,() => { chapter(false); step(role,card.id); $('page').scrollIntoView(); },'jump'));
  }
  if (compact.matches) $('cross').append(button('回到选牌',() => $('chapters').scrollIntoView(),'jump'));
}
if (cards.length) {
  $('chapters').hidden=false;
  $('roadTab').onclick=() => chapter(false);
  $('albumTab').onclick=() => showAlbum();
  $('finder').oninput=() => { album.id=''; drawAlbum(); };
  for (const kind of ['全部',...new Set(cards.map(c => c.kind))]) {
    $('kinds').append(button(kind,() => { album.kind=kind; album.id=''; drawAlbum(); }));
  }
  $('clearCards').onclick=() => { $('finder').value=''; album.kind='全部'; album.id=''; drawAlbum(); };
}
compact.addEventListener('change',() => { draw(); if (!$('album').hidden) drawAlbum(); });
draw();
</script>
</body>
</html>'''


def main():
    parser = argparse.ArgumentParser(description='从实机升炼清单生成单文件《万道升炼谱》')
    parser.add_argument('--input', type=Path, default=WORK / 'tree.json')
    parser.add_argument('--cards', type=Path, help='另选新牌资料，默认在脚本旁寻找 refine_cards.json')
    parser.add_argument('--output', type=Path, default=WORK / '万道升炼谱.html')
    args = parser.parse_args()
    try:
        if args.output.suffix.lower() not in ('.htm', '.html') or args.output.resolve() == args.input.resolve():
            raise ValueError('请为查询册另选一个 .html 文件名。')
        edges = inventory(args.input)
        cards = catalogue(args.cards or CARDS) if args.cards or CARDS.exists() else []
        html = build(edges, cards)
        args.output.parent.mkdir(parents=True, exist_ok=True)
        args.output.write_text(html, encoding='utf-8')
    except (OSError, ValueError) as exc:
        parser.error(str(exc))
    totals = '，'.join(f"{label} {sum(e['parent'] == key for e in edges)} 条" for key, label in PARENTS.items())
    print(f'{args.output}（{totals}，新牌 {len(cards)} 张，{args.output.stat().st_size // 1024} KiB）')


if __name__ == '__main__':
    main()
