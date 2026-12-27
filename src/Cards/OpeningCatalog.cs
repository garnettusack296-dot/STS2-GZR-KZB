using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Interop.AutoRegistration;

namespace GZR_KZB.Cards;

// Each row specifies the unmodified value per hit or Block and its upgrade delta.
// All skills marked Support or Trick are zero-cost; a zero delta adds Retain.

// 短打
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class StartFlurry() : OpeningCard(OpeningFamily.Martial, OpeningRole.Attack, 3, 1)
{
    public override int Rank => 0;
    public override IEnumerable<CardTag> Tags => [CardTag.Strike, GuZhenRenTags.LiDao];
}

// 冲肩
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class StartCharge() : OpeningCard(OpeningFamily.Martial, OpeningRole.Attack, 7, 3)
{
    public override int Rank => 0;
    public override IEnumerable<CardTag> Tags => [CardTag.Strike, GuZhenRenTags.LiDao];
}

// 石皮蛊
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class StartStoneSkin() : OpeningCard(OpeningFamily.Martial, OpeningRole.Defense, 7, 2)
{
    public override int Rank => 1;
    public override IEnumerable<CardTag> Tags => [CardTag.Defend, GuZhenRenTags.TuDao];
}

// 铁皮蛊
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class StartIronSkin() : OpeningCard(OpeningFamily.Martial, OpeningRole.Defense, 6, 2)
{
    public override int Rank => 1;
    public override IEnumerable<CardTag> Tags => [CardTag.Defend, GuZhenRenTags.JinDao];
}

// 龙丸蛐蛐蛊
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class StartCricket() : OpeningCard(OpeningFamily.Martial, OpeningRole.Defense, 6, 2)
{
    public override int Rank => 1;
    public override IEnumerable<CardTag> Tags => [CardTag.Defend, GuZhenRenTags.FengDao];
}

// 贯拳
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class StartFist() : OpeningCard(OpeningFamily.Martial, OpeningRole.Attack, 7, 2)
{
    public override int Rank => 0;
    public override IEnumerable<CardTag> Tags => [CardTag.Strike, GuZhenRenTags.LiDao];
}

// 花豕蛊
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class StartBoar() : OpeningCard(OpeningFamily.Martial, OpeningRole.Support, 0, 0)
{
    public override int Rank => 1;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.LiDao];
}

// 刻锋
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class StartEdge() : OpeningCard(OpeningFamily.Martial, OpeningRole.Attack, 6, 2)
{
    public override int Rank => 0;
    public override IEnumerable<CardTag> Tags => [CardTag.Strike, GuZhenRenTags.JianDao];
}

// 连刺
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class StartStab() : OpeningCard(OpeningFamily.Martial, OpeningRole.Attack, 3, 1)
{
    public override int Rank => 0;
    public override IEnumerable<CardTag> Tags => [CardTag.Strike, GuZhenRenTags.JianDao];
}

// 横剑
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class StartParry() : OpeningCard(OpeningFamily.Martial, OpeningRole.Defense, 6, 2)
{
    public override int Rank => 0;
    public override IEnumerable<CardTag> Tags => [CardTag.Defend, GuZhenRenTags.JianDao];
}

// 指锋
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class StartPoint() : OpeningCard(OpeningFamily.Martial, OpeningRole.Trick, 2, 3)
{
    public override int Rank => 0;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.JianDao];
}

// 追斩
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class StartFinish() : OpeningCard(OpeningFamily.Martial, OpeningRole.Attack, 7, 2)
{
    public override int Rank => 0;
    public override IEnumerable<CardTag> Tags => [CardTag.Strike, GuZhenRenTags.JianDao];
}

// 逼命
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class StartPress() : OpeningCard(OpeningFamily.Martial, OpeningRole.Attack, 7, 2)
{
    public override int Rank => 0;
    public override IEnumerable<CardTag> Tags => [CardTag.Strike, GuZhenRenTags.ZhiDao];
}

// 敛杀
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class StartFocus() : OpeningCard(OpeningFamily.Martial, OpeningRole.Defense, 6, 2)
{
    public override int Rank => 0;
    public override IEnumerable<CardTag> Tags => [CardTag.Defend, GuZhenRenTags.ZhiDao];
}

// 定杀心
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class StartResolve() : OpeningCard(OpeningFamily.Martial, OpeningRole.Trick, 0, 0)
{
    public override int Rank => 0;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.ZhiDao];
}

// 血偿
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class StartVendetta() : OpeningCard(OpeningFamily.Martial, OpeningRole.Attack, 7, 2)
{
    public override int Rank => 0;
    public override IEnumerable<CardTag> Tags => [CardTag.Strike, GuZhenRenTags.XueDao];
}

// 裹伤
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class StartBind() : OpeningCard(OpeningFamily.Martial, OpeningRole.Defense, 6, 2)
{
    public override int Rank => 0;
    public override IEnumerable<CardTag> Tags => [CardTag.Defend, GuZhenRenTags.XueDao];
}

// 刺指
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class StartPrick() : OpeningCard(OpeningFamily.Martial, OpeningRole.Support, 3, 2)
{
    public override int Rank => 0;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.XueDao];
}

// 引火
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class StartIgnite() : OpeningCard(OpeningFamily.Martial, OpeningRole.Attack, 6, 2)
{
    public override int Rank => 0;
    public override IEnumerable<CardTag> Tags => [CardTag.Strike, GuZhenRenTags.YanDao];
}

// 拨炭
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class StartStoke() : OpeningCard(OpeningFamily.Martial, OpeningRole.Attack, 7, 2)
{
    public override int Rank => 0;
    public override IEnumerable<CardTag> Tags => [CardTag.Strike, GuZhenRenTags.YanDao];
}

// 灰甲
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class StartAsh() : OpeningCard(OpeningFamily.Martial, OpeningRole.Defense, 6, 2)
{
    public override int Rank => 0;
    public override IEnumerable<CardTag> Tags => [CardTag.Defend, GuZhenRenTags.YanDao];
}

// 单窍火炭蛊
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class StartCharcoal() : OpeningCard(OpeningFamily.Martial, OpeningRole.Trick, 0, 2)
{
    public override int Rank => 1;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.YanDao];
}

// 反诘
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class StartRetort() : OpeningCard(OpeningFamily.Martial, OpeningRole.Attack, 7, 2)
{
    public override int Rank => 0;
    public override IEnumerable<CardTag> Tags => [CardTag.Strike, GuZhenRenTags.ZhiDao];
}

// 静思
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class StartThink() : OpeningCard(OpeningFamily.Martial, OpeningRole.Defense, 6, 2)
{
    public override int Rank => 0;
    public override IEnumerable<CardTag> Tags => [CardTag.Defend, GuZhenRenTags.ZhiDao];
}

// 忆念蛊·初识
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class StartRecall() : OpeningCard(OpeningFamily.Martial, OpeningRole.Support, 0, 0)
{
    public override int Rank => 1;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.ZhiDao];
}

// 拟爪
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class StartClaw() : OpeningCard(OpeningFamily.Martial, OpeningRole.Attack, 7, 2)
{
    public override int Rank => 0;
    public override IEnumerable<CardTag> Tags => [CardTag.Strike, GuZhenRenTags.BianHuaDao];
}

// 拟甲
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class StartScale() : OpeningCard(OpeningFamily.Martial, OpeningRole.Defense, 6, 2)
{
    public override int Rank => 0;
    public override IEnumerable<CardTag> Tags => [CardTag.Defend, GuZhenRenTags.BianHuaDao];
}

// 换形
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class StartShift() : OpeningCard(OpeningFamily.Martial, OpeningRole.Support, 2, 2)
{
    public override int Rank => 0;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.BianHuaDao];
}

// 裂魄
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class StartRend() : OpeningCard(OpeningFamily.Mystic, OpeningRole.Attack, 7, 2)
{
    public override int Rank => 0;
    public override IEnumerable<CardTag> Tags => [CardTag.Strike, ExpansionDaoTags.HunDao];
}

// 叩魂
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class StartKnock() : OpeningCard(OpeningFamily.Mystic, OpeningRole.Attack, 7, 2)
{
    public override int Rank => 0;
    public override IEnumerable<CardTag> Tags => [CardTag.Strike, ExpansionDaoTags.HunDao];
}

// 魂盾蛊
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class StartShield() : OpeningCard(OpeningFamily.Mystic, OpeningRole.Defense, 6, 2)
{
    public override int Rank => 1;
    public override IEnumerable<CardTag> Tags => [CardTag.Defend, ExpansionDaoTags.HunDao];
}

// 凝魂
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class StartGather() : OpeningCard(OpeningFamily.Mystic, OpeningRole.Support, 2, 2)
{
    public override int Rank => 0;
    public override IEnumerable<CardTag> Tags => [ExpansionDaoTags.HunDao];
}

#if !MY_GUZHENREN
// 赶猎
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class StartHunt() : OpeningCard(OpeningFamily.Mystic, OpeningRole.Attack, 7, 2)
{
    public override int Rank => 0;
    public override IEnumerable<CardTag> Tags => EnslavementTags(CardTag.Strike);
}
#endif

// 截路
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class StartCutoff() : OpeningCard(OpeningFamily.Mystic, OpeningRole.Attack, 7, 2)
{
    public override int Rank => 0;
    public override IEnumerable<CardTag> Tags => EnslavementTags(CardTag.Strike);
}

#if !MY_GUZHENREN
// 护群
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class StartPack() : OpeningCard(OpeningFamily.Mystic, OpeningRole.Defense, 6, 2)
{
    public override int Rank => 0;
    public override IEnumerable<CardTag> Tags => EnslavementTags(CardTag.Defend);
}
#endif

#if !MY_GUZHENREN
// 短哨
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class StartWhistle() : OpeningCard(OpeningFamily.Mystic, OpeningRole.Support, 0, 3)
{
    public override int Rank => 0;
    public override IEnumerable<CardTag> Tags => EnslavementTags();
}
#endif

#if MY_GUZHENREN
// 留活口
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class StartSpare() : OpeningCard(OpeningFamily.Mystic, OpeningRole.Attack, 7, 2)
{
    public override int Rank => 0;
    public override IEnumerable<CardTag> Tags => EnslavementTags(CardTag.Strike);
}
#endif

#if MY_GUZHENREN
// 看押
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class StartWatch() : OpeningCard(OpeningFamily.Mystic, OpeningRole.Defense, 6, 2)
{
    public override int Rank => 0;
    public override IEnumerable<CardTag> Tags => EnslavementTags(CardTag.Defend);
}
#endif

#if MY_GUZHENREN
// 绊索
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class StartSnare() : OpeningCard(OpeningFamily.Mystic, OpeningRole.Trick, 0, 2)
{
    public override int Rank => 0;
    public override IEnumerable<CardTag> Tags => EnslavementTags();
}
#endif

// 迟刃
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class StartDelay() : OpeningCard(OpeningFamily.Mystic, OpeningRole.Attack, 6, 2)
{
    public override int Rank => 0;
    public override IEnumerable<CardTag> Tags => [CardTag.Strike, GuZhenRenTags.ZhouDao];
}

// 抢时
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class StartHaste() : OpeningCard(OpeningFamily.Mystic, OpeningRole.Attack, 7, 2)
{
    public override int Rank => 0;
    public override IEnumerable<CardTag> Tags => [CardTag.Strike, GuZhenRenTags.ZhouDao];
}

// 借晷
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class StartDial() : OpeningCard(OpeningFamily.Mystic, OpeningRole.Defense, 6, 2)
{
    public override int Rank => 0;
    public override IEnumerable<CardTag> Tags => [CardTag.Defend, GuZhenRenTags.ZhouDao];
}

// 一年蛊
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class StartYear() : OpeningCard(OpeningFamily.Mystic, OpeningRole.Support, 3, 2)
{
    public override int Rank => 1;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.ZhouDao];
}

// 捶坯
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class StartHammer() : OpeningCard(OpeningFamily.Mystic, OpeningRole.Attack, 7, 2)
{
    public override int Rank => 0;
    public override IEnumerable<CardTag> Tags => [CardTag.Strike, ExpansionDaoTags.LianDao];
}

// 护炉
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class StartHearth() : OpeningCard(OpeningFamily.Mystic, OpeningRole.Defense, 6, 2)
{
    public override int Rank => 0;
    public override IEnumerable<CardTag> Tags => [CardTag.Defend, ExpansionDaoTags.LianDao];
}

// 凝光
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class StartBeam() : OpeningCard(OpeningFamily.Paths, OpeningRole.Attack, 7, 2)
{
    public override int Rank => 0;
    public override IEnumerable<CardTag> Tags => [CardTag.Strike, GuZhenRenTags.GuangDao];

    // The workshop spends old Shine in AfterCardPlayed. Add the new stack
    // afterwards so it survives for the next attack and enters Shine history.
    public override Task AfterCardPlayedLate(PlayerChoiceContext context, CardPlay play) =>
        play.Card == this && WindFlow.Live(this)
            ? ShanYaoPower.Apply(context, Owner.Creature, 1, Owner.Creature, this)
            : Task.CompletedTask;
}

// 折光
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class StartPrism() : OpeningCard(OpeningFamily.Paths, OpeningRole.Defense, 6, 2)
{
    public override int Rank => 0;
    public override IEnumerable<CardTag> Tags => [CardTag.Defend, GuZhenRenTags.GuangDao];
}

// 铆击
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class StartRivet() : OpeningCard(OpeningFamily.Paths, OpeningRole.Attack, 7, 2)
{
    public override int Rank => 0;
    public override IEnumerable<CardTag> Tags => [CardTag.Strike, GuZhenRenTags.JinDao];
}

// 试金
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class StartAssay() : OpeningCard(OpeningFamily.Paths, OpeningRole.Attack, 7, 2)
{
    public override int Rank => 0;
    public override IEnumerable<CardTag> Tags => [CardTag.Strike, GuZhenRenTags.JinDao];
}

// 衬甲
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class StartLining() : OpeningCard(OpeningFamily.Paths, OpeningRole.Support, 4, 2)
{
    public override int Rank => 0;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.JinDao];
}

// 抽枝
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class StartBranch() : OpeningCard(OpeningFamily.Paths, OpeningRole.Attack, 8, 2)
{
    public override int Rank => 0;
    public override IEnumerable<CardTag> Tags => [CardTag.Strike, GuZhenRenTags.MuDao];
}

// 盘根
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class StartRoot() : OpeningCard(OpeningFamily.Paths, OpeningRole.Defense, 6, 2)
{
    public override int Rank => 0;
    public override IEnumerable<CardTag> Tags => [CardTag.Defend, GuZhenRenTags.MuDao];
}

// 草人蛊·幼株
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class StartSprout() : OpeningCard(OpeningFamily.Paths, OpeningRole.Defense, 6, 2)
{
    public override int Rank => 1;
    public override IEnumerable<CardTag> Tags => [CardTag.Defend, GuZhenRenTags.MuDao];
}

// 萌芽
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class StartBud() : OpeningCard(OpeningFamily.Paths, OpeningRole.Support, 3, 2)
{
    public override int Rank => 0;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.MuDao];
}

// 夯地
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class StartRammer() : OpeningCard(OpeningFamily.Paths, OpeningRole.Attack, 7, 2)
{
    public override int Rank => 0;
    public override IEnumerable<CardTag> Tags => [CardTag.Strike, GuZhenRenTags.TuDao];
}

// 坠石
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class StartRock() : OpeningCard(OpeningFamily.Paths, OpeningRole.Attack, 7, 2)
{
    public override int Rank => 0;
    public override IEnumerable<CardTag> Tags => [CardTag.Strike, GuZhenRenTags.TuDao];
}

// 筑埂
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class StartBank() : OpeningCard(OpeningFamily.Paths, OpeningRole.Defense, 6, 2)
{
    public override int Rank => 0;
    public override IEnumerable<CardTag> Tags => [CardTag.Defend, GuZhenRenTags.TuDao];
}

// 沙坑蛊·浅掘
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class StartPit() : OpeningCard(OpeningFamily.Paths, OpeningRole.Support, 3, 2)
{
    public override int Rank => 1;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.TuDao];
}

// 掠风
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class StartGust() : OpeningCard(OpeningFamily.Paths, OpeningRole.Attack, 7, 2)
{
    public override int Rank => 0;
    public override IEnumerable<CardTag> Tags => [CardTag.Strike, GuZhenRenTags.FengDao];
}

// 穿林
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class StartForest() : OpeningCard(OpeningFamily.Paths, OpeningRole.Defense, 5, 2)
{
    public override int Rank => 0;
    public override IEnumerable<CardTag> Tags => [CardTag.Defend, GuZhenRenTags.FengDao];
}

// 顺风
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class StartTailwind() : OpeningCard(OpeningFamily.Paths, OpeningRole.Support, 2, 2)
{
    public override int Rank => 0;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.FengDao];
}

// 掷骨
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class StartToss() : OpeningCard(OpeningFamily.Paths, OpeningRole.Attack, 7, 2)
{
    public override int Rank => 0;
    public override IEnumerable<CardTag> Tags => [CardTag.Strike, GuZhenRenTags.GuDao];
}

// 突骨
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class StartSpike() : OpeningCard(OpeningFamily.Paths, OpeningRole.Attack, 7, 2)
{
    public override int Rank => 0;
    public override IEnumerable<CardTag> Tags => [CardTag.Strike, GuZhenRenTags.GuDao];
}

// 护肋
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class StartRibs() : OpeningCard(OpeningFamily.Paths, OpeningRole.Defense, 6, 2)
{
    public override int Rank => 0;
    public override IEnumerable<CardTag> Tags => [CardTag.Defend, GuZhenRenTags.GuDao];
}

// 骨竹蛊·嫩节
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class StartBamboo() : OpeningCard(OpeningFamily.Paths, OpeningRole.Support, 0, 2)
{
    public override int Rank => 1;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.GuDao];
}

// 分肉
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class StartCarve() : OpeningCard(OpeningFamily.Paths, OpeningRole.Attack, 7, 2)
{
    public override int Rank => 0;
    public override IEnumerable<CardTag> Tags => [CardTag.Strike, GuZhenRenTags.ShiDao];
}

// 慢咽
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class StartChew() : OpeningCard(OpeningFamily.Paths, OpeningRole.Defense, 6, 2)
{
    public override int Rank => 0;
    public override IEnumerable<CardTag> Tags => [CardTag.Defend, GuZhenRenTags.ShiDao];
}

// 酒囊花蛊·初酿
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class StartBrew() : OpeningCard(OpeningFamily.Paths, OpeningRole.Support, 2, 2)
{
    public override int Rank => 1;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.ShiDao];
}

// 探囊
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class StartPurse() : OpeningCard(OpeningFamily.Paths, OpeningRole.Attack, 7, 2)
{
    public override int Rank => 0;
    public override IEnumerable<CardTag> Tags => [CardTag.Strike, GuZhenRenTags.TouDao];
}

// 趁隙
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class StartExploit() : OpeningCard(OpeningFamily.Paths, OpeningRole.Attack, 7, 2)
{
    public override int Rank => 0;
    public override IEnumerable<CardTag> Tags => [CardTag.Strike, GuZhenRenTags.TouDao];
}

// 藏身
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class StartHide() : OpeningCard(OpeningFamily.Paths, OpeningRole.Defense, 6, 2)
{
    public override int Rank => 0;
    public override IEnumerable<CardTag> Tags => [CardTag.Defend, GuZhenRenTags.TouDao];
}

// 扬尘
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class StartDust() : OpeningCard(OpeningFamily.Paths, OpeningRole.Trick, 0, 2)
{
    public override int Rank => 0;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.TouDao];
}

// 投签
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class StartDrawLot() : OpeningRoll(OpeningFamily.Paths, OpeningRole.Attack, 7, 2)
{
    public override int Rank => 0;
    public override IEnumerable<CardTag> Tags => [CardTag.Strike, GuZhenRenTags.YunDao];
}

// 取签
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class StartTakeLot() : OpeningCard(OpeningFamily.Paths, OpeningRole.Attack, 7, 2)
{
    public override int Rank => 0;
    public override IEnumerable<CardTag> Tags => [CardTag.Strike, GuZhenRenTags.YunDao];
}

// 押小
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class StartSmallBet() : OpeningRoll(OpeningFamily.Paths, OpeningRole.Defense, 6, 2)
{
    public override int Rank => 0;
    public override IEnumerable<CardTag> Tags => [CardTag.Defend, GuZhenRenTags.YunDao];
}

// 察运蛊·初识
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class StartFortune() : OpeningCard(OpeningFamily.Paths, OpeningRole.Support, 4, 2)
{
    public override int Rank => 1;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.YunDao];
}

// 量矩
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class StartSquare() : OpeningCard(OpeningFamily.Paths, OpeningRole.Attack, 7, 2)
{
    public override int Rank => 0;
    public override IEnumerable<CardTag> Tags => [CardTag.Strike, GuZhenRenTags.LuDao];
}

// 循规
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class StartCircle() : OpeningCard(OpeningFamily.Paths, OpeningRole.Defense, 6, 2)
{
    public override int Rank => 0;
    public override IEnumerable<CardTag> Tags => [CardTag.Defend, GuZhenRenTags.LuDao];
}

// 取正
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class StartStraighten() : OpeningCard(OpeningFamily.Paths, OpeningRole.Support, 0, 2)
{
    public override int Rank => 0;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.LuDao];
}

// 破茧
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class StartHatch() : OpeningCard(OpeningFamily.Paths, OpeningRole.Attack, 6, 2)
{
    public override int Rank => 0;
    public override IEnumerable<CardTag> Tags => [CardTag.Strike, ExpansionDaoTags.RenDao];
    public override decimal ModifyDamageAdditive(Creature? target, decimal amount, ValueProp props,
        Creature? dealer, CardModel? cardSource, CardPlay? cardPlay) =>
        cardSource == this && props.IsPoweredAttack() ? 3 * Powers.HumanWill.Count(this) : 0;
}

// 砺锋
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class StartHone() : OpeningCard(OpeningFamily.Paths, OpeningRole.Attack, 7, 4)
{
    public override int Rank => 0;
    public override IEnumerable<CardTag> Tags => [CardTag.Strike, ExpansionDaoTags.RenDao];
}

// 结茧
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class StartCocoon() : OpeningCard(OpeningFamily.Paths, OpeningRole.Defense, 6, 2)
{
    public override int Rank => 0;
    public override IEnumerable<CardTag> Tags => [CardTag.Defend, ExpansionDaoTags.RenDao];
    public override decimal ModifyBlockAdditive(Creature target, decimal block, ValueProp props,
        CardModel? cardSource, CardPlay? cardPlay) =>
        cardSource == this && props.IsPoweredCardOrMonsterMoveBlock() ? 2 * Powers.HumanWill.Count(this) : 0;
}

// 青铜舍利蛊·初修
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class StartRelic() : OpeningCard(OpeningFamily.Paths, OpeningRole.Support, 3, 2)
{
    public override int Rank => 1;
    public override IEnumerable<CardTag> Tags => [ExpansionDaoTags.RenDao];
}
