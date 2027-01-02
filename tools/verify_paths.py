"""Check regular path cards. Use --names to populate GZR_KZB_CHECK_CARDS for a smoke run."""
from collections import Counter
import argparse
import hashlib
import json
from pathlib import Path
import re
from PIL import Image
from verify_parent import CARD_COUNTS, check as check_parent

root = Path(__file__).resolve().parents[1]
parser = argparse.ArgumentParser()
parser.add_argument('--names', action='store_true')
parser.add_argument('--deployed', type=Path)
parser.add_argument('--log', type=Path)
args = parser.parse_args()

def unique(pairs):
    assert len(dict(pairs)) == len(pairs), 'duplicate localization key'
    return dict(pairs)

def checked(path):
    if args.deployed:
        assert path.read_bytes() == (args.deployed / path.relative_to(root)).read_bytes(), path
    return path

tables = [json.loads(checked(root / 'localization' / lang / 'cards.json').read_text('utf-8-sig'),
                     object_pairs_hook=unique) for lang in ['zhs', 'eng']]
expected = dict(ZhiDao=4, LiDao=1, JianDao=1, GuDao=5, JinDao=8, FengDao=9, GuangDao=7, TouDao=10,
                MuDao=10, TuDao=6, ShiDao=11, YunDao=21, LuDao=21, GuChongDao=5, RenDao=8,
                QiDao=20)  # Fifteen Gu and five fragments; Red Iron checked separately
inherited = dict(WillGu='ZhiDao', MetalGu='JinDao', BoneGu='GuDao', LuckRollCard='YunDao',
                  RulePathCard='LuDao', WormPathCard='GuChongDao', HumanCard='RenDao', ElementLuckCard='YunDao',
                  QiCard='QiDao')
log = args.log.read_text('utf8', errors='replace') if args.log else ''
if args.log:
    parent = check_parent(log)
names, pictures, counts = [], set(), Counter()
qi_cards = root / 'src/Cards/QiCards.cs'
qi_expansion = root / 'src/Cards/QiExpansion.cs'
qi_openings = []
for file in sorted([*(root / 'src/Cards').glob('*Paths.cs'), root / 'src/Cards/RuleParity.cs',
                    root / 'src/Cards/JieXianGu.cs', qi_cards, qi_expansion]):
    src = file.read_text('utf-8-sig')
    if file == qi_cards:
        assert re.search(r'\bclass QiCard\b(?:(?!\bclass\b).)*?Tags\s*=>\s*\[ExpansionDaoTags\.QiDao\]', src, re.S), file
    cards = re.split(r'\[RegisterCard\(typeof\(GuZhenRenCardPool\)\)\]', src)[1:]
    for body in cards:
        body = body.split('public abstract class')[0]
        name, base = re.search(r'public sealed class (\w+)(?:\(\))?\s*:\s*(\w+)', body).groups()
        if file == qi_cards and base != 'QiCard':
            if base == 'QiOpening':
                qi_openings.append(name)
            else:
                assert (name, base) == ('XiaoJiaZiQiGu', 'PathVitalGu'), name
            continue
        if file == qi_expansion:
            assert base == 'QiCard', name
        if base == 'QiCard':
            rank = int(re.search(r'int Rank => (\d+);', body)[1])
            assert (rank == 0) == name.endswith('Fragment'), (name,rank)
        assert name not in names and 'OnUpgrade(' in body, name
        names.append(name)
        tag = inherited.get(base) or re.search(r'Tags => \[GuZhenRenTags\.(\w+Dao)', body)[1]
        if base == 'WillGu':
            assert re.search(r'public abstract class WillGu\b[^}]*Tags => \[GuZhenRenTags\.ZhiDao\]', src), name
        counts[tag] += 1
        key = 'GZR_KZB_CARD_' + re.sub(r'(?<!^)(?=[A-Z])', '_', name).upper()
        if args.log: assert f'{name} (id={key}) -> {parent}CardPool' in log, key
        variables = []
        for table in tables:
            assert table[key+'.title'].strip(), name
            desc = table[key+'.description']
            assert desc.strip() and desc.count('[gold]') == desc.count('[/gold]'), name
            variables.append(Counter(re.findall(r'{(\w+)(?::diff\(\))?}',desc)))
        assert variables[0] == variables[1], (name, variables)
        for var in variables[0]:
            assert var in body or (var == 'Damage' and 'Hit(' in body) or (var == 'Block' and 'Guard(' in body), (name, var)
        path = checked(root / 'assets/images/cards' / (name + '.png'))
        with Image.open(path) as im:
            assert im.size == (500, 380) and im.mode == 'RGBA' and im.format == 'PNG', name
            digest = hashlib.sha256(im.tobytes()).digest()
            assert digest not in pictures and im.getbbox(), name
            pictures.add(digest)
assert counts == expected, counts

# Starters are separate from the ordinary path cards above. Cross-check the actual
# class lists against the player's chart, not just two copies of a registration count.
def check_openings():
    catalog = (root / 'src/Cards/OpeningCatalog.cs').read_text('utf-8-sig')
    recipes = (root / 'src/Core/OpeningDecks.cs').read_text('utf-8-sig')
    chart = (root / 'docs/本命开局牌谱.md').read_text('utf-8-sig')
    models = re.findall(r'public sealed class (Start\w+)\(\) : Opening(?:Card|Roll)\(', catalog)
    assert len(models) == len(set(models)) == 83, 'expected 77 shared starters and 6 version-specific starters'
    assert set(qi_openings) == {'StartQiFist','StartQiPalm','StartQiGuard','StartQiBreath'}, qi_openings
    models.extend(qi_openings)
    assert len(models) == len(set(models)) == 87, 'expected 81 shared starters and 6 version-specific starters'
    titles = {'Gu.YueGuangGu': '月光蛊', 'Gu.YuPiGu': '玉皮蛊', 'Gu.XiaoGuangGu': '小光蛊'}
    for name in models:
        key = 'GZR_KZB_CARD_' + re.sub(r'(?<!^)(?=[A-Z])', '_', name).upper()
        assert all(t[key + '.title'].strip() and t[key + '.description'].strip() for t in tables), name
        titles[name] = tables[0][key + '.title']
        img = checked(root / 'assets/images/cards' / (name + '.png'))
        with Image.open(img) as im:
            assert im.size == (500,380) and im.format == 'PNG', name
            art = im.convert('RGBA')
            assert art.getchannel('A').getextrema() == (255,255), name
            digest = hashlib.sha256(art.tobytes()).digest()
            assert digest not in pictures, name
            pictures.add(digest)
        if args.log:
            excluded = {'StartPack','StartHunt','StartWhistle'} if parent == 'MyGuZhenRen' else {'StartWatch','StartSpare','StartSnare'}
            assert (f'{name} (id={key}) -> {parent}CardPool' in log) == (name not in excluded), key
    expected_decks = unique(re.findall(r'^\| \[([^\]]+)\]\(#[a-z]+\) \| [^|]+ \| ([^|]+?) \|',chart,re.M))
    # The historical chart is frozen. New starter compositions live in tests.
    expected_decks['杀蛊'] = '逼命×1、追斩×1、冲肩×1、取签×1、敛杀×1、石皮蛊×1、铁皮蛊×1、穿林×1、定杀心×1'
    expected_decks['小家子气蛊'] = '拳气×2、冲掌×2、凝罡×2、石皮蛊×2、调息×1'
    rows = re.findall(r'=> // [^\n]+ · (\S+)\s+\[([^\]]+)\]', recipes)
    assert len(rows) == len(expected_decks) == 24, 'missing Vital Gu starting deck'
    used = set()
    for vital,body in rows:
        ids = re.findall(r'C<([\w.]+)>\(\)',body)
        assert len(ids) == 9, vital
        used.update(ids)
        actual = Counter(titles[name] for name in ids)
        written = Counter({name: int(n) for name,n in re.findall(r'([^、×]+)×(\d+)',expected_decks.pop(vital))})
        assert actual == written, (vital,actual,written)
    assert used == set(titles), 'orphaned starter'

check_openings()
if args.log:
    assert f'[CardCheck] {len(names)}/{len(names)} loaded, formatted, upgraded and illustrated.' in log
    assert "Tooltip factory failed for 'TouDaoDaoHenPower'" not in log
    assert "Tooltip factory failed for 'QiDaoDaoHenPower'" not in log
    path_count = 22 if parent == 'MyGuZhenRen' and 'MY_GU_ZHEN_REN_CARD_NU_LI_GU' not in log else 23
    vital_count = 15 if parent == 'GuZhenRen' else 14
    for check in (f'{CARD_COUNTS[parent]} extension cards loaded with portraits and formatted text.',
                  '19 Human Path cards and 7 Refinement Path moves passed.',
                  f'{vital_count} vital cards x 9 ranks and {path_count * 16} drafts passed.',
                  '30 recipes and moves passed; 59 extension recipes in workshop pool.',
                  '53 legacy + 66 field + 12 realm relics, linked luck and renewal passed.',
                  f'{path_count} heirloom filters and reward exclusions passed.'):
        assert '[Lineage] '+check in log, check
if args.names: print(','.join(names))
else: print('PASS:',len(names),'regular cards, 87 starters / 24 decks,',len(counts),'regular paths, bilingual text,',len(pictures),'unique portraits',
            '+ deployment' if args.deployed else '', '+ runtime' if args.log else '')
