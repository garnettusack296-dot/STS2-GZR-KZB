"""Check the Year Beast content, optionally including a deployed directory and startup log."""
import argparse
import json
import re
from pathlib import Path
from PIL import Image

ROOT = Path(__file__).resolve().parents[1]
parser = argparse.ArgumentParser()
parser.add_argument('--deployed', type=Path)
parser.add_argument('--log', type=Path)
args = parser.parse_args()


def unique(items):
    assert len(dict(items)) == len(items), 'Duplicate localization key'
    return dict(items)


def check(path):
    if args.deployed:
        assert path.read_bytes() == (args.deployed / path.relative_to(ROOT)).read_bytes(), path


tables = {}
for path in (ROOT / 'localization').glob('*/*.json'):
    check(path)
    tables[path.parent.name, path.stem] = json.loads(path.read_text('utf-8-sig'), object_pairs_hook=unique)

models = {
    'NianShouLinGu': ('cards', 'Block'),
    'NianShouTongGu': ('cards', 'Damage'),
    'ShangGuNianShouBian': ('cards', 'NianShouFormPower'),
    'NianShouFormPower': ('powers', 'Amount'),
    'RecipeShangGuNianShouBian': ('relics', None),
}
for model, (table, var) in models.items():
    stem = re.sub(r'(?<!^)(?=[A-Z])', '_', model).upper()
    key = 'GZR_KZB_' + table[:-1].upper() + '_' + stem
    for lang in ['zhs', 'eng']:
        entries = tables[lang, table]
        assert entries[key + '.title']
        desc = entries[key + '.description']
        assert re.findall(r'{(\w+)(?::diff\(\))?}', desc) == ([var] if var else []), desc
        if table == 'powers':
            assert entries[key + '.smartDescription'] == desc
        if table == 'relics':
            assert entries[key + '.flavor']
            for material in ['SCALE', 'EYE']:
                assert tables[lang, 'card_selection']['GZR_KZB_INGREDIENT_YEAR_' + material]
    if table == 'cards':
        variants = {'': (600, 844) if model.startswith('ShangGu') else (500, 380)}
    elif table == 'powers':
        variants = {'': (88, 88), '_p': (32, 32)}
    else:
        variants = {}
    for suffix, size in variants.items():
        path = ROOT / 'assets/images' / table / (model + suffix + '.png')
        check(path)
        with Image.open(path) as image:
            image.load()
            assert image.size == size and image.mode == 'RGBA', path
    if args.log:
        log = args.log.read_text('utf-8', errors='replace')
        assert f'{model} (id={key})' in log, key

check(ROOT / 'GZR_KZB.json')
if args.deployed:
    version = json.loads((ROOT / 'GZR_KZB.json').read_bytes())['version']
    for parent in ('GuZhenRen', 'MyGuZhenRen'):
        path = ROOT / 'compat' / f'GZR_KZB.{parent}.json'
        check(path)
        component = json.loads(path.read_bytes())
        assert component['id'] == path.stem and component['version'] == version and component['has_dll']
        assert {d['id'] for d in component['dependencies']} == {'GZR_KZB', parent}
    for path in ['GZR_KZB.dll', 'compat/GZR_KZB.GuZhenRen.dll', 'compat/GZR_KZB.MyGuZhenRen.dll']:
        assembly = (args.deployed / path).read_bytes()
        assert (ROOT / 'bin/Release' / path).read_bytes() == assembly, path
        for symbol in (b'AssemblyLoadContext', b'NativeLibrary', b'godotsharp_game_main_init'):
            assert symbol not in assembly, (path, symbol)
if args.log:
    assert re.search(r"Processed assembly 'GZR_KZB\.(?:My)?GuZhenRen': \d+ operation\(s\), \d+ succeeded, 0 failed", log)
print('PASS: 5 models, 5 PNGs, Chinese and English, recipe selections' + (', deployment' if args.deployed else '') + (', runtime registration' if args.log else ''))
