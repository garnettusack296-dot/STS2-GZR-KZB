"""Check regular path cards. Use --names to populate GZR_KZB_CHECK_CARDS for a smoke run."""
from collections import Counter
import argparse
import hashlib
import json
from pathlib import Path
import re
from PIL import Image
from verify_parent import check as check_parent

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
expected = dict(ShaDao=10, GuDao=5, JinDao=8, FengDao=9, GuangDao=3, TouDao=9,
                MuDao=9, TuDao=6, ShiDao=10, YunDao=8, LuDao=8, GuChongDao=9)
inherited = dict(KillingGu='ShaDao', MetalGu='JinDao', BoneGu='GuDao', LuckRollCard='YunDao',
                 RulePathCard='LuDao', WormPathCard='GuChongDao')
log = args.log.read_text('utf8', errors='replace') if args.log else ''
if args.log:
    parent = check_parent(log)
names, pictures, counts = [], set(), Counter()
for file in sorted((root / 'src/Cards').glob('*Paths.cs')):
    src = file.read_text('utf-8-sig')
    cards = re.split(r'\[RegisterCard\(typeof\(GuZhenRenCardPool\)\)\]', src)[1:]
    for body in cards:
        body = body.split('public abstract class')[0]
        name, base = re.search(r'public sealed class (\w+)(?:\(\))?\s*:\s*(\w+)', body).groups()
        assert name not in names and 'OnUpgrade(' in body, name
        names.append(name)
        tag = inherited.get(base) or re.search(r'Tags => \[GuZhenRenTags\.(\w+Dao)', body)[1]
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
if args.log:
    assert f'[CardCheck] {len(names)}/{len(names)} loaded, formatted, upgraded and illustrated.' in log
    assert "Tooltip factory failed for 'TouDaoDaoHenPower'" not in log
    path_count = 20 if parent == 'MyGuZhenRen' and 'MY_GU_ZHEN_REN_CARD_NU_LI_GU' not in log else 21
    card_count, vital_count = (201, 13) if parent == 'GuZhenRen' else (197, 12)
    for check in (f'{card_count} extension cards loaded with portraits and formatted text.',
                  '6 Human Path cards and 1 Refinement Path move passed.',
                  f'{vital_count} vital cards x 9 ranks and {path_count * 16} drafts passed.',
                  '19 recipes and moves passed; 35 extension recipes in workshop pool.',
                  '36 relics, linked luck and renewal passed.',
                  f'{path_count} heirloom filters and reward exclusions passed.'):
        assert '[Lineage] '+check in log, check
if args.names: print(','.join(names))
else: print('PASS:',len(names),'cards,',len(counts),'paths, bilingual text,',len(pictures),'unique portraits',
            '+ deployment' if args.deployed else '', '+ runtime' if args.log else '')
