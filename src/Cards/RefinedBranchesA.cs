using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Interop.AutoRegistration;

namespace GZR_KZB.Cards;

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class DuanNianRenGu() : BranchGu("wisdom", 1, CardType.Attack, TargetType.AnyEnemy)
{
    public override int Rank => 5;
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new DamageVar(10, ValueProp.Move), PowerVarWithTip<VulnerablePower>(1), PowerVarWithTip<YiPower>(1)];

    protected override async Task Resolve(PlayerChoiceContext context, CardPlay play)
    {
        var target = play.Target!;
        if (target.CurrentHp * 2 <= target.MaxHp)
            await PowerCmd.Apply<VulnerablePower>(context, target, DynamicVars[nameof(VulnerablePower)].BaseValue, Owner.Creature, this);
        else
            await PowerCmd.Apply<YiPower>(context, Owner.Creature, DynamicVars[nameof(YiPower)].BaseValue, Owner.Creature, this);

        if (target.IsAlive && Owner.Creature.IsAlive)
            await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, play).Targeting(target).Execute(context);
    }

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(3);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class LiFengDieGu() : BranchGu("wind", 1, CardType.Attack, TargetType.AnyEnemy)
{
    public override int Rank => 5;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(5, ValueProp.Move)];

    protected override async Task Resolve(PlayerChoiceContext context, CardPlay play)
    {
        var drawn = await CardPileCmd.Draw(context, 1, Owner);
        // Wind marks may have killed the chosen target during the draw.
        if (!Owner.Creature.IsAlive || play.Target is not { IsAlive: true } target) return;
        var wind = drawn.Any(c => GuZhenRenTagRules.HasEffectiveTag(c, GuZhenRenTags.FengDao));
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, play)
            .Targeting(target).WithHitCount(wind ? 3 : 2).Execute(context);
    }

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(2);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class KongNangGu() : BranchGu("theft", 1, CardType.Skill, TargetType.AnyEnemy)
{
    public override int Rank => 5;
    public override bool GainsBlock => true;
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new DynamicVar("Steal", 5), new BlockVar(9, ValueProp.Move)];

    protected override async Task Resolve(PlayerChoiceContext context, CardPlay play)
    {
        var stolen = await StealBlock(context, play);
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, play);
        if (stolen == 0) await CardPileCmd.Draw(context, 1, Owner);
    }

    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(3);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class ManZhanGu() : BranchGu("food", 1, CardType.Skill, TargetType.Self)
{
    public override int Rank => 5;
    public override bool GainsBlock => true;
    protected override IEnumerable<IHoverTip> AdditionalHoverTips => [.. base.AdditionalHoverTips, CanonTips.Tip("NOURISH")];
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new BlockVar(9, ValueProp.Move), new PowerVar<VigorPower>(4)];

    protected override async Task Resolve(PlayerChoiceContext context, CardPlay play)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, play);
        var vigor = DynamicVars[nameof(VigorPower)].BaseValue + 2 * Math.Min(Nourishment.Meals(Owner), 3);
        await PowerCmd.Apply<VigorPower>(context, Owner.Creature, vigor, Owner.Creature, this);
    }

    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(3);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class CaiJianGu() : BranchGu("gu", 1, CardType.Skill, TargetType.Self)
{
    public override int Rank => 5;
    public override bool GainsBlock => true;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<IHoverTip> AdditionalHoverTips => CanonTips.Group(base.AdditionalHoverTips, "GROUP");
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(9, ValueProp.Move)];

    protected override async Task Resolve(PlayerChoiceContext context, CardPlay play)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, play);
        var emerged = PileType.Exhaust.GetPile(Owner).Cards.Any(c =>
            GuZhenRenTagRules.HasEffectiveTag(c, GuZhenRenTags.GuChongDao));
        var drawn = await CardPileCmd.Draw(context, emerged ? 2 : 1, Owner);
        foreach (var card in drawn)
            if (card.Pile?.Type == PileType.Hand && card.IsUpgradable) CardCmd.Upgrade(card);
    }

    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(3);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class ZhuanFuGu() : BranchGu("luck", 1, CardType.Attack, TargetType.AnyEnemy), IProbabilityCard
{
    public override int Rank => 5;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [GuZhenRenKeywords.GaiLv];
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new DamageVar(10, ValueProp.Move), new ProbabilityVar("Chance", 50), new DynamicVar("Increase", 20)];

    public void IncreaseBaseChance(decimal percentagePoints)
    {
        var chance = DynamicVars["Chance"];
        chance.BaseValue = Math.Clamp(chance.BaseValue + percentagePoints, 0m, 100m);
    }

    protected override async Task Resolve(PlayerChoiceContext context, CardPlay play)
    {
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, play).Targeting(play.Target!).Execute(context);
        if (!Owner.Creature.IsAlive || CombatState?.HittableEnemies.Any() != true) return;
        if (ProbabilitySystem.Roll(this, DynamicVars["Chance"].BaseValue))
            await CardPileCmd.Draw(context, 2, Owner);
        else
            ProbabilitySystem.IncreaseHandProbabilities(Owner, DynamicVars["Increase"].BaseValue);
    }

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(3);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class LiangYiChiGu() : BranchGu("rule", 1, CardType.Attack, TargetType.AnyEnemy)
{
    public override int Rank => 5;
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new DamageVar(10, ValueProp.Move), new DynamicVar("TempStr", 2)];

    protected override async Task Resolve(PlayerChoiceContext context, CardPlay play)
    {
        var target = play.Target!;
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, play).Targeting(target).Execute(context);
        if (!Owner.Creature.IsAlive || CombatState?.HittableEnemies.Any() != true) return;
        var amount = DynamicVars["TempStr"].BaseValue;
        await PowerCmd.Apply<FlexPotionPower>(context, Owner.Creature, amount, Owner.Creature, this);
        if (target.IsAlive) await PowerCmd.Apply<LuDaoStrengthDownPower>(context, target, amount, Owner.Creature, this);
    }

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(3);
}
