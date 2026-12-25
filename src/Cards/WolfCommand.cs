#if !MY_GUZHENREN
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
public sealed class YuLangGu() : PathVitalGu(1, CardType.Attack)
{
    public override IEnumerable<CardTag> Tags => [ExpansionDaoTags.NuDao];
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new PowerVar<WolfPackPower>(2), new DamageVar(10m, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        await WolfPackPower.Rally(context, this, DynamicVars[nameof(WolfPackPower)].IntValue);
        await Hit(context, play);
    }

    protected override void Grow(int rank)
    {
        SetPower<WolfPackPower>(rank >= 9 ? 5 : rank >= 7 ? 4 : rank >= 4 ? 3 : 2);
        SetValue("Damage", rank + 9);
    }
}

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
        [new BlockVar(8m, ValueProp.Move), new PowerVar<WolfPackPower>(2)];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, play);
        await WolfPackPower.Rally(context, this, DynamicVars[nameof(WolfPackPower)].IntValue);
    }

    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(3m);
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
        if (owner.GetPower<WolfPackPower>() is { Amount: > 0 } pack)
            await CreatureCmd.GainBlock(owner, pack.Amount * DynamicVars.Block.BaseValue, ValueProp.Unpowered, play);
        await CardPileCmd.Draw(context, DynamicVars.Cards.BaseValue, Owner);
    }

    protected override void OnUpgrade() => DynamicVars.Cards.UpgradeValueBy(1);
}
#endif
