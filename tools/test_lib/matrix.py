"""把功能名映射到 check_compat.ps1 已有的战斗组，并列出应完成的场景。"""

_REFINEMENT = ('refine', 'refinecamp', 'refineevents', 'refinepool', 'refinemoves', 'refinepaths', 'refineroad')

# 旧版 -Combat 的 13 组，后接 -IncludeRoutes 的专测。all 只是历史综合组。
ALL_FILTERS: tuple[str, ...] = (
    'arts', 'court', 'moves', 'realm', 'comfort', 'soul', 'canon', 'feast',
    'renewal', 'exhaust', 'marks', 'all', 'balance',
    'road', 'tempo', 'wolves', 'crown', 'seal',
    'soului', 'act4', 'future', 'voice', 'time', 'duke', 'party', 'slaves',
    *_REFINEMENT, 'opening', 'openplay', 'openroad', 'rule', 'theft', 'wind', 'earth', 'bone', 'metal', 'luck', 'roots', 'taste', 'foodoffers',
    'light', 'lightmoves', 'retinue', 'retinuebook', 'soulgrowth', 'human', 'humanroute',
    'ascend', 'furnace', 'opportunity', 'market', 'pace', 'tribulation', 'parentcards', 'qi', 'qimoves',
    'qiarts', 'qifruit', 'qigu', 'qilegacy', 'qiitems', 'qiduke', 'sanqi',
    'wilda', 'wildb', 'journey', 'trails', 'trade',
)
_PARENTS = ('MyGuZhenRen', 'GuZhenRen')
_YAMA = ('court', 'moves', 'arts', 'realm', 'exhaust')
_RECIPES = ('exhaust', 'realm', 'all')  # 分栏和营火、阎帝实炼、材料消耗

# 只列有现成断言或实战样例的组合，不代表覆盖整个流派。
FEATURES: dict[str, tuple[str, ...]] = {
    '气道二期': ('qiarts', 'qifruit', 'qigu', 'qilegacy', 'qiitems', 'qiduke'),
    '三气归来': ('sanqi', 'qiduke', 'duke', 'qilegacy', 'qimoves', 'rule', 'opening', 'refine', 'exhaust'),
    '气道': ('qiarts', 'qifruit', 'qigu', 'qilegacy', 'qiitems', 'qiduke', 'sanqi', 'qi', 'qimoves', 'ascend', 'opportunity',
           'opening', 'openplay', 'openroad', 'balance', 'refine', 'refinecamp', 'market', 'all', 'exhaust'),
    '五道': ('refinepool', 'time', 'earth', 'exhaust', 'wind', 'future', 'soul', 'arts', 'soulgrowth', 'moves',
           'refine', 'refinecamp', 'refinemoves', 'refinepaths', 'refineroad', 'refineevents', 'court', 'realm',
           'soului', 'comfort', 'openplay', 'crown', 'seal', 'road', 'tempo', 'all', 'balance'),
    '炎道': ('exhaust', 'future', 'openplay', 'refinepool'),
    '灾劫': ('tribulation', 'ascend', 'opportunity', 'pace'),
    '原版卡牌': ('parentcards', 'comfort', 'opening', 'openplay', 'openroad', 'balance', 'exhaust'),
    '五域奇珍': ('trade', 'market', 'wilda', 'wildb', 'journey', 'trails', 'opportunity', 'refineevents', 'duke', 'qiduke'),
    '问道': ('ascend', 'furnace', 'opportunity', 'market', 'trade', 'trails', 'pace', 'refineevents', 'refinecamp', 'refinepool',
           'opening', 'exhaust', 'time', 'humanroute', 'soulgrowth', 'retinuebook', 'slaves', 'act4', 'party', 'all'),
    '宝黄天': ('market', 'trade', 'trails', 'opportunity', 'exhaust'),
    '升仙': ('ascend', 'pace', 'opportunity', 'act4'),
    '炼蛊': ('furnace', 'refinecamp', 'refineevents', 'opportunity'),
    '人道': ('human', 'humanroute', 'openplay', 'balance', 'canon', 'exhaust', 'opening', 'openroad', 'rule', 'refine', 'refinecamp', 'refinepool', 'refinepaths', 'all'),
    '光道': ('light', 'lightmoves', 'openplay', 'balance', 'refine', 'refinecamp', 'refinepaths', 'opening', 'exhaust', 'marks', 'all', 'openroad'),
    '魂道': ('soul', *_YAMA, 'soulgrowth', 'soului', 'comfort', 'openplay', 'refinepaths', 'crown', 'seal', 'road', 'tempo'),
    '阎帝': _YAMA,
    '幽魂真传': ('realm', 'soulgrowth', 'soul', 'soului'),
    '天庭': ('act4',),
    '龙公': ('duke', 'party', 'slaves', 'act4'),
    '未来身': ('future',),
    '篝火': ('future', 'exhaust', 'refinecamp', 'furnace'),
    '九转': ('voice',),
    '飞剑': ('voice',),
    '宙道': ('time', 'future', 'exhaust'),
    '炼道': _REFINEMENT,
    '杀道': ('exhaust', 'opening', 'openplay', 'balance', 'refinecamp', 'refinepaths', 'marks', 'all', 'openroad'),
    '运道': ('luck', 'canon', 'openplay', 'balance', 'opening', 'openroad', 'marks', 'refinepaths', 'moves', 'feast', 'exhaust', 'refine', 'theft'),
    '金道': ('metal', 'balance', 'marks', 'openplay', 'canon', 'earth', 'bone', 'opening', 'openroad', 'exhaust', 'refinepool', 'refinepaths', 'refinecamp', 'theft'),
    '骨道': ('bone', 'marks', 'openplay', 'balance', 'exhaust', 'opening', 'openroad', 'refinepaths', 'refine', 'earth', 'theft'),
    '土道': ('earth', 'openplay', 'balance', 'canon', 'exhaust', 'opening', 'openroad', 'refine', 'refinepool', 'refinepaths', 'wind'),
    '风道': ('wind', 'balance', 'marks', 'openplay', 'opening', 'openroad', 'exhaust', 'refinepaths', 'refinepool'),
    '律道': ('rule', 'canon', 'balance', 'opening', 'openplay', 'openroad', 'exhaust'),
    '偷道': ('theft', 'rule', 'openplay', 'balance', 'canon', 'exhaust', 'opening', 'openroad', 'refinepool', 'refinepaths'),
    '本命开局': ('opening', 'openplay', 'openroad', 'exhaust'),
    '初始卡组': ('opening', 'openplay', 'openroad', 'exhaust'),
    '奴道': ('retinue', 'retinuebook', 'exhaust', 'soul', 'moves', 'comfort', 'wolves', 'slaves', 'opening', 'openplay', 'openroad', 'refinepaths'),
    '食道': ('taste', 'foodoffers', 'feast', 'canon', 'balance', 'openplay', 'exhaust', 'renewal', 'marks', 'refinepaths', 'refinecamp', 'refinepool', 'opening', 'openroad'),
    '木道': ('roots', 'renewal', 'balance', 'canon', 'earth', 'wind', 'marks', 'opening', 'openplay', 'refinepaths', 'exhaust', 'openroad'),
    '道痕': ('marks',),
    '合炼': _RECIPES,
    '蛊方': _RECIPES,
    '消耗': ('exhaust',),
    '平衡': ('balance', 'comfort', 'road', 'tempo', 'wolves', 'soul'),
    '原效': ('canon',),
}


def select(feature: str) -> tuple[str, ...]:
    """按输入顺序展开功能或原始组名，重叠的组只跑一次。"""
    groups = []
    for part in feature.replace('，', ',').split(','):
        name = part.strip().lower()
        if name in FEATURES:
            groups.extend(FEATURES[name])
        elif name in ALL_FILTERS:
            groups.append(name)
        else:
            raise ValueError(f'未知功能或战斗组 {part.strip()!r}。可选功能：{"、".join(FEATURES)}；'
                             f'组名：{", ".join(ALL_FILTERS)}。多项用逗号分隔。')
    return tuple(dict.fromkeys(groups))


def expected(level: str, filters: tuple[str, ...]) -> list[str]:
    """按脚本执行顺序列出场景；L3 不受局部选组影响。"""
    level = level.upper()
    if level == 'L1':
        return []
    if level not in ('L2', 'L3'):
        raise ValueError(f'未知测试级别 {level!r}，请选择 L1、L2 或 L3。')
    groups = ALL_FILTERS if level == 'L3' else filters
    exclusive = {'wolves': 'GuZhenRen', 'retinue': 'GuZhenRen', 'retinuebook': 'GuZhenRen', 'slaves': 'MyGuZhenRen'}
    combat = [f'{parent}/{group}' for parent in _PARENTS for group in groups
              if exclusive.get(group, parent) == parent]
    if level == 'L2':
        return combat
    return [
        'MyGuZhenRen/only', 'GuZhenRen/only',
        *combat,
        'MyGuZhenRen/extension-first', 'MyGuZhenRen/parent-first',
        'GuZhenRen/extension-first', 'GuZhenRen/parent-first',
        'none/extension-first', 'both/extension-first',
    ]
