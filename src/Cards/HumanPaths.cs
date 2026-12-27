using GZR_KZB.Powers;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Interop.AutoRegistration;

namespace GZR_KZB.Cards;

public abstract class HumanCard(int cost, CardType type, CardRarity rarity, TargetType target)
    : ExtensionGuCardBase(cost, type, rarity, target)
{
    public sealed override IEnumerable<CardTag> Tags => [ExpansionDaoTags.RenDao];

    // The old cocoon chain still reacts to its former partners without giving
    // miscellaneous Gu access to the new Human reward or killer-move pools.
    internal static bool Material(CardModel card) =>
        GuZhenRenTagRules.HasEffectiveTag(card, GuZhenRenTags.GuChongDao) ||
        GuZhenRenTagRules.HasEffectiveTag(card, ExpansionDaoTags.RenDao);

    private static bool CanTrain(CardModel c) => HumanWill.Eligible(c) && c.IsUpgradable;

    internal static int UpgradeLeft(CardModel source, int limit)
    {
        var cards = PileType.Hand.GetPile(source.Owner).Cards.Where(CanTrain).Take(limit).ToArray();
        foreach (var card in cards) CardCmd.Upgrade(card);
        return cards.Length;
    }

    protected async Task UpgradeOne(PlayerChoiceContext context)
    {
        var hand = PileType.Hand.GetPile(Owner);
        var eligible = hand.Cards.Where(CanTrain).ToArray();
        if (eligible.Length == 0)
        {
            await CardPileCmd.Draw(context, 1, Owner);
            return;
        }
        var selected = eligible.Length == 1 ? eligible[0] :
            (await CardSelectCmd.FromHand(context, Owner, new CardSelectorPrefs(CardSelectorPrefs.UpgradeSelectionPrompt, 1),
                CanTrain, this)).FirstOrDefault();
        if (selected?.Pile == hand && CanTrain(selected)) CardCmd.Upgrade(selected);
    }
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class DaXiaGu() : HumanCard(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy)
{
    public override int Rank => 5;
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new CalculationBaseVar(10), new ExtraDamageVar(4),
         new CalculatedDamageVar(ValueProp.Move).WithMultiplier(static (card, _) => HumanWill.Count(card))];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        var damage = DynamicVars.CalculationBase.BaseValue + DynamicVars.ExtraDamage.BaseValue * HumanWill.Count(this);
        await DamageCmd.Attack(damage).FromCard(this, play).Targeting(play.Target!).WithHitFx(VfxCmd.slashPath).Execute(context);
    }

    protected override void OnUpgrade() => DynamicVars.CalculationBase.UpgradeValueBy(4);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class ShuShengGu() : HumanCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    public override int Rank => 5;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar(2)];
    private static bool CanImitate(CardModel card) => card.Type == CardType.Skill &&
        card.Rarity is CardRarity.Basic or CardRarity.Common or CardRarity.Uncommon or CardRarity.Rare &&
        card is not (ShuShengGu or AbstractBenMingGuCard or AbstractShaZhaoCard or AbstractGuWuCard) &&
        !card.IsClone && !card.IsDupe && !card.EnergyCost.CostsX && card.EnergyCost.Canonical >= 0 &&
        !card.Keywords.Contains(CardKeyword.Exhaust);

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        var hand = PileType.Hand.GetPile(Owner);
        if (play.IsFirstInSeries && !play.IsAutoPlay && !IsClone && !IsDupe && hand.Cards.Count < CardPile.MaxCardsInHand &&
            hand.Cards.FirstOrDefault(CanImitate) is { } skill)
            await CardPileCmd.AddGeneratedCardToCombat(ExhaustingCopy.Create(skill), PileType.Hand, Owner);
        if (!CombatManager.Instance.IsOverOrEnding) await CardPileCmd.Draw(context, DynamicVars.Cards.BaseValue, Owner);
    }
    protected override void OnUpgrade() => DynamicVars.Cards.UpgradeValueBy(1);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class QingShang() : HumanCard(0, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy)
{
    public override int Rank => 0;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(8, ValueProp.Move)];
    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        var body = Owner.Creature;
        if (body.CurrentHp > 1)
            await CreatureCmd.Damage(context, body, Math.Min(2, body.CurrentHp - 1), ValueProp.Unblockable | ValueProp.Unpowered, this, play);
        if (!body.IsAlive || CombatManager.Instance.IsOverOrEnding) return;
        if (play.Target is { IsAlive: true } target)
            await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, play).Targeting(target).Execute(context);
        if (body.IsAlive && !CombatManager.Instance.IsOverOrEnding) await CardPileCmd.Draw(context, 1, Owner);
    }
    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(3);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class FuShangXianGu() : HumanCard(1, CardType.Skill, CardRarity.Rare, TargetType.Self)
{
    public override int Rank => 8;
    public override bool GainsBlock => true;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(10, ValueProp.Move)];
    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        var heal = 4 + 2 * HumanWill.Count(this);
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, play);
        if (Owner.Creature.IsAlive && Owner.Creature.CurrentHp < Owner.Creature.MaxHp)
            await CreatureCmd.Heal(Owner.Creature, heal);
    }
    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(4);
}
