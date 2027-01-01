using GZR_KZB.Cards;
using MegaCrit.Sts2.Core.Models;

namespace GZR_KZB.Core;

// Actual Vital Gu identities, never preference tags. Each line is four attacks,
// four defenses and one support. Repetition means independent physical cards.
internal static class OpeningDecks
{
    private static CardModel C<T>() where T : CardModel => ModelDb.Card<T>();

    internal static CardModel[]? For(CardModel vital) => vital switch
    {
        LiLiangGu => // 力道 · 力量蛊
        [
            C<StartFlurry>(), C<StartFlurry>(), C<StartFist>(), C<StartFist>(),
            C<Gu.YuPiGu>(), C<StartStoneSkin>(), C<StartStoneSkin>(), C<StartIronSkin>(), C<StartBoar>()
        ],
        RenGu => // 剑道 · 刃蛊
        [
            C<StartEdge>(), C<StartEdge>(), C<StartStab>(), C<StartStab>(),
            C<StartParry>(), C<StartParry>(), C<StartIronSkin>(), C<StartIronSkin>(), C<StartPoint>()
        ],
        HuoGu => // 炎道 · 火蛊
        [
            C<StartIgnite>(), C<StartIgnite>(), C<StartStoke>(), C<StartStoke>(),
            C<StartAsh>(), C<StartAsh>(), C<StartStoneSkin>(), C<StartStoneSkin>(), C<StartCharcoal>()
        ],
        XinXue => // 血道 · 心血
        [
            C<StartVendetta>(), C<StartVendetta>(), C<StartCharge>(), C<StartCharge>(),
            C<StartBind>(), C<StartBind>(), C<StartStoneSkin>(), C<StartStoneSkin>(), C<StartPrick>()
        ],
        ShaGu => // 杀道 · 杀蛊
        [
            C<StartPress>(), C<StartFinish>(), C<StartCharge>(), C<StartTakeLot>(),
            C<StartFocus>(), C<StartStoneSkin>(), C<StartIronSkin>(), C<StartForest>(), C<StartResolve>()
        ],
        ZhiHuiGu => // 智道 · 智慧蛊
        [
            C<StartRetort>(), C<StartRetort>(), C<StartRetort>(), C<StartCharge>(),
            C<StartThink>(), C<StartThink>(), C<StartStoneSkin>(), C<StartStoneSkin>(), C<StartRecall>()
        ],
        BianXing => // 变化道 · 变形
        [
            C<StartClaw>(), C<StartClaw>(), C<StartFlurry>(), C<StartCharge>(),
            C<StartScale>(), C<StartScale>(), C<Gu.YuPiGu>(), C<Gu.YuPiGu>(), C<StartShift>()
        ],
        HunGu => // 魂道 · 魂蛊
        [
            C<StartKnock>(), C<StartKnock>(), C<StartRend>(), C<StartRend>(),
            C<StartShield>(), C<StartShield>(), C<StartIronSkin>(), C<StartIronSkin>(), C<StartGather>()
        ],
        XiaoJiaZiQiGu => // 气道 · 小家子气蛊
        [
            C<StartQiFist>(), C<StartQiFist>(), C<StartQiPalm>(), C<StartQiPalm>(),
            C<StartQiGuard>(), C<StartQiGuard>(), C<StartStoneSkin>(), C<StartStoneSkin>(), C<StartQiBreath>()
        ],
#if !MY_GUZHENREN
        YuLangGu => // 奴道 · 驭狼蛊
        [
            C<StartHunt>(), C<StartHunt>(), C<StartCutoff>(), C<StartCutoff>(),
            C<StartPack>(), C<StartPack>(), C<StartStoneSkin>(), C<StartStoneSkin>(), C<StartWhistle>()
        ],
#endif
        GuangYinGu => // 宙道 · 光阴蛊
        [
            C<StartDelay>(), C<StartDelay>(), C<StartHaste>(), C<StartHaste>(),
            C<StartDial>(), C<StartDial>(), C<StartStoneSkin>(), C<StartStoneSkin>(), C<StartYear>()
        ],
        ShengLianGu => // 炼道 · 升炼蛊
        [
            C<Gu.YueGuangGu>(), C<Gu.YueGuangGu>(), C<StartHammer>(), C<StartHammer>(),
            C<Gu.YuPiGu>(), C<StartHearth>(), C<StartHearth>(), C<StartHearth>(), C<Gu.XiaoGuangGu>()
        ],
        GuangYuanGu => // 光道 · 光源蛊
        [
            C<Gu.YueGuangGu>(), C<Gu.YueGuangGu>(), C<StartBeam>(), C<StartBeam>(),
            C<StartPrism>(), C<StartPrism>(), C<StartCricket>(), C<StartCricket>(), C<Gu.XiaoGuangGu>()
        ],
        DianJinGu => // 金道 · 点金蛊
        [
            C<StartRivet>(), C<StartRivet>(), C<StartAssay>(), C<StartAssay>(),
            C<Gu.YuPiGu>(), C<Gu.YuPiGu>(), C<StartIronSkin>(), C<StartIronSkin>(), C<StartLining>()
        ],
        TianYuanBaoHuangLian => // 木道 · 天元宝皇莲
        [
            C<StartBranch>(), C<StartBranch>(), C<StartCharge>(), C<StartCharge>(),
            C<StartRoot>(), C<StartRoot>(), C<StartSprout>(), C<StartStoneSkin>(), C<StartBud>()
        ],
        DiLiGu => // 土道 · 地力蛊
        [
            C<StartRammer>(), C<StartRammer>(), C<StartRock>(), C<StartRock>(),
            C<StartBank>(), C<StartBank>(), C<StartStoneSkin>(), C<StartSprout>(), C<StartPit>()
        ],
        FengRenGu => // 风道 · 风刃蛊
        [
            C<StartGust>(), C<StartGust>(), C<StartGust>(), C<Gu.YueGuangGu>(),
            C<StartForest>(), C<StartForest>(), C<StartCricket>(), C<StartCricket>(), C<StartTailwind>()
        ],
        GuRouTuanYuanGu => // 骨道 · 骨肉团圆蛊
        [
            C<StartToss>(), C<StartToss>(), C<StartSpike>(), C<StartSpike>(),
            C<StartRibs>(), C<StartRibs>(), C<StartStoneSkin>(), C<StartStoneSkin>(), C<StartBamboo>()
        ],
        QiXiangJiuChong => // 食道 · 七香酒虫
        [
            C<StartCarve>(), C<StartCarve>(), C<StartCarve>(), C<StartCharge>(),
            C<StartChew>(), C<StartChew>(), C<StartIronSkin>(), C<StartIronSkin>(), C<StartBrew>()
        ],
        QieXiGu => // 偷道 · 窃息蛊
        [
            C<StartPurse>(), C<StartPurse>(), C<StartExploit>(), C<StartExploit>(),
            C<StartHide>(), C<StartHide>(), C<StartCricket>(), C<StartCricket>(), C<StartDust>()
        ],
        HongYunGu => // 运道 · 鸿运齐天蛊
        [
            C<StartDrawLot>(), C<StartDrawLot>(), C<StartTakeLot>(), C<StartTakeLot>(),
            C<StartSmallBet>(), C<StartSmallBet>(), C<StartStoneSkin>(), C<StartStoneSkin>(), C<StartFortune>()
        ],
        GongPingGu => // 律道 · 公平蛊
        [
            C<StartSquare>(), C<StartSquare>(), C<StartFlurry>(), C<StartFlurry>(),
            C<StartCircle>(), C<StartCircle>(), C<StartIronSkin>(), C<StartIronSkin>(), C<StartStraighten>()
        ],
        XiWangGu => // 人道 · 希望蛊
        [
            C<StartHatch>(), C<StartHatch>(), C<StartHone>(), C<StartHone>(),
            C<StartCocoon>(), C<StartCocoon>(), C<StartStoneSkin>(), C<StartStoneSkin>(), C<StartRelic>()
        ],
#if MY_GUZHENREN
        _ when vital.GetType() == ParentMod.FindType("Cards.NuLiGu") => // 奴道 · 奴隶蛊
        [
            C<StartSpare>(), C<StartSpare>(), C<StartCutoff>(), C<StartCutoff>(),
            C<StartWatch>(), C<StartWatch>(), C<StartStoneSkin>(), C<StartStoneSkin>(), C<StartSnare>()
        ],
#endif
        _ => null
    };
}
