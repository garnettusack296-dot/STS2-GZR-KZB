using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Interop.AutoRegistration;

namespace GZR_KZB.Cards;

internal static class RefiningHand
{
    // Take a snapshot of combat copies only. Already-upgraded cards don't consume a slot.
    internal static void UpgradeLeft(CardModel source, int count)
    {
        var cards = PileType.Hand.GetPile(source.Owner).Cards.Where(c => c.IsUpgradable).Take(count).ToArray();
        foreach (var card in cards) CardCmd.Upgrade(card);
    }
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class CuiHuoGu() : RefiningCard(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy)
{
    public override int Rank => 1;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(9, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, play).Targeting(play.Target!).Execute(context);
        await Refine.Add(context, this, 1);
    }

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(3);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class WenLuGu() : RefiningCard(1, CardType.Skill, CardRarity.Common, TargetType.Self)
{
    public override int Rank => 1;
    public override bool GainsBlock => true;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(7, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, play);
        await Refine.Add(context, this, 1);
    }

    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(3);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class FengMo() : RefiningCard(1, CardType.Attack, CardRarity.Common, TargetType.AllEnemies)
{
    public override int Rank => 0;
    public override IEnumerable<CardTag> Tags => [ExpansionDaoTags.LianDao, GuZhenRenTags.FengDao];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(5, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, play)
            .TargetingAllOpponents(CombatState!).Execute(context);
        await Refine.Add(context, this, 1);
        await CardPileCmd.Draw(context, 1, Owner);
    }

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(3);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class NingCuiGu() : RefiningCard(1, CardType.Skill, CardRarity.Common, TargetType.Self)
{
    public override int Rank => 2;
    public override bool GainsBlock => true;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(6, ValueProp.Move), new DynamicVar("Refine", 1)];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, play);
        RefiningHand.UpgradeLeft(this, DynamicVars["Refine"].IntValue);
    }

    protected override void OnUpgrade() => DynamicVars["Refine"].UpgradeValueBy(1);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class RongCaiGu() : RefiningCard(0, CardType.Skill, CardRarity.Common, TargetType.Self)
{
    public override int Rank => 2;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar(1)];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        await Refine.Add(context, this, 1);
        await CardPileCmd.Draw(context, DynamicVars.Cards.BaseValue, Owner);
    }

    protected override void OnUpgrade() => DynamicVars.Cards.UpgradeValueBy(1);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class LengCuiGu() : RefiningCard(1, CardType.Skill, CardRarity.Common, TargetType.Self)
{
    public override int Rank => 3;
    public override bool GainsBlock => true;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Retain];
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new BlockVar(8, ValueProp.Move), new PowerVar<BlockNextTurnPower>(4)];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        var hot = Refine.Heat(Owner.Creature) > 0;
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, play);
        if (hot) await PowerCmd.Apply<BlockNextTurnPower>(context, Owner.Creature,
            DynamicVars["BlockNextTurnPower"].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(3);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class DingHuoGu() : RefiningCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    public override int Rank => 4;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("Marks", 1)];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        await Refine.Mark(context, this, DynamicVars["Marks"].IntValue);
        await Refine.Add(context, this, 3);
    }

    protected override void OnUpgrade() => DynamicVars["Marks"].UpgradeValueBy(1);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class FengXiangGu() : RefiningCard(1, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
{
    public override int Rank => 4;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(4, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, play)
            .Targeting(play.Target!).WithHitCount(2).Execute(context);
        await Refine.Add(context, this, 2);
    }

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(2);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class BingLian() : RefiningCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    public override int Rank => 0;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar(2)];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        await Refine.Add(context, this, 1);
        var drawn = await CardPileCmd.Draw(context, DynamicVars.Cards.BaseValue, Owner);
        foreach (var card in drawn)
            if (card.Pile?.Type == PileType.Hand && !card.ShouldRetainThisTurn) card.GiveSingleTurnRetain();
    }

    protected override void OnUpgrade() => DynamicVars.Cards.UpgradeValueBy(1);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class JingLianGu() : RefiningCard(2, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
{
    public override int Rank => 5;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(15, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, play).Targeting(play.Target!).Execute(context);
        RefiningHand.UpgradeLeft(this, 2);
        await Refine.Add(context, this, 1);
    }

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(5);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class ShuiLianGu() : RefiningCard(2, CardType.Skill, CardRarity.Rare, TargetType.Self)
{
    public override int Rank => 8;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar(2)];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        await Refine.Mark(context, this, 2);
        await Refine.Add(context, this, 3);
        await CardPileCmd.Draw(context, DynamicVars.Cards.BaseValue, Owner);
    }

    protected override void OnUpgrade() => DynamicVars.Cards.UpgradeValueBy(1);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class QiangLianGu() : RefiningCard(1, CardType.Skill, CardRarity.Rare, TargetType.AnyEnemy)
{
    public override int Rank => 8;
    public override bool GainsBlock => true;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("Steal", 10), PowerVarWithTip<WeakPower>(2)];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        var target = play.Target!;
        await StealBlock(context, play);
        if (target.IsAlive) await PowerCmd.Apply<WeakPower>(context, target,
            DynamicVars["WeakPower"].BaseValue, Owner.Creature, this);
        await Refine.Add(context, this, 3);
    }

    protected override void OnUpgrade() => DynamicVars["WeakPower"].UpgradeValueBy(1);
}
