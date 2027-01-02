"""Assert which parent actually received the expansion, not just that its DLL loaded."""
import argparse
from pathlib import Path
import re

# Both variants receive 81 common starting cards + 3 specific to their own Enslavement system.
CARD_COUNTS = {'GuZhenRen': 441, 'MyGuZhenRen': 437}


def check(log, parent=None):
    errors = [line for line in log.splitlines() if '[ERROR]' in line and 'GZR_KZB' in line]
    assert not errors, errors[0]
    selected = re.findall(r'\[GZR_KZB\] Selected ((?:My)?GuZhenRen) ', log)
    assert len(selected) == 1 and (not parent or selected == [parent]), f'expected {parent or "one parent"}, got {selected}'
    parent = selected[0]
    interrupted = [line for line in log.splitlines() if '[CardCheck] interrupted:' in line]
    assert not interrupted, interrupted[0]
    assert f'({parent}).' in log, f'{parent} did not initialize'
    loaded = re.findall(r'Finished mod initialization .*\(GZR_KZB\.((?:My)?GuZhenRen)\)\.', log)
    assert loaded == [parent], f'expected exactly one game-loaded component for {parent}, got {loaded}'
    original = parent == 'GuZhenRen'
    cards, relics = CARD_COUNTS[parent], 94 + 66 + 12
    powers, tags = (103, 5) if original else (100, 4)
    ops = cards + relics + powers + tags
    assert f"Processed assembly 'GZR_KZB.{parent}': {ops} operation(s), {ops} succeeded, 0 failed" in log, f'expected {ops} registrations'
    for kind, expected, suffix in [('card', cards, 'CardPool'), ('relic', relics, 'RelicPool'), ('power', powers, '')]:
        entries = re.findall(rf'\[GZR_KZB\] \[Content\] Registered {kind}: \w+ \(id=(\w+)\)([^\r\n]*)', log)
        assert len(entries) == expected, f'{parent}: {len(entries)}/{expected} {kind}s registered'
        assert len({key for key, _ in entries}) == expected, f'duplicate {kind} ID'
        for key, pool in entries:
            assert key.startswith('GZR_KZB_' + kind.upper() + '_'), key
            if suffix:
                assert pool.strip() == f'-> {parent}{suffix}', (key, pool)
    for name in ('HunGu', 'DanShiGu', 'MuJiGu', 'GuiJiaoGu', 'JingHunGu', 'HunXiaoGu', 'LangHunGu', 'MuMeiGu',
                 'ShengLianGu', 'ChiRenToken', 'YuYiToken', 'YiShuGu', 'JiaFaGu', 'PinChang', 'YanDiHaoLing',
                 'DaXiaGu', 'ShuShengGu', 'QingShang', 'FuShangXianGu', 'RenZhongHaoJie', 'ZhongWangSuoGui', 'LiangBaiJuShang',
                 'SpentGuMaterial', 'InquiryStudy', 'InquiryBranch', 'InquiryFormula', 'FurnaceTrial',
                 'DaoGuangGu', 'FenGuang', 'HuiGuang', 'HongDun', 'BaiHongLueYing', 'WanXiangLiuGuang',
                 'StolenStrike', 'StolenGuard', 'StolenEdge', 'BoneVolley', 'ArmorBladeToken',
                 'SuiXinLianGu', 'ShanBengDiLie', 'XinJinHuoChuan', 'TouDeGuangYin',
                 'QiangGu', 'RuoGu', 'QiangXianGu', 'RuoXianGu', 'QiangRuoHuanWei', 'YiRuoShengQiang', 'JieXianGu', 'QianJie',
                 'GongBeiXianGu', 'FangBeiXianGu', 'DouXianGu', 'GuanXianGu', 'LianXianGu', 'TouShengXianGu',
                 'XiaoJiaZiQiGu', 'StartQiFist', 'StartQiPalm', 'StartQiGuard', 'StartQiBreath',
                 'QiJiaGu', 'BaoQiGu', 'YingQiGu', 'ZhaoQiGu', 'FengQiGu', 'YangMeiTuQiGu',
                 'HuaQiXianGu', 'QiDunXianGu', 'DaQiXianGu', 'QiWallFragment', 'QiShearFragment',
                 'QiWall', 'QiShear', 'YiQiDaQinNa', 'WuLiangQiHai', 'XiXi', 'HuAng', 'InquiryXiDi', 'InquiryHuDi',
                 'TianQiXianGu', 'DiQiXianGu', 'RenQiXianGu', 'ShangQiXianGu', 'XiaQiXianGu', 'QiNangGu',
                 'TuQiRuLanFragment', 'QiQunYunBaoFragment', 'LongQiFragment', 'GuiHaiQiZong',
                 'ShangQiBuJieXiaQi', 'InquiryQiAvatar', 'InquiryQiPlot', 'SanQiGuiLai',
                 'TianQiGuiLai', 'DiQiGuiLai', 'RenQiGuiLai'):
        assert f'[GZR_KZB] [Content] Registered card: {name} (' in log, name
    for name in ('RecipeXinJinHuoChuan', 'RecipeTouDeGuangYin', 'RecipeYiRuoShengQiang', 'TribulationLedger', 'RecipeQianJie',
                 'XiDi', 'HuDi', 'TwoMillionQi', 'RecipeQiWall', 'RecipeQiShear', 'RecipeYiQiDaQinNa',
                 'RecipeWuLiangQiHai', 'RecipeXiXi', 'RecipeHuAng', 'RecipeGuiHaiQiZong', 'RecipeShangQiBuJieXiaQi',
                 'QiGongGuo', 'QiIron', 'QiOrchid', 'QiDragon', 'QiScale', 'QiLion', 'QiLegacy', 'RecipeSanQiGuiLai'):
        assert f'[GZR_KZB] [Content] Registered relic: {name} (' in log, name
    for name in ('PassTorchPower', 'HeroesPower', 'RefractionPower', 'RainbowStepPower', 'RainbowReturnPower', 'PrismaticPower',
                 'AftertastePower', 'LuHuoPower', 'LianDaoHenPower', 'ShengLianPower', 'RuleChainPower', 'RuleFloorPower',
                 'RuleLimitPower', 'RuleSinglePower', 'RuleEchoPower', 'SnatchedHitPower', 'ThiefDenPower',
                 'WindFlowPower', 'EarthGuardPower', 'BoneShellPower', 'SpareLuckPower', 'RootNetworkPower', 'WoodSpiritPower',
                 'SuiXinLianGuPower', 'ShanBengDiLiePower', 'XinJinHuoChuanPower',
                 'RuleStrongPower', 'RuleWeakPower', 'RuleMightPower', 'RuleDiminishPower', 'UnderdogPower', 'QianJieSealPower',
                 'RuleNextHitPower', 'RuleAmplifyPower', 'RuleGatePower', 'RuleLinkPower',
                 'QiDaoDaoHenPower', 'ZhaoQiPower', 'DaQiPower', 'WuLiangQiHaiPower', 'FengQiPower', 'YingQiPower',
                 'TianQiPower', 'DiQiPower', 'RenQiPower', 'BreathlessPower',
                 'TianQiShiHengPower', 'DiQiShiHengPower', 'RenQiShiHengPower'):
        assert f'[GZR_KZB] [Content] Registered power: {name} (' in log, name
    for name in ('StartFlurry','StartRelic','StartCutoff','OpeningDelayPower','StartRibsPower','StoredLuckPower',
                 'ShuiYunPower','JinYunPower','MuYunPower','HuoYunPower','TuYunPower','ShiYunPower','ZouYunPower'):
        assert re.search(rf'Registered (?:card|power): {name} \(', log), name
    for name in ('StartWatch','StartSpare','StartSnare'):
        assert (f'Registered card: {name} (' in log) == (not original), name
    assert ('[MyGuZhenRen] [Content] Registered power: NuYiPower (id=MY_GU_ZHEN_REN_POWER_NU_YI_POWER)' in log) == (not original), 'Kai-only capture mark'
    for name in ('YuLangGu','LangGuGu','LangHaoGu','LangYanGu','WolfPackPower','BindMarkPower','RetainerPower','StartHunt','StartPack','StartWhistle'):
        assert bool(re.search(rf'\[GZR_KZB\] \[Content\] Registered (card|power): {name} \(', log)) == original, name
    print(f'PASS: {parent}: {cards} cards, {relics} relics, {powers} powers, unique IDs and correct path isolation')
    return parent


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('log', type=Path)
    parser.add_argument('parent', choices=['GuZhenRen', 'MyGuZhenRen'])
    args = parser.parse_args()
    check(args.log.read_text('utf-8', errors='replace'), args.parent)
