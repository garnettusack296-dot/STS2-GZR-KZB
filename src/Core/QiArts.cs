using System.Runtime.CompilerServices;
using GZR_KZB.Powers;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Models;

namespace GZR_KZB.Core;

// No simulated hand and no phantom cards. The direction and once-per-turn
// permissions belong to a single owner's combat, independent of the local UI.
internal static class QiArts
{
    private sealed class Arts
    {
        internal bool Bottom;
        internal int Placed = -1, Delegated = -1;
    }

    private static readonly ConditionalWeakTable<PlayerCombatState, Arts> Battles = new();
    private static Arts State(Player p) => Battles.GetOrCreateValue(p.PlayerCombatState!);
    internal static bool FromBottom(Player p) => p.PlayerCombatState != null && p.Creature.HasPower<DiQiPower>() && State(p).Bottom;

    // Index zero always means "first to inhale", including in reverse.
    internal static CardModel[] Window(Player p)
    {
        var cards = p.PlayerCombatState!.DrawPile.Cards;
        int n = Math.Min(QiSea.Depth(p), cards.Count);
        var result = new CardModel[n];
        bool reverse = FromBottom(p);
        for (int i = 0; i < n; ++i) result[i] = cards[reverse ? cards.Count - 1 - i : i];
        return result;
    }

    internal static bool CanOrder(Player p) => QiSea.Active(p) && p.Creature.HasPower<TianQiPower>() &&
        p.PlayerCombatState!.DrawPile.Cards.Count > 1;
    internal static bool CanFlip(Player p) => QiSea.Active(p) && p.Creature.HasPower<DiQiPower>();
    internal static bool CanPlace(Player p) => QiSea.Active(p) && p.Creature.HasPower<RenQiPower>() &&
        p.PlayerCombatState is { Hand.IsEmpty:false } state && State(p).Placed != state.TurnNumber;

    internal static Task Flip(PlayerChoiceContext context, Player p)
    {
        if (CanFlip(p)) State(p).Bottom = !State(p).Bottom;
        return Task.CompletedTask;
    }

    private static void Front(CardPile draw, IEnumerable<CardModel> order, bool bottom)
    {
        // Move in reverse so the first selected card ends up closest. In-pile
        // reordering never invokes discard, draw or card-entry effects.
        foreach (var card in order.Reverse())
            if (bottom) draw.MoveToBottomInternal(card);
            else draw.MoveToTopInternal(card);
        draw.InvokeContentsChanged();
    }

    internal static async Task Order(PlayerChoiceContext context, Player p)
    {
        if (!CanOrder(p)) return;
        var state = p.PlayerCombatState!;
        var turn = state.TurnNumber;
        var bottom = FromBottom(p);
        var window = Window(p);
        var chosen = await QiSea.Choose(context, p, window, bottom ? "ORDER_BOTTOM" : "ORDER_TOP", window.Length);
        if (chosen.Length == 0 || !CanOrder(p) || p.PlayerCombatState != state || turn != state.TurnNumber ||
            bottom != FromBottom(p) || !Window(p).SequenceEqual(window)) return;
        Front(state.DrawPile, chosen, bottom);
    }

    internal static async Task Place(PlayerChoiceContext context, Player p)
    {
        if (!CanPlace(p)) return;
        var state = p.PlayerCombatState!;
        var turn = state.TurnNumber;
        var card = (await QiSea.Choose(context, p, state.Hand.Cards.ToArray(), "PLACE_HAND")).FirstOrDefault();
        if (card == null || card.Pile != state.Hand || p.PlayerCombatState != state || turn != state.TurnNumber) return;
        var bottom = FromBottom(p);
        var window = Window(p);
        int pos = 0;
        if (window.Length > 0)
        {
            var anchor = (await QiSea.Choose(context, p, window, bottom ? "PLACE_BOTTOM" : "PLACE_TOP")).FirstOrDefault();
            if (anchor == null || (pos = Array.IndexOf(window, anchor)) < 0) return;
        }
        if (!CanPlace(p) || p.PlayerCombatState != state || turn != state.TurnNumber || card.Pile != state.Hand ||
            bottom != FromBottom(p) || !window.SequenceEqual(Window(p))) return;
        State(p).Placed = turn;
        await CardPileCmd.Add(card, state.DrawPile, bottom ? CardPilePosition.Bottom : CardPilePosition.Top);
        if (card.Pile != state.DrawPile || p.PlayerCombatState != state || pos == 0) return;
        // Only the prefix may move. A hook which replaced or shuffled the pile
        // during the hand transfer wins; don't recreate the stale arrangement.
        var edge = bottom ? state.DrawPile.Cards.Reverse() : state.DrawPile.Cards.AsEnumerable();
        if (edge.Take(window.Length + 1).SequenceEqual(window.Prepend(card)))
            Front(state.DrawPile, window.Take(pos), bottom);
    }

    private static bool Legal(Player p, CardModel card)
    {
        if (card.Owner != p || card.Type is not (CardType.Attack or CardType.Skill) ||
            card is AbstractBenMingGuCard or AbstractShaZhaoCard or AbstractXuYingCard or AbstractGuWuCard ||
            card.TargetType is not (TargetType.Self or TargetType.None or TargetType.AnyEnemy or TargetType.AllEnemies or TargetType.RandomEnemy) ||
            card.EnergyCost.CostsX || card.EnergyCost.Canonical < 0 || card.EnergyCost.GetResolved() > 1 ||
            card.HasStarCostX || card.GetStarCostWithModifiers() > 0) return false;
        // The avatar supplies the one Energy. Never bypass a card's own play
        // restrictions, a curse, an intent hook, or an unavailable target.
        if (!card.CanPlay(out var reason, out _) && reason != UnplayableReason.EnergyCostTooHigh) return false;
        if (!Hook.ShouldPlay(p.Creature.CombatState!, card, out _, AutoPlayType.Default)) return false;
        return card.TargetType == TargetType.AnyEnemy ? QiAction.Targets(p).Any(card.IsValidTarget) : card.IsValidTarget(null);
    }

    internal static bool CanDelegate(Player p) => QiSea.Active(p) && QiHarvest.Avatar(p) &&
        State(p).Delegated != p.PlayerCombatState!.TurnNumber && QiSea.Held(p).Any(c => Legal(p, c));

    internal static async Task DelegateCard(PlayerChoiceContext context, Player p)
    {
        if (!CanDelegate(p)) return;
        var state = p.PlayerCombatState!;
        var turn = state.TurnNumber;
        var choices = QiSea.Held(p).Where(c => Legal(p, c)).ToArray();
        var card = (await QiSea.Choose(context, p, choices, "DELEGATE")).FirstOrDefault();
        if (card == null || state != p.PlayerCombatState || !QiSea.Held(p).Contains(card)) return;
        var target = card.TargetType == TargetType.AnyEnemy ? await QiPicker.ChooseSynced(context, p, card) : null;
        if (p.PlayerCombatState != state || turn != state.TurnNumber || !CanDelegate(p) ||
            !QiSea.Held(p).Contains(card) || !Legal(p, card) || !card.IsValidTarget(target) ||
            (card.TargetType == TargetType.AnyEnemy && target == null)) return;
        State(p).Delegated = turn;
        QiAvatarView.Pulse(p);
        await CardCmd.AutoPlay(context, card, target, skipXCapture:true);
    }
}
