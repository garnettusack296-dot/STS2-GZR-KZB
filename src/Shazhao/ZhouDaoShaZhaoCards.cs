using GuZhenRen.CardPools;
using GuZhenRen.Tags;
using GZR_KZB.Cards;
using GZR_KZB.Powers;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Interop.AutoRegistration;

namespace GZR_KZB.Shazhao;

/// <summary>
/// 杀招：度日如年。全体 2 虚弱；敌方延迟推进 2(3) 回合，本回合延迟威力 +50%(+75%)。
/// </summary>
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class DuRiRuNian : ExtensionShaZhaoCardBase
{
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.ZhouDao];

    public DuRiRuNian() : base(1, CardType.Skill, TargetType.AllEnemies, upgrades: true) { }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        foreach (var enemy in CombatState!.HittableEnemies.Where(e => e.IsAlive).ToList())
        {
            await PowerCmd.Apply<WeakPower>(choiceContext, enemy, 2m, Owner.Creature, this);
        }

        var boost = IsUpgraded ? 75m : 50m;
        await PowerCmd.Apply<ZhouDaoDelayBoostPower>(choiceContext, Owner.Creature, boost, Owner.Creature, this);
        await ZhouDaoDelayHelper.AdvanceAllDelaysAsync(
            choiceContext,
            Owner.Creature,
            IsUpgraded ? 3 : 2,
            includePlayer: false,
            includeEnemies: true);
    }

    protected override void OnUpgrade() { }
}

/// <summary>
/// 杀招：三息后现。每回合开始额外抽 1(2) 张牌，且每回合首张延迟牌倒计时 -1。
/// </summary>
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class SanXiHouXian : ExtensionShaZhaoCardBase
{
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.ZhouDao];

    public SanXiHouXian() : base(1, CardType.Power, TargetType.Self, upgrades: true) { }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<SanXiHouXianPower>(choiceContext, Owner.Creature, IsUpgraded ? 2m : 1m, Owner.Creature, this);
    }

    protected override void OnUpgrade() { }
}

/// <summary>
/// 杀招：后患无穷。消耗。本回合免疫敌方攻击伤害，但 2 回合后承受 1.2(1.0) 倍反噬，同时给全体敌人埋下 1.0(1.5) 倍 2 回合炸弹。
/// </summary>
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class HouHuanWuQiong : ExtensionShaZhaoCardBase
{
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.ZhouDao];
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    public HouHuanWuQiong() : base(2, CardType.Skill, TargetType.Self, upgrades: true) { }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var power = await PowerCmd.Apply<HouHuanShieldPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
        if (power != null)
        {
            power.IsUpgradedEffect = IsUpgraded;
        }
    }

    protected override void OnUpgrade() { }
}

/// <summary>
/// 杀招：年富力强。保底一击，每张实际消耗的岁影或年蛊·虚追加基础伤害与临时力量。
/// </summary>
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class NianFuLiQiang : ExtensionShaZhaoCardBase
{
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.ZhouDao];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(14m, ValueProp.Move),
        new DynamicVar("BonusDamage", 12m),
        new DynamicVar("TempStr", 2m)
    ];

    public NianFuLiQiang() : base(1, CardType.Attack, TargetType.AnyEnemy, upgrades: true) { }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        var hand = PileType.Hand.GetPile(Owner);
        var targets = hand.Cards.Where(c => c is SuiYingToken or NianGuXuToken).ToList();
        var count = 0;
        foreach (var card in targets)
        {
            if (card.Pile != hand) continue;
            await CardCmd.Exhaust(choiceContext, card);
            if (card.Pile?.Type == PileType.Exhaust) count++;
        }

        // Synthesis consumes Year Gu itself. The move must still work without another generator.
        var totalDmg = DynamicVars.Damage.BaseValue + DynamicVars["BonusDamage"].BaseValue * count;
        await DamageCmd.Attack(totalDmg)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx(VfxCmd.heavyBluntPath)
            .Execute(choiceContext);

        if (count == 0) return;
        var strGain = DynamicVars["TempStr"].BaseValue * count;
        // The concrete temporary power grants strength itself and takes it back at turn end.
        await PowerCmd.Apply<FlexPotionPower>(choiceContext, Owner.Creature, strGain, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(4m);
        DynamicVars["BonusDamage"].UpgradeValueBy(4m);
        DynamicVars["TempStr"].UpgradeValueBy(1m);
    }
}

/// <summary>
/// 杀招：流年不利。给目标埋下三重流年劫：1回合后 2虚弱2易伤 → 2回合后 20(26) 伤 → 3回合后 35(45) 伤。
/// </summary>
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class LiuNianBuLi : ExtensionShaZhaoCardBase
{
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.ZhouDao];

    public LiuNianBuLi() : base(2, CardType.Skill, TargetType.AnyEnemy, upgrades: true) { }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        var delay = await PowerCmd.Apply<LiuNianBuLiDelayPower>(choiceContext, cardPlay.Target, 3m, Owner.Creature, this);
        if (delay != null)
        {
            delay.IsUpgradedEffect = IsUpgraded;
        }
    }

    protected override void OnUpgrade() { }
}

/// <summary>
/// 四季杀招：春剪（单体锐剪）。无视格挡造成 30(38) 点伤害；若目标带有延迟效果，伤害额外 +50%。
/// </summary>
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class ChunJian : ExtensionShaZhaoCardBase
{
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.ZhouDao];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(30m, ValueProp.Move | ValueProp.Unblockable)
    ];

    public ChunJian() : base(2, CardType.Attack, TargetType.AnyEnemy, upgrades: true) { }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        var hasDelay = cardPlay.Target.Powers.OfType<IZhouDaoDelayPower>().Any();
        var dmg = hasDelay ? Math.Floor(DynamicVars.Damage.BaseValue * 1.5m) : DynamicVars.Damage.BaseValue;
        await PiercingHit(choiceContext, cardPlay, dmg);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(8m);
    }
}

/// <summary>
/// 四季杀招：夏扇（群体狂澜）。对全体敌人造成 25(31) 伤，并立刻引爆敌方所有延迟效果（威力 +50%）。
/// </summary>
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class XiaShan : ExtensionShaZhaoCardBase
{
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.ZhouDao];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(25m, ValueProp.Move)
    ];

    public XiaShan() : base(2, CardType.Attack, TargetType.AllEnemies, upgrades: true) { }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .TargetingAllOpponents(CombatState!)
            .WithHitFx(VfxCmd.heavyBluntPath)
            .Execute(choiceContext);

        await ZhouDaoDelayHelper.AdvanceAllDelaysAsync(
            choiceContext,
            Owner.Creature,
            99,
            includePlayer: false,
            includeEnemies: true,
            extraMultiplier: 0.5m);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(6m);
    }
}

/// <summary>
/// 四季杀招：秋毫（侦查破绽）。每回合开始给予所有敌人 1(2) 层易伤并抽 1 牌。
/// </summary>
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class QiuHao : ExtensionShaZhaoCardBase
{
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.ZhouDao];

    public QiuHao() : base(1, CardType.Power, TargetType.Self, upgrades: true) { }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<QiuHaoPower>(choiceContext, Owner.Creature, IsUpgraded ? 2m : 1m, Owner.Creature, this);
    }

    protected override void OnUpgrade() { }
}

/// <summary>
/// 四季杀招：冬裘（寒霜强防）。每回合结束获 12 点格挡（每层），受敌方攻击时给予攻击者 1 层虚弱。
/// </summary>
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class DongQiu : ExtensionShaZhaoCardBase
{
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.ZhouDao];

    public DongQiu() : base(2, CardType.Power, TargetType.Self, upgrades: true) { }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<DongQiuPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        EnergyCost.UpgradeBy(-1);
    }
}
