using GZR_KZB.Powers;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Combat.History.Entries;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;

namespace GZR_KZB.Cards;

internal static class WindFlow
{
    internal static bool Live(CardModel source) => source.Owner.Creature is { IsAlive: true, CombatState: not null }
        && !CombatManager.Instance.IsOverOrEnding;

    internal static async Task Start(PlayerChoiceContext context, CardModel source)
    {
        var body = source.Owner.Creature;
        if (Live(source) && !body.HasPower<WindFlowPower>())
            await PowerCmd.Apply<WindFlowPower>(context, body, 1, body, source);
    }

    internal static bool Discarded(CardModel source) => CombatManager.Instance.History.Entries.OfType<CardDiscardedEntry>()
        .Any(e => e.Actor == source.Owner.Creature && e.HappenedThisTurn(source.Owner.Creature.CombatState));

    // Select only from the original hand. A discard trigger may draw or move another card.
    private static bool CanShed(CardModel c) => c.Rarity == CardRarity.Basic && !c.IsUpgraded &&
        !c.ShouldRetainThisTurn && (c.Type == CardType.Attack || c.Tags.Contains(CardTag.Defend));

    internal static async Task Shed(PlayerChoiceContext context, CardModel source, int count)
    {
        if (!Live(source)) return;
        var hand = PileType.Hand.GetPile(source.Owner);
        var cards = hand.Cards.Where(c => c != source && CanShed(c)).TakeLast(count).Reverse().ToArray();
        foreach (var c in cards)
            if (Live(source) && c.Pile == hand && CanShed(c)) await CardCmd.Discard(context, c);
    }

    internal static async Task Cycle(PlayerChoiceContext context, CardModel source, int draw)
    {
        await Shed(context, source, 1);
        if (Live(source)) await CardPileCmd.Draw(context, draw, source.Owner);
    }

    internal static async Task Recall(PlayerChoiceContext context, CardModel source)
    {
        var player = source.Owner;
        if (!Live(source) || PileType.Hand.GetPile(player).Cards.Count >= CardPile.MaxCardsInHand) return;
        var attack = PileType.Discard.GetPile(player).Cards.LastOrDefault(c => c.Type == CardType.Attack);
        if (attack == null) return;
        // Returning this exact card is not a draw. Don't trigger FengDaoDaoHenPower or change X costs.
        await CardPileCmd.Add(attack, PileType.Hand);
        if (attack.Pile?.Type == PileType.Hand && !attack.EnergyCost.CostsX && attack.EnergyCost.GetResolved() > 0)
            attack.EnergyCost.AddThisTurnOrUntilPlayed(-1, reduceOnly: true);
    }

    internal static async Task Shuffle(PlayerChoiceContext context, CardModel source)
    {
        if (Live(source) && !PileType.Discard.GetPile(source.Owner).IsEmpty)
            await CardPileCmd.Shuffle(context, source.Owner);
    }
}
