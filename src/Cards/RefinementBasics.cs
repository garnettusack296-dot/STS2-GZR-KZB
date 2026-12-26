using GZR_KZB.Powers;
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
    // Only held combat copies. A Vital Gu grows with the aperture, never with this effect.
    internal static void UpgradeHeld(CardModel source, IEnumerable<CardModel> cards, int count = int.MaxValue)
    {
        var hand = PileType.Hand.GetPile(source.Owner);
        var selected = cards.Where(c => c.Pile == hand && c is not AbstractBenMingGuCard && c.IsUpgradable)
            .OrderBy(c => c.Tags.Any(ShengLianPower.IsRefinement)).Take(count).ToArray();
        foreach (var card in selected) CardCmd.Upgrade(card);
    }

    internal static void UpgradeHand(CardModel source, int count, bool attacksOnly = false) =>
        UpgradeHeld(source, PileType.Hand.GetPile(source.Owner).Cards.Where(c => !attacksOnly || c.Type == CardType.Attack), count);

    // Look at current costs and keep the first tie. Quenching may keep a zero; a discount may not waste itself on one.
    internal static CardModel? MostExpensive(CardModel source, bool toRetain)
    {
        CardModel? best = null;
        var highest = toRetain ? -1 : 0;
        foreach (var card in PileType.Hand.GetPile(source.Owner).Cards)
        {
            if (card.EnergyCost.CostsX || card.EnergyCost.Canonical < 0 || (toRetain && card.ShouldRetainThisTurn)) continue;
            int cost = card.EnergyCost.GetResolved();
            if (cost <= highest) continue;
            highest = cost;
            best = card;
        }
        return best;
    }
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class CuiHuoGu() : RefiningCard(0, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy)
{
    public override int Rank => 1;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(4, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        RefiningHand.UpgradeHand(this, 1, attacksOnly: true);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, play).Targeting(play.Target!).Execute(context);
        await Refine.Add(context, this, 1);
    }

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(2);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class WenLuGu() : RefiningCard(0, CardType.Skill, CardRarity.Common, TargetType.Self)
{
    public override int Rank => 1;
    public override bool GainsBlock => true;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(4, ValueProp.Move), new PowerVar<BlockNextTurnPower>(2)];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, play);
        await PowerCmd.Apply<BlockNextTurnPower>(context, Owner.Creature,
            DynamicVars[nameof(BlockNextTurnPower)].BaseValue, Owner.Creature, this);
        await Refine.Add(context, this, 1);
    }

    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(2);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class FengMo() : RefiningCard(1, CardType.Attack, CardRarity.Common, TargetType.AllEnemies)
{
    public override int Rank => 0;
    public override IEnumerable<CardTag> Tags => [ExpansionDaoTags.LianDao, GuZhenRenTags.FengDao];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(5, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, play).TargetingAllOpponents(CombatState!).Execute(context);
        await Refine.Add(context, this, 1);
        await CardPileCmd.Draw(context, 1, Owner);
    }

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(3);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class NingCuiGu() : RefiningCard(0, CardType.Skill, CardRarity.Common, TargetType.Self)
{
    public override int Rank => 2;
    public override bool GainsBlock => true;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(3, ValueProp.Move), new DynamicVar("Refine", 1)];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, play);
        RefiningHand.UpgradeHand(this, DynamicVars["Refine"].IntValue);
    }

    protected override void OnUpgrade() => DynamicVars["Refine"].UpgradeValueBy(1);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class RongCaiGu() : RefiningCard(0, CardType.Skill, CardRarity.Common, TargetType.Self)
{
    public override int Rank => 2;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    public override bool CanBeGeneratedInCombat => false;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar(1)];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        var smelted = await RefiningMaterials.ExhaustOne(context, this, static c => c is not AbstractBenMingGuCard);
        if (!Owner.Creature.IsAlive) return;
        await CardPileCmd.Draw(context, DynamicVars.Cards.BaseValue + (smelted == null ? 0 : 1), Owner);
        await Refine.Add(context, this, 1);
    }

    protected override void OnUpgrade() => DynamicVars.Cards.UpgradeValueBy(1);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class LengCuiGu() : RefiningCard(0, CardType.Skill, CardRarity.Common, TargetType.Self)
{
    public override int Rank => 3;
    public override bool GainsBlock => true;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(4, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, play);
        RefiningHand.MostExpensive(this, toRetain: true)?.GiveSingleTurnRetain();
    }

    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(3);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class DingHuoGu() : RefiningCard(0, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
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
public sealed class FengXiangGu() : RefiningCard(0, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    public override int Rank => 4;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    public override bool CanBeGeneratedInCombat => false;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("Discount", 1)];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        await CardPileCmd.Draw(context, 1, Owner);
        if (RefiningHand.MostExpensive(this, toRetain: false) is { } card)
        {
            var cost = Math.Max(0, card.EnergyCost.GetResolved() - DynamicVars["Discount"].IntValue);
            card.EnergyCost.SetThisTurnOrUntilPlayed(cost, reduceOnly: true);
        }
        await Refine.Add(context, this, 1);
    }

    protected override void OnUpgrade() => DynamicVars["Discount"].UpgradeValueBy(1);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class BingLian() : RefiningCard(0, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    public override int Rank => 0;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    public override bool CanBeGeneratedInCombat => false;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar(1)];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        var drawn = await CardPileCmd.Draw(context, DynamicVars.Cards.BaseValue, Owner);
        foreach (var card in drawn)
            if (card.Pile?.Type == PileType.Hand && !card.ShouldRetainThisTurn) card.GiveSingleTurnRetain();
        await Refine.Add(context, this, 1);
    }

    protected override void OnUpgrade() => DynamicVars.Cards.UpgradeValueBy(1);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class JingLianGu() : RefiningCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    public override int Rank => 5;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        if (IsUpgraded) await CardPileCmd.Draw(context, 1, Owner);
        RefiningHand.UpgradeHand(this, int.MaxValue);
        await Refine.Add(context, this, 1);
    }

    protected override void OnUpgrade() { }
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class ShuiLianGu() : RefiningCard(1, CardType.Skill, CardRarity.Rare, TargetType.Self)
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
