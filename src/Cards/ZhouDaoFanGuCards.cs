using GuZhenRen.CardPools;
using GuZhenRen.Tags;
using GZR_KZB.Powers;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Interop.AutoRegistration;

namespace GZR_KZB.Cards;

/// <summary>
/// 三转凡蛊：刻蛊（普通，攻击）。造成 5(7) 伤；埋下刻痕：2 回合后造成 12(16) 伤。
/// </summary>
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class KeGu : ExtensionGuCardBase
{
    public override int Rank => 3;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.ZhouDao];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(5m, ValueProp.Move),
        new DynamicVar("DelayDamage", 12m)
    ];

    public KeGu() : base(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy) { }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);

        if (cardPlay.Target.IsAlive)
        {
            if (cardPlay.Target.GetPower<KeHenDelayPower>() is { } existing)
            {
                existing.StoredDamage += DynamicVars["DelayDamage"].BaseValue;
                existing.Flash();
            }
            else
            {
                var turns = ZhouDaoDelayHelper.GetEffectiveDelayTurns(Owner.Creature, true, 2);
                var delay = await PowerCmd.Apply<KeHenDelayPower>(choiceContext, cardPlay.Target, turns, Owner.Creature, this);
                if (delay != null)
                {
                    delay.StoredDamage = DynamicVars["DelayDamage"].BaseValue;
                }
            }
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(2m);
        DynamicVars["DelayDamage"].UpgradeValueBy(4m);
    }
}

/// <summary>
/// 四转凡蛊：月蛊（普通，技能）。给目标 1(2) 虚弱；埋下月蚀：2 回合后造成 10(14) 伤并挂 2 易伤。
/// </summary>
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class YueGu : ExtensionGuCardBase
{
    public override int Rank => 4;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.ZhouDao];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<WeakPower>(1m),
        new DynamicVar("DelayDamage", 10m)
    ];

    public YueGu() : base(1, CardType.Skill, CardRarity.Common, TargetType.AnyEnemy) { }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await PowerCmd.Apply<WeakPower>(choiceContext, cardPlay.Target, DynamicVars["WeakPower"].BaseValue, Owner.Creature, this);

        if (cardPlay.Target.GetPower<YueShiDelayPower>() is { } existing)
        {
            existing.StoredDamage += DynamicVars["DelayDamage"].BaseValue;
            existing.Flash();
        }
        else
        {
            var turns = ZhouDaoDelayHelper.GetEffectiveDelayTurns(Owner.Creature, true, 2);
            var delay = await PowerCmd.Apply<YueShiDelayPower>(choiceContext, cardPlay.Target, turns, Owner.Creature, this);
            if (delay != null)
            {
                delay.StoredDamage = DynamicVars["DelayDamage"].BaseValue;
            }
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars["WeakPower"].UpgradeValueBy(1m);
        DynamicVars["DelayDamage"].UpgradeValueBy(4m);
    }
}

/// <summary>
/// 五转凡蛊：回溯蛊（普通，技能）。获 7(10) 格挡；从弃牌堆选 1 张牌放回抽牌堆顶（升级后下次抽到费 -1）。
/// </summary>
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class HuiSuGu : ExtensionGuCardBase
{
    public override int Rank => 5;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.ZhouDao];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(7m, ValueProp.Move)
    ];

    public HuiSuGu() : base(1, CardType.Skill, CardRarity.Common, TargetType.Self) { }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);

        var discard = PileType.Discard.GetPile(Owner);
        if (discard.Cards.Count == 0)
        {
            return;
        }

        var prefs = new CardSelectorPrefs(new LocString("card_selection", "GZR_KZB_SELECT_HUISU_ONE"), 0, 1);
        var selected = (await CardSelectCmd.FromSimpleGrid(choiceContext, discard.Cards.ToList(), Owner, prefs)).FirstOrDefault();
        if (selected != null)
        {
            if (IsUpgraded)
            {
                selected.EnergyCost.SetThisTurnOrUntilPlayed(Math.Max(0, selected.EnergyCost.GetResolved() - 1));
            }

            await CardPileCmd.Add(selected, PileType.Draw, CardPilePosition.Top);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(3m);
    }
}

/// <summary>
/// 五转凡蛊：山如故（普通，技能）。获 8(11) 格挡；若本场已掉过血，额外获 6(9) 格挡。
/// </summary>
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class ShanRuGu : ExtensionGuCardBase
{
    public override int Rank => 5;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.ZhouDao];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(8m, ValueProp.Move),
        new DynamicVar("ExtraBlock", 6m)
    ];

    public ShanRuGu() : base(1, CardType.Skill, CardRarity.Common, TargetType.Self) { }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        if (Owner.Creature.CurrentHp < Owner.Creature.MaxHp)
        {
            await CreatureCmd.GainBlock(Owner.Creature, DynamicVars["ExtraBlock"].BaseValue, ValueProp.Move, cardPlay);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(3m);
        DynamicVars["ExtraBlock"].UpgradeValueBy(3m);
    }
}

/// <summary>
/// 五转凡蛊：江如故（罕见，技能）。获 6(8) 格挡；给自己埋下江流：1 回合后获 10(14) 格挡并抽 1 牌。
/// </summary>
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class JiangRuGu : ExtensionGuCardBase
{
    public override int Rank => 5;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.ZhouDao];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(6m, ValueProp.Move),
        new DynamicVar("DelayBlock", 10m)
    ];

    public JiangRuGu() : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self) { }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        if (Owner.Creature.GetPower<JiangLiuDelayPower>() is { } existing)
        {
            existing.StoredBlock += DynamicVars["DelayBlock"].BaseValue;
            existing.Flash();
        }
        else
        {
            var turns = ZhouDaoDelayHelper.GetEffectiveDelayTurns(Owner.Creature, false, 1);
            var delay = await PowerCmd.Apply<JiangLiuDelayPower>(choiceContext, Owner.Creature, turns, Owner.Creature, this);
            if (delay != null)
            {
                delay.StoredBlock = DynamicVars["DelayBlock"].BaseValue;
            }
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(2m);
        DynamicVars["DelayBlock"].UpgradeValueBy(4m);
    }
}

/// <summary>
/// 五转凡蛊：三更蛊（罕见，0费技能）。失去 3 生命；获 2 能量、抽 1(2) 牌，所有延迟倒计时 -1 回合。
/// </summary>
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class SanGengGu : ExtensionGuCardBase
{
    public override int Rank => 5;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.ZhouDao];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CardsVar(1),
        new EnergyVar(2)
    ];

    public SanGengGu() : base(0, CardType.Skill, CardRarity.Uncommon, TargetType.Self) { }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.Damage(choiceContext, Owner.Creature, 3m, ValueProp.Unblockable | ValueProp.Unpowered, this, cardPlay);
        await PlayerCmd.GainEnergy(DynamicVars.Energy.BaseValue, Owner);
        await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.BaseValue, Owner);
        await ZhouDaoDelayHelper.AdvanceAllDelaysAsync(choiceContext, Owner.Creature, 1);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Cards.UpgradeValueBy(1m);
    }
}
