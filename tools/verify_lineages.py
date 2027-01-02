"""Check lineage and refinement assets and exported localization IDs offline."""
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

def png(path,size,opaque=False):
    with Image.open(load(Path('assets/images')/path)) as image:
        image.load()
        assert image.size==size and image.getbbox(),path
        if opaque:
            assert image.mode in ('RGB','RGBA') and image.convert('RGBA').getchannel('A').getextrema()==(255,255),path
            return image.convert('RGBA')
        assert image.mode=='RGBA',path
        return image.copy()

def stem(value):return re.sub(r'(?<!^)(?=[A-Z])','_',value).upper()
tables = {(lang,table):json.loads(load(f'localization/{lang}/{table}.json').read_text('utf-8-sig'))
          for lang in ('zhs','eng') for table in ('cards','relics','card_selection','powers')}

def check(table,key,conditional=False):
    texts=[tables[lang,table][key] for lang in ('zhs','eng')]
    assert all(t.strip() and t.count('[gold]')==t.count('[/gold]') for t in texts),key
    assert all(r'\n' not in t for t in texts), f'double-escaped newline: {key}'
    # A localized conditional has different prose in its two branches.
    pattern = r'{(\w+(?::\w+)?)' if conditional else r'{[^}]+}'
    assert Counter(re.findall(pattern,texts[0]))==Counter(re.findall(pattern,texts[1])),key

files = {'Cards/PathVitalCards':11,'Cards/ChiTieSheLiGu':1,'Shazhao/PathFinishers':12,
         'Relics/PathHeirlooms':12,'Recipes/PathRecipes':17,'Powers/LinkedLuckPower':1,
         'Shazhao/HumanMoves':3,'Powers/HumanPowers':2,
         'Shazhao/LightMoves':2,'Powers/LightMovePowers':2,'Powers/LightFlowPowers':2,
         'Powers/RuleLimits':2,'Powers/RuleOffense':3,
         'Cards/StolenMoves':3,'Powers/SnatchedHitPower':1,'Powers/ThiefDenPower':1,
         'Powers/WindFlowPower':1,'Powers/EarthGuardPower':1,
         'Cards/BoneArms':1,'Powers/BoneShellPower':1,
          'Cards/MetalForge':1,'Powers/SpareLuckPower':1,'Powers/WoodPowers':2,'Powers/AftertastePower':1,
          'Powers/StoredLuckPower':1,'Powers/ElementLuckPowers':5,'Powers/SpendLuckPowers':2,
         'Relics/ShiDaoDiYun':1,'Powers/HuiChunPower':1,'Powers/SingleTriggerPowers':2,
         'Cards/SoulArts':9,'Cards/SoulBeasts':5,'Cards/SoulDestinies':5,'Shazhao/SoulFinishers':4,
         'Shazhao/SoulBeastMoves':3,'Recipes/SoulRecipes':7,'Relics/SoulSanctuaries':4,
          'Powers/SoulBeasts':3,'Powers/SoulForms':2,'Powers/CourtChallengePowers':2}
refining = {'Cards/RefinementVital':3, 'Cards/RefinementBasics':12, 'Cards/RefinementArts':8,
            'Cards/MoonLineage':5, 'Cards/CondensedGu':5, 'Cards/RefinedBranchesA':7,
            'Cards/RefinedBranchesB':7, 'Cards/RefinedBranchesC':7, 'Shazhao/RefinementMoves':6,
            'Recipes/RefinementRecipes':6, 'Powers/RefinementPowers':3}
files.update(refining)
breakthrough = {'Cards/SuiXinLianGu':1, 'Cards/ShanBengDiLie':1,
                'Shazhao/XinJinHuoChuan':1, 'Shazhao/TouDeGuangYin':1,
                'Powers/SuiXinLianGuPower':1, 'Powers/ShanBengDiLiePower':1,
                'Powers/XinJinHuoChuanPower':1, 'Recipes/BreakthroughRecipes':2}
files.update(breakthrough)
files.update({'Powers/RuleSequencePowers':4})
check('powers', 'GZR_KZB_POWER_RULE_LINK_POWER.refund')
files.update({'Cards/JieXianGu':1, 'Shazhao/QianJie':1, 'Recipes/RecipeQianJie':1, 'Powers/QianJieSealPower':1})
for purpose in 'PICK COST REPLAY AIM NONE BLOCKED JIE_SELF JIE_ENEMY SELF ENEMY PURGE UPGRADE DRAW DISCARD EXHAUST ATTACK STRENGTHEN GUARD AFFLICT STATUS HEAL SUMMON ESCAPE'.split():
    check('card_selection', 'GZR_KZB_UNRAVEL_'+purpose)
files.update({'Cards/RuleParity':5, 'Powers/RuleParityPowers':5, 'Relics/TribulationLedger':1,
              'Recipes/RecipeYiRuoShengQiang':1, 'Shazhao/YiRuoShengQiang':1})
files.update({'Cards/PilgrimageChoices':4, 'Cards/SpentGuMaterial':1, 'Relics/AscensionSeal':1, 'Relics/MarketLetter':1})
qi = {'Cards/QiCards':16, 'Shazhao/QiMoves':6, 'Recipes/QiRecipes':6, 'Core/QiInheritance':2,
      'Powers/QiDaoDaoHenPower':1, 'Powers/QiCardPowers':4, 'Powers/QiMovePowers':1,
      'Relics/QiLands':2, 'Relics/TwoMillionQi':1,
      'Cards/QiExpansion':9, 'Shazhao/QiLegacyMoves':2, 'Recipes/QiLegacyRecipes':2, 'Core/QiHarvest':2,
      'Powers/QiImmortals':3, 'Powers/BreathlessPower':1, 'Relics/QiHarvest':1, 'Relics/QiHeirlooms':6}
files.update(qi)
files.update({'Shazhao/SanQiGuiLai':1, 'Cards/ThreeQiForms':3, 'Powers/ThreeQiPowers':3, 'Recipes/RecipeSanQiGuiLai':1})
duke = png('monsters/LongGong.png', (1752,1019))
alpha = duke.getchannel('A')
left,top,right,feet = alpha.getbbox()
assert alpha.getextrema() == (0,255) and 0 < left < 80 and 0 < top < 90 and 1680 < right < 1752 and 990 < feet < 1019, 'Long Gong: check transparency, horns, tail and feet'
assert all(alpha.getpixel(xy)>220 for xy in [(977,190),(980,300),(615,255),(1350,255),(1000,977)]), 'Long Gong: check painted landmarks'
for key in ('OPEN', 'HEAL', 'NO_HEAL', 'BACKLASH', 'HIT', 'FRIENDLY', 'SEALED'):
    check('card_selection', 'GZR_KZB_SAN_QI_'+key)
for lang in ('zhs','eng'):
    tables[lang,'card_keywords']=json.loads(load(f'localization/{lang}/card_keywords.json').read_text('utf-8-sig'))
for tip in ('FORMS','FINISH','SEALED','DUKE'):
    for field in ('title','description'): check('card_keywords','GZR_KZB_CANON_SAN_QI_'+tip+'.'+field)
pile = png('ui/QiSeaPile.png', (256,256))
assert pile.getchannel('A').getextrema() == (0,255), 'Qi Sea: transparent pile icon missing'
avatar = png('characters/QiSeaAncestor.png', (1086,1448))
alpha_min, alpha_max = avatar.getchannel('A').getextrema()
assert alpha_min == 0 and alpha_max > 0, 'Qi Sea Ancestor needs a transparent background and visible artwork'
assert min(avatar.getpixel((895, 290))) > 230, 'Qi Sea Ancestor: check palm aim against QiAvatarView.Orb'
for lang in ('zhs','eng'):
    for table in ('events','rest_site_ui'):
        tables[lang,table]=json.loads(load(f'localization/{lang}/{table}.json').read_text('utf-8-sig'))
events={k for k in tables['zhs','events'] if k.startswith('GZR_KZB_EVENT_')}
assert events == {k for k in tables['eng','events'] if k.startswith('GZR_KZB_EVENT_')}
event_titles = {k for k in events if k.endswith('.title') and '.pages.' not in k}
assert {'GZR_KZB_EVENT_QI_TIDE.title', 'GZR_KZB_EVENT_QI_ECHO.title', 'GZR_KZB_EVENT_QI_HARVEST.title'} <= event_titles
assert len([k for k in events if not k.startswith('GZR_KZB_EVENT_QI_')])>66 and len(event_titles)==13+16+16
portraits=set()
for family,start in [('Realms',1),('Trails',17)]:
    body='\n'.join(p.read_text('utf-8-sig') for p in (root/'src/Events'/family).glob('*.cs'))
    entries=re.findall(r'public sealed class GzrKzbEvent(\w+)\(\)\s*:\s*(?:Trail|Realm)Event\((\d+)\)',body)
    assert sorted(int(i) for _,i in entries)==list(range(start,start+16)),(family,entries)
    for name,scene in entries:
        key='GZR_KZB_EVENT_'+stem(name)
        assert key+'.title' in event_titles and key+'.pages.INITIAL.description' in events,key
        portrait=png(f'events/Journey{int(scene):02d}.png',(750,570),True)
        portraits.add(hashlib.sha256(portrait.tobytes()).digest())
assert len(portraits)==32,'event illustration reused'
for key in tables['zhs','events']:
    if key.startswith('GZR_KZB_TRAIL_'):check('events',key)

# Every new relic has a distinct silhouette. Check both the originals and the
# staged mod; a fallback resource with the right dimensions is not a pass.
silhouettes=set()
for idx in range(1,79):
    file=f'Wonder{idx:02d}.png'
    icon=png('relics/'+file,(128,128))
    outline=png('relics/outline/'+file,(128,128))
    alpha=icon.getchannel('A').tobytes()
    assert alpha == outline.getchannel('A').tobytes() and alpha not in silhouettes,file
    assert outline.convert('RGB').getextrema()==((255,255),)*3,file
    silhouettes.add(alpha)
for obj in ('Portal','Purse','Scale','Map','Cash','Brush','Aether'):
    dim={'Brush':(448,134),'Aether':(1920,1080)}.get(obj,(256,256))
    png('market/'+obj+'.png',dim)
for family in ('Relics/WildA','Relics/WildB','Events/Realms'):
    body='\n'.join(path.read_text('utf-8-sig') for path in (root/'src'/family).glob('*.cs'))
    names=re.findall(r'\[RegisterRelic\(typeof\(GuZhenRenRelicPool\)\)\]\s*public sealed class (\w+)',body)
    assert len(names)=={'Relics/WildA':30,'Relics/WildB':36,'Events/Realms':12}[family],(family,len(names))
    for name in names:
        key='GZR_KZB_RELIC_'+stem(name)
        for part in ('title','description','flavor'): check('relics',key+'.'+part)
        if args.log: assert f'{name} (id={key})' in log,name
harvest = 'GZR_KZB_EVENT_QI_HARVEST.pages.'
assert harvest+'INITIAL.description' in events
for option in ('TAKE','FEED','LEAVE'):
    assert harvest+option+'.description' in events, option
    for field in ('title','description'):
        assert harvest+'INITIAL.options.'+option+'.'+field in events, option
check('relics', 'GZR_KZB_RELIC_QI_GONG_GUO.growing')
for lang in ('zhs','eng'):
    fruit = tables[lang,'relics']['GZR_KZB_RELIC_QI_GONG_GUO.description']
    assert '{Growth}' in fruit and '{FruitRoute}' in fruit, lang
    assert '{Gain}' in tables[lang,'events'][harvest+'INITIAL.options.FEED.description'], lang
for prefix in ('GZR_KZB_MARKET_', 'GZR_KZB_INQUIRY_', 'GZR_KZB_FURNACE_', 'GZR_KZB_INHERITANCE', 'GZR_KZB_QI_'):
    keys = {k for k in tables['zhs','card_selection'] if k.startswith(prefix)}
    assert keys and keys == {k for k in tables['eng','card_selection'] if k.startswith(prefix)}
    for k in keys: check('card_selection', k)
qi_prompts = {'GZR_KZB_QI_' + k for k in 'INHALE SKIP ABSORB EXHALE SAC HARVEST_CHOOSE HIDE LEGACY'.split()}
qi_prompts.update('GZR_KZB_QI_UI_' + k for k in ('PILE ARTS CLOSE LEFT RIGHT PAD EMPTY PAGES PAD_PAGES DEPTH DAMAGE LOCKED '
                  'INHALE VENT ABSORB SPLIT KEEP_ON KEEP_OFF BLADE AEGIS WIND VITAL TAINTED PRIMAL INHALE_BOTTOM HOST').split())
for button in 'ORDER TO_TOP TO_BOTTOM PLACE DELEGATE DRAIN HIDE DETONATE'.split():
    qi_prompts.update('GZR_KZB_QI_UI_' + button + suffix for suffix in ('', '_HINT'))
qi_prompts.add('GZR_KZB_INQUIRY_QI_LAND')
assert qi_prompts <= tables['zhs','card_selection'].keys(), qi_prompts - tables['zhs','card_selection'].keys()
for key in ['name','description','descriptionDisabled']: check('rest_site_ui','OPTION_GZR_KZB_FURNACE.'+key)
for key in events: check('events',key)
for key in ['name','description','descriptionDisabled']: check('rest_site_ui','OPTION_GZR_KZB_REFINE.'+key)
for key in ['name','description','descriptionDisabled']: check('rest_site_ui','OPTION_GZR_KZB_RETINUE.'+key)
for key in ['SOURCE','RESULT']: check('card_selection','GZR_KZB_REFINE_'+key)
for key in ['PATH','TARGET']: check('card_selection','GZR_KZB_FORGE_'+key)
check('card_selection','GZR_KZB_SELECT_PLANT')
check('card_selection','GZR_KZB_SELECT_TASTE')
for key in ('ready', 'locked', 'spent'): check('powers', 'GZR_KZB_POWER_SPARE_LUCK_POWER.'+key)
hashes=set()
ingredient_prompts=set()
for path,count in files.items():
    text=(root/'src'/(path+'.cs')).read_text('utf-8-sig')
    names=re.findall(r'public sealed class (\w+)',text)
    assert len(names)==count,path
    table='relics' if path.startswith(('Recipes','Relics')) else 'powers' if path.startswith('Powers') else 'cards'
    for name in names:
        key='GZR_KZB_'+table[:-1].upper()+'_'+stem(name)
        if args.log: assert f'{name} (id={key})' in log,name
        check(table,key+'.title')
        # These Qi cards embed translated prose in SmartFormat conditionals.
        check(table,key+'.description',path in refining or name in ('XiaoJiaZiQiGu','ZhaoQiGu','FengQiGu','QiNangGu'))
        if table=='relics':
            check(table,key+'.flavor')
            img=png('relics/'+name+'.png',(128,128))
            outline=png('relics/outline/'+name+'.png',(128,128))
            assert outline.getchannel('A').tobytes()==img.getchannel('A').tobytes(),name
            if name.startswith('Recipe'):
                slots = ('_TIAN','_DI','_REN','_AUX') if name=='RecipeSanQiGuiLai' else ('_CORE','_AUX')
                for slot in slots:
                    prompt='GZR_KZB_PATH_'+name[6:].upper()+slot
                    check('card_selection',prompt)
                    ingredient_prompts.add(prompt)
        elif table=='powers':
            check(table,key+'.smartDescription',path in refining);img=png('powers/'+name+'.png',(88,88));png('powers/'+name+'_p.png',(32,32))
        else:img=png('cards/'+name+'.png',(600,844) if path.startswith('Shazhao') else (500,380),
                     path in refining or path in breakthrough or path in ('Shazhao/SanQiGuiLai','Cards/ThreeQiForms'))
        digest=hashlib.sha256(img.tobytes()).digest();assert digest not in hashes,name
        hashes.add(digest)

assert len(ingredient_prompts)==88, 'expected four Three Qi prompts and two per other checked recipe'

# Test fixtures also apply parent-specific powers that aren't shipped by both mods.
sources='\n'.join(p.read_text('utf-8-sig') for p in (root/'src').rglob('*.cs') if not p.name.endswith('SmokeCheck.cs'))
for name in ('BindMarkPower','RetainerPower'):
    key='GZR_KZB_POWER_'+stem(name)
    for field in ('title','description','smartDescription'): check('powers',key+'.'+field)
    png('powers/'+name+'.png',(88,88));png('powers/'+name+'_p.png',(32,32))
# WildBCheck exercises Kai's own capture mark under #if MY_GUZHENREN.
# Check parent-specific registrations separately, not in the common target list.
parent_powers={'WolfPackPower','BindMarkPower','RetainerPower','NuYiPower'}
powers=sorted(set(re.findall(r'(?:PowerCmd\.Apply|Grant|Give|Afflict)<(\w+Power)>',sources))-{'TPower'}-parent_powers)
if args.log:assert f'[Lineage] {len(powers)} concrete power targets passed.' in log
if args.powers: print(','.join(powers))
else: print(f'PASS: {sum(files.values())} models, {len(hashes)} unique main images, bilingual text, {len(event_titles)} events and {len(ingredient_prompts)} ingredient prompts')
