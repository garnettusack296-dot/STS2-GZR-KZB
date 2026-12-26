"""Check all 0.5 asset pairs and exported localization IDs, without starting the game."""
import argparse
from collections import Counter
import hashlib
import json
from pathlib import Path
import re
from PIL import Image

root = Path(__file__).resolve().parents[1]
parser = argparse.ArgumentParser()
parser.add_argument('--powers', action='store_true')
parser.add_argument('--deployed', type=Path)
parser.add_argument('--log', type=Path)
args = parser.parse_args()
log = args.log.read_text('utf8',errors='replace') if args.log else ''

def load(path):
    file = root/path
    if args.deployed:
        assert file.read_bytes() == (args.deployed/path).read_bytes(), path
    return file

def png(path,size):
    with Image.open(load(Path('assets/images')/path)) as image:
        image.load()
        assert image.size==size and image.mode=='RGBA' and image.getbbox(),path
        return image.copy()

def stem(value):return re.sub(r'(?<!^)(?=[A-Z])','_',value).upper()
tables = {(lang,table):json.loads(load(f'localization/{lang}/{table}.json').read_text('utf-8-sig'))
          for lang in ('zhs','eng') for table in ('cards','relics','card_selection','powers')}

def check(table,key):
    texts=[tables[lang,table][key] for lang in ('zhs','eng')]
    assert all(t.strip() and t.count('[gold]')==t.count('[/gold]') for t in texts),key
    assert Counter(re.findall(r'{[^}]+}',texts[0]))==Counter(re.findall(r'{[^}]+}',texts[1])),key

files = {'Cards/PathVitalCards':11,'Cards/ChiTieSheLiGu':1,'Shazhao/PathFinishers':12,
         'Relics/PathHeirlooms':12,'Recipes/PathRecipes':12,'Powers/LinkedLuckPower':1,
         'Relics/ShiDaoDiYun':1,'Powers/HuiChunPower':1,'Powers/SingleTriggerPowers':2,
         'Cards/SoulArts':9,'Cards/SoulBeasts':4,'Cards/SoulDestinies':5,'Shazhao/SoulFinishers':4,
         'Shazhao/SoulBeastMoves':3,'Recipes/SoulRecipes':7,'Relics/SoulSanctuaries':4,
         'Powers/SoulBeasts':3,'Powers/SoulForms':2,'Powers/CourtChallengePowers':2}
hashes=set()
for path,count in files.items():
    text=(root/'src'/(path+'.cs')).read_text('utf-8-sig')
    names=re.findall(r'public sealed class (\w+)',text)
    assert len(names)==count,path
    table='relics' if path.startswith(('Recipes','Relics')) else 'powers' if path.startswith('Powers') else 'cards'
    for name in names:
        key='GZR_KZB_'+table[:-1].upper()+'_'+stem(name)
        if args.log: assert f'{name} (id={key})' in log,name
        check(table,key+'.title');check(table,key+'.description')
        if table=='relics':
            check(table,key+'.flavor')
            img=png('relics/'+name+'.png',(128,128))
            outline=png('relics/outline/'+name+'.png',(128,128))
            assert outline.getchannel('A').tobytes()==img.getchannel('A').tobytes(),name
            if name.startswith('Recipe'):
                for slot in ('_CORE','_AUX'):check('card_selection','GZR_KZB_PATH_'+name[6:].upper()+slot)
        elif table=='powers':
            check(table,key+'.smartDescription');img=png('powers/'+name+'.png',(88,88));png('powers/'+name+'_p.png',(32,32))
        else:img=png('cards/'+name+'.png',(600,844) if path.startswith('Shazhao') else (500,380))
        digest=hashlib.sha256(img.tobytes()).digest();assert digest not in hashes,name
        hashes.add(digest)

# Test fixtures also apply parent-specific powers that aren't shipped by both mods.
sources='\n'.join(p.read_text('utf-8-sig') for p in (root/'src').rglob('*.cs') if not p.name.endswith('SmokeCheck.cs'))
powers=sorted(set(re.findall(r'(?:PowerCmd\.Apply|Grant|Give|Afflict)<(\w+Power)>',sources))-{'TPower','WolfPackPower'})  # parent-specific, checked by verify_parent.py
if args.log:assert f'[Lineage] {len(powers)} concrete power targets passed.' in log
if args.powers: print(','.join(powers))
else: print(f'PASS: {sum(files.values())} models, {len(hashes)} unique main images, bilingual text and 38 ingredient prompts')
