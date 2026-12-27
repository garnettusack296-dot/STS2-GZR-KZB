using GZR_KZB.Cards;
using GZR_KZB.Powers;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Combat.History.Entries;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Interop.AutoRegistration;

namespace GZR_KZB.Shazhao;

// The first technique gathers people; it does not attack. Pull real cards
// without rearranging the ones left behind or treating a search as a draw.
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class ZhongWangSuoGui() : ExtensionShaZhaoCardBase(1, CardType.Skill, TargetType.Self, true)
{
    public override IEnumerable<CardTag> Tags => [ExpansionDaoTags.RenDao];
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar(2)];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        var state = Owner.PlayerCombatState!;
        var count = Math.Min(DynamicVars.Cards.IntValue, CardPile.MaxCardsInHand - state.Hand.Cards.Count);
        if (count <= 0) return;
        bool discounted = false;
        var targets = state.DrawPile.Cards.Where(c => c.IsUpgraded && HumanWill.Eligible(c)).Take(count).ToArray();
        foreach (var card in targets)
        {
            if (!Owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding || state.Hand.Cards.Count >= CardPile.MaxCardsInHand) return;
            if (card.Pile != state.DrawPile) continue;
            await CardPileCmd.Add(card, PileType.Hand);
            if (card.Pile != state.Hand) continue;
            count--;
            if (discounted || card.EnergyCost.CostsX || card.EnergyCost.GetResolved() <= 0) continue;
            card.EnergyCost.AddThisTurnOrUntilPlayed(-1, reduceOnly: true);
            discounted = true;
        }
        if (count > 0 && Owner.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
            await CardPileCmd.Draw(context, count, Owner);
    }

    protected override void OnUpgrade() => DynamicVars.Cards.UpgradeValueBy(1);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class RenZhongHaoJie() : ExtensionShaZhaoCardBase(2, CardType.Power, TargetType.Self, true)
{
    public override IEnumerable<CardTag> Tags => [ExpansionDaoTags.RenDao];
    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        var body = Owner.Creature;
        if (!body.HasPower<HeroesPower>()) await PowerCmd.Apply<HeroesPower>(context, body, 1, body, this);
    }
    protected override void OnUpgrade() => EnergyCost.UpgradeBy(-1);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class LiangBaiJuShang() : ExtensionShaZhaoCardBase(2, CardType.Attack, TargetType.AnyEnemy, true)
{
    public override IEnumerable<CardTag> Tags => [ExpansionDaoTags.RenDao];
    // Use this fight's actual HP loss. Block, overkill, a pet's injuries and
    // damage before combat are not scars. Healing does not undo past injuries.
    private static decimal Scars(CardModel card) => card.IsMutable && card.CombatState != null
        ? CombatManager.Instance.History.Entries.OfType<DamageReceivedEntry>()
            .Where(e => e.Receiver == card.Owner.Creature).Sum(e => (decimal)e.Result.UnblockedDamage) : 0m;
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new CalculationBaseVar(20), new ExtraDamageVar(1),
         new CalculatedDamageVar(ValueProp.Move | ValueProp.Unblockable).WithMultiplier(static (c, _) => Scars(c))];
    protected override Task OnPlay(PlayerChoiceContext context, CardPlay play) =>
        PiercingHit(context, play, DynamicVars.CalculationBase.BaseValue + Scars(this));
    protected override void OnUpgrade() => DynamicVars.CalculationBase.UpgradeValueBy(8);
}
