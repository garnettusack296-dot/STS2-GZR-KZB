#if !MY_GUZHENREN
using GZR_KZB.Core;
using GZR_KZB.Powers;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Interop.AutoRegistration;

namespace GZR_KZB.Cards;

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class LangHaoGu() : ExtensionGuCardBase(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy)
{
    public override int Rank => 4;
    public override IEnumerable<CardTag> Tags => [ExpansionDaoTags.NuDao];
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new PowerVar<WolfPackPower>(1), new DamageVar(7m, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        ArgumentNullException.ThrowIfNull(play.Target);
        await WolfPackPower.Rally(context, this, DynamicVars[nameof(WolfPackPower)].IntValue);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, play).Targeting(play.Target).Execute(context);
        if (Owner.Creature.GetPower<WolfPackPower>() is { } pack) await pack.Strike(context, play.Target);
    }

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(3m);
}

// The smoke heals the wolves, not the Gu Master: wounded packs return to the fight.
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class LangYanGu() : ExtensionGuCardBase(1, CardType.Skill, CardRarity.Common, TargetType.Self)
{
    public override int Rank => 4;
    public override IEnumerable<CardTag> Tags => [ExpansionDaoTags.NuDao];
    public override bool GainsBlock => true;
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new BlockVar(8m, ValueProp.Move), new PowerVar<WolfPackPower>(2), new DynamicVar("Tend", 6)];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, play);
        await WolfPackPower.Rally(context, this, DynamicVars[nameof(WolfPackPower)].IntValue);
        if (Retinue.Team(Owner).FirstOrDefault() is { } guard && guard.CurrentHp < guard.MaxHp)
            await CreatureCmd.Heal(guard, DynamicVars["Tend"].BaseValue);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(3m);
        DynamicVars["Tend"].UpgradeValueBy(3m);
    }
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class LangGuGu() : ExtensionGuCardBase(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    public override int Rank => 4;
    public override IEnumerable<CardTag> Tags => [ExpansionDaoTags.NuDao];
    public override bool GainsBlock => true;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(2m, ValueProp.Unpowered), new CardsVar(2)];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        var owner = Owner.Creature;
        var count = Math.Min(5, (owner.GetPower<WolfPackPower>()?.Amount ?? 0) + Retinue.Team(Owner).Count());
        if (count > 0) await CreatureCmd.GainBlock(owner, count * DynamicVars.Block.BaseValue, ValueProp.Unpowered, play);
        await CardPileCmd.Draw(context, DynamicVars.Cards.BaseValue, Owner);
    }

    protected override void OnUpgrade() => DynamicVars.Cards.UpgradeValueBy(1);
}
#endif
