"""Check registration, localized card identities and both rank states against the review."""
from collections import Counter
import json
from pathlib import Path
import re

root = Path(__file__).resolve().parents[1]

def read(path):
    return path.read_text(encoding='utf-8-sig')

def unique(pairs):
    assert len(pairs) == len(dict(pairs)), 'duplicate key'
    return dict(pairs)

def table(lang, name):
    return json.loads(read(root / 'localization' / lang / (name + '.json')), object_pairs_hook=unique)

def tokens(text):
    return Counter(re.findall(r'\{(\w+)', text))

zh, en = (table(lang, 'cards') for lang in ['zhs', 'eng'])
assert en.keys() <= zh.keys()
document = read(root / '逐卡校勘.md')
rows = re.findall(r'^\|([^|]+)\|([^|]+)\|([^|]+)\|$', document, re.M)
review = unique([(name, rank) for name, rank, note in rows if name not in ('牌名', '---') and note.strip()])
assert f'两版合计 {len(review)} 个卡牌身份' in document.splitlines()[0], 'Stale card count in review heading'

def rank_of(base, body):
    if base == 'ElementLuckCard':
        return re.search(r'override int Rank => (\d+);', read(root / 'src/Cards/ElementLuckPaths.cs'))[1]
    if base in ('AbstractBenMingGuCard', 'PathVitalGu'):
        return '本命'
    if base == 'ExtensionShaZhaoCardBase':
        declared = re.search(r'override int Rank => (\d+);', body)
        return declared[1] if declared else '—'
    if base in ('ThreeQiForm', 'SoulOrder', 'SoulDestiny', 'RetiredKillCard', 'PilgrimageChoice', 'ModCardTemplate'):
        return '—'
    if base in ('BoneGu', 'MetalGu', 'TemperedGu', 'WillGu'):
        return re.search(r'R\.\w+, (\d+)', body)[1]
    rank = re.search(r'int Rank => ([^;]+);', body)[1]
    if rank == '0':
        return '—'
    return re.sub(r'IsUpgraded \? (\d+) : (\d+)', r'\2→\1', rank)

seen = set()
audited = set()
source = read(root / 'src/Cards/ExtensionGuCardBase.cs')
for path in (root / 'src').rglob('*.cs'):
    for body in read(path).split('[RegisterCard(')[1:]:
        body = body.split('public abstract class')[0]
        name, base = re.search(r'public sealed class (\w+)(?:\(\))?\s*:\s*(\w+)', body).groups()
        stem = 'GZR_KZB_CARD_' + re.sub(r'(?<!^)(?=[A-Z])', '_', name).upper()
        assert stem not in seen, stem
        seen.add(stem)
        title = zh[stem + '.title']
        if base != 'ExtensionShaZhaoCardBase':
            audited.add(title)
        desc = zh[stem + '.description']
        assert title and desc and title in review, title
        assert (stem + '.title' in en) == (stem + '.description' in en), title
        if stem + '.title' in en:
            assert tokens(desc) == tokens(en[stem + '.description']), title
        rank = rank_of(base, body)
        expected = review[title].lstrip('设创')
        assert rank == expected, (title, rank, expected)
        adapted = (base in ('WillGu', 'BranchGu', 'ElementLuckCard') or
                   (base in ('OpeningCard', 'OpeningRoll', 'QiOpening') and rank != '—') or
                   bool(re.search(r'\b' + name + r'\b', source.split('var original =')[1].split('var tips =')[0])))
        assert review[title].startswith(('设', '创')) == adapted, title
        # These were techniques in the novel. Only the game assigns an Immortal Gu rank.
        if name in ('ShangQiXianGu', 'XiaQiXianGu'):
            assert review[title] == '设7' and name in source.split('var adapted =')[1].split('var tips =')[0], title
        if '仙蛊' in title or path.name == 'ZhouDaoXianGuCards.cs':
            assert all(int(n) >= 6 for n in rank.split('→')), title
        if 'AdditionalHoverTips =>' in body:
            assert 'base.AdditionalHoverTips' in body, title
variants = {'GZR_KZB_CARD_LANG_HUN_GU.description.' + variant for variant in ('kai', 'legacy')}
qi_vital = 'GZR_KZB_CARD_XIAO_JIA_ZI_QI_GU.'
qi_titles = {qi_vital + stage for stage in ('noviceTitle', 'immortalTitle')}
qi_prompt = 'GZR_KZB_CARD_HUA_QI_XIAN_GU.selectionScreenPrompt'
assert set(zh) == {stem + suffix for stem in seen for suffix in ('.title', '.description')} | variants | qi_titles | {qi_prompt}
for cards in (zh, en):
    forms = [cards[qi_vital + stage].strip() for stage in ('noviceTitle', 'title', 'immortalTitle')]
    assert all(forms) and len(set(forms)) == 3 and not any(tokens(name) for name in forms), forms
    assert cards[qi_prompt].strip() and not tokens(cards[qi_prompt]), qi_prompt
assert zh[qi_vital + 'noviceTitle'] == '小家子气蛊·初识'
assert zh[qi_vital + 'immortalTitle'] == '大家之气仙蛊'
for key in variants:
    assert tokens(zh[key]) == tokens(en[key]) == tokens(zh[key.rsplit('.', 1)[0]]), key
assert len(review) == len(seen) == len({zh[s + '.title'] for s in seen})
entries = []
in_lore = True
for line in read(root / 'docs/蛊虫原著对照.md').splitlines():
    if line.startswith('## 边界项'):
        in_lore = False
    if not line.startswith('|') or line.startswith(('|牌名|', '|---|')): continue
    title, *lore, evidence, source, old, result = line.strip('|').split('|')
    assert len(lore) == (3 if in_lore else 0) and all(v.strip() for v in lore), title
    assert evidence in ('原文明示', '仅见用例', '未核实'), title
    assert source and old and result and '建议' not in result, title
    if evidence != '未核实':
        assert re.search(r'\[[^\]]+\]\(https://[^\s)]+\)', source), title
    entries.append((title, evidence))
assert unique(entries).keys() == audited, 'Source audit mismatches registered cards'
print(f'PASS: {len(entries)} non-recipe cards with source or explicit uncertainty')
zh_tips, en_tips = (table(lang, 'card_keywords') for lang in ['zhs', 'eng'])
assert set(zh_tips) == set(en_tips)
assert zh_tips['GZR_KZB_PATH_QI.title'] == '气道' and en_tips['GZR_KZB_PATH_QI.title'].strip()
for key in ('GZR_KZB_CANON_QI_SAC.title', 'GZR_KZB_CANON_QI_SAC.description',
            'GZR_KZB_CANON_QI_DUKE.title', 'GZR_KZB_CANON_QI_DUKE.description',
            'GZR_KZB_QI_DUKE.contest', 'GZR_KZB_QI_DUKE.counter'):
    assert zh_tips[key].strip() and en_tips[key].strip(), key
assert {k for k in zh_tips if k.startswith('GU_ZHEN_REN_')} == {
    f'GU_ZHEN_REN_KEYWORD_{stem}_DAO.description'
    for stem in 'GUANG GU GU_CHONG JIN LU MU SHI TU TOU YAN ZHI YUN ZHOU'.split()}
for key in en_tips:
    assert tokens(zh_tips[key]) == tokens(en_tips[key]), key
for name in ('cards', 'card_selection', 'relics'):
    assert not any('蛊虫道' in s or 'Gu Worm Path' in s for lang in ('zhs', 'eng') for s in table(lang, name).values())
print(f'PASS: {len(seen)} cards, both rank states, {len(review)} review entries, {sum(k.endswith(".title") for k in en)} English pairs; others use Chinese fallback')
