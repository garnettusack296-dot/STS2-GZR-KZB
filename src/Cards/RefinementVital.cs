using GZR_KZB.Powers;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Interop.AutoRegistration;

namespace GZR_KZB.Cards;

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class ShengLianGu() : PathVitalGu(0)
{
    public override IEnumerable<CardTag> Tags => [ExpansionDaoTags.LianDao];
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new DynamicVar("Refine", 1), new DynamicVar("Marks", 1), new DynamicVar("Heat", 2), new EnergyVar(0)];

    protected override void Grow(int rank)
    {
        SetValue("Refine", rank >= 9 ? 3 : rank >= 6 ? 2 : 1);
        SetValue("Marks", rank >= 7 ? 3 : rank >= 4 ? 2 : 1);
        SetValue("Heat", rank >= 6 ? 3 : 2);
        SetValue("Energy", rank >= 9 ? 1 : 0);
    }

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        var body = Owner.Creature;
        if (!play.IsFirstInSeries || IsDupe || IsClone) return;
        RefiningHand.UpgradeHand(this, DynamicVars["Refine"].IntValue);
        if (!body.HasPower<ShengLianPower>())
            await PowerCmd.Apply<ShengLianPower>(context, body, 1, body, this);
        await Refine.Mark(context, this, DynamicVars["Marks"].IntValue);
        await Refine.Add(context, this, DynamicVars["Heat"].IntValue);
        if (DynamicVars.Energy.BaseValue > 0) await PlayerCmd.GainEnergy(DynamicVars.Energy.BaseValue, Owner);
    }
}

public abstract class RefinementToken(CardType type, TargetType target)
    : ExtensionGuCardBase(0, type, CardRarity.Token, target, upgrades: false)
{
    public sealed override bool CanBeGeneratedInCombat => false;
    public sealed override bool CanBeGeneratedByModifiers => false;
    public sealed override bool IsAllowedInBlitz => false;
    public sealed override IEnumerable<CardTag> Tags => [ExpansionDaoTags.LianDao];
    public sealed override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected sealed override void OnUpgrade() { }
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class ChiRenToken() : RefinementToken(CardType.Attack, TargetType.AnyEnemy)
{
    public override int Rank => 0;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(8, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play) =>
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, play)
            .Targeting(play.Target!).WithHitFx("vfx/vfx_attack_slash").Execute(context);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class YuYiToken() : RefinementToken(CardType.Skill, TargetType.Self)
{
    public override int Rank => 0;
    public override bool GainsBlock => true;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(7, ValueProp.Move)];

    protected override Task OnPlay(PlayerChoiceContext context, CardPlay play) =>
        CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, play);
}
