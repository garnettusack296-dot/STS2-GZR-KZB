using System.Runtime.CompilerServices;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using STS2RitsuLib.Interop.AutoRegistration;

namespace GZR_KZB.Powers;

[RegisterPower]
public sealed class SuiXinLianGuPower : RefinementBuff
{
    private const int PerTurn = 2;

    // Keep the order book even if the power is removed and reapplied. Store only
    // canonical models, never a combat card or a temporary grid preview.
    private sealed class Orders : Dictionary<ModelId, (CardModel Card, int Turn)> { }
    private static readonly ConditionalWeakTable<PlayerCombatState, Orders> Books = new();
    private PlayerCombatState? Battle => IsMutable ? Owner?.Player?.PlayerCombatState : null;

    // The underlying buff stays at 1. The counter badge can reach zero without
    // removing it. Personal turn numbers also account for extra turns.
    public override int DisplayAmount => Battle is { } state && Books.TryGetValue(state, out var book)
        ? PerTurn - book.Values.Count(order => order.Turn == state.TurnNumber) : PerTurn;

    internal bool HasOrdered(ModelId id) => Battle is { } state && Books.TryGetValue(state, out var book) && book.ContainsKey(id);

    internal IEnumerable<CardModel> Previous => Battle is { } state && Books.TryGetValue(state, out var book)
        ? book.Values.Select(order => order.Card) : [];

    internal bool TryOrder(CardModel card)
    {
        if (Battle is not { } state || DisplayAmount <= 0 ||
            !Books.GetOrCreateValue(state).TryAdd(card.Id, (card.CanonicalInstance, state.TurnNumber))) return false;
        InvokeDisplayAmountChanged();
        return true;
    }

    public override Task AfterPlayerTurnStartEarly(PlayerChoiceContext context, Player player)
    {
        if (player.Creature == Owner) InvokeDisplayAmountChanged();
        return Task.CompletedTask;
    }
}
