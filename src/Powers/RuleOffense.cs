using GZR_KZB.Assets;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Content;

namespace GZR_KZB.Powers;

internal static class RuleAttack
{
    private static bool Original(CardModel card) => card is { Type: CardType.Attack, IsClone: false, IsDupe: false };

    // CardPlay.Player is the actual player even when the card subsequently changes hands.
    internal static bool Manual(Creature owner, CardPlay play) => play.Player.Creature == owner &&
        !play.IsAutoPlay && play.IsFirstInSeries && Original(play.Card);

    // DamageVar passes no CardPlay for its hand preview. Never infer a manual attack
    // from a missing play on a secondary damage effect or a card in another pile.
    internal static bool Applies(Creature owner, Creature? dealer, ValueProp props, CardModel? card, CardPlay? play) =>
        owner == dealer && props.IsPoweredAttack() && card != null && (play != null
            ? play.Card == card && Manual(owner, play)
            : card.Pile?.Type == PileType.Hand && card.Owner.Creature == owner && Original(card));
}

[RegisterPower]
public sealed class RuleChainPower : ModPowerTemplate
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override PowerAssetProfile AssetProfile => new(
        ModAssetPaths.PowerIcon(nameof(RuleChainPower)), ModAssetPaths.PowerIcon("RuleChainPower_p"));

    private CardPlay? _last;
    private int _steps;
    private decimal Bonus => _steps * (decimal)Amount;

    // PowerModel adds DynamicVars to the smart tooltip, not to the static glossary.
    private sealed class LastCardVar() : DynamicVar("LastCard", 0)
    {
        public override string ToString() => (_owner as RuleChainPower)?._last?.Card.Title ?? "—";
    }

    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("Bonus", 0), new LastCardVar()];
    private void UpdateBonus() => DynamicVars["Bonus"].BaseValue = Bonus;

    public override Task AfterApplied(Creature? applier, CardModel? cardSource)
    {
        // Seed exactly one link. Earlier attacks do not retroactively build a streak.
        _last = CombatManager.Instance.History.CardPlaysFinished.LastOrDefault(e =>
            e.HappenedThisTurn(Owner.CombatState) && RuleAttack.Manual(Owner, e.CardPlay))?.CardPlay;
        _steps = _last == null ? 0 : 1;
        DisplayAmountChanged += UpdateBonus;
        UpdateBonus();
        return Task.CompletedTask;
    }

    internal decimal BonusFor(CardModel card) => _last?.Card.Id == card.Id ? Bonus : 0m;

    public override decimal ModifyDamageAdditive(Creature? target, decimal amount, ValueProp props,
        Creature? dealer, CardModel? cardSource, CardPlay? cardPlay) =>
        RuleAttack.Applies(Owner, dealer, props, cardSource, cardPlay) ? BonusFor(cardSource!) : 0m;

    public override Task AfterCardPlayed(PlayerChoiceContext context, CardPlay play)
    {
        if (!RuleAttack.Manual(Owner, play) || _last == play) return Task.CompletedTask;
        var matched = _last?.Card.Id == play.Card.Id;
        _steps = matched ? _steps + 1 : 1;
        _last = play;
        UpdateBonus();
        if (matched) Flash();
        return Task.CompletedTask;
    }
}

[RegisterPower]
public sealed class RuleFloorPower : RuleParityPower
{
    // Retain the old registered ID and upward arrow, not the old one-card floor.
    // Match Shrink's dealer and damage flags, with the opposite percentage.
    private float? _originalScale;
    private const float Growth = 1.5f;

    public override decimal ModifyDamageMultiplicative(Creature? target, decimal amount, ValueProp props,
        Creature? dealer, CardModel? cardSource, CardPlay? cardPlay) =>
        dealer == Owner && props.IsPoweredAttack() ? 1m + ShrinkPower.damageDecrease / 100m : 1m;

    public override Task AfterApplied(Creature? applier, CardModel? cardSource)
    {
        // Shrink controls the temporary scale. Use the underlying model scale so
        // either effect can expire without resetting the other, even on a custom skin.
        if (_originalScale == null && NCombatRoom.Instance?.GetCreatureNode(Owner) is { Visuals: { } visuals } node)
        {
            _originalScale = visuals.DefaultScale;
            node.SetDefaultScaleTo(visuals.DefaultScale * Growth, .75f);
        }
        return Task.CompletedTask;
    }

    private Task RestoreScale(Creature owner)
    {
        if (_originalScale is not { } previous) return Task.CompletedTask;
        _originalScale = null;
        if (NCombatRoom.Instance?.GetCreatureNode(owner) is { Visuals: { } visuals } node &&
            Math.Abs(visuals.DefaultScale - previous * Growth) < .0001f)
            node.SetDefaultScaleTo(previous, .75f);
        return Task.CompletedTask;
    }

    public override Task AfterRemoved(Creature oldOwner) => RestoreScale(oldOwner);
    public override Task AfterCombatEnd(CombatRoom room) => RestoreScale(Owner);
}

[RegisterPower]
public sealed class RuleEchoPower : ModPowerTemplate
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;
    public override PowerAssetProfile AssetProfile => new(
        ModAssetPaths.PowerIcon(nameof(RuleEchoPower)), ModAssetPaths.PowerIcon("RuleEchoPower_p"));

    private int _lastTurn;

    public override Task AfterApplied(Creature? applier, CardModel? cardSource)
    {
        if (Owner.CombatState?.CurrentSide == CombatSide.Player)
            _lastTurn = Owner.Player?.PlayerCombatState?.TurnNumber ?? 0;
        return Task.CompletedTask;
    }

    public override bool TryModifyPowerAmountReceived(PowerModel power, Creature target, decimal amount,
        Creature? applier, out decimal modifiedAmount)
    {
        var duplicate = target == Owner && power is RuleEchoPower && amount > 0;
        modifiedAmount = duplicate ? 0m : amount;
        return duplicate;
    }

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext context, Player player)
    {
        if (player.Creature != Owner || !Owner.IsAlive || player.PlayerCombatState is not { } state ||
            state.TurnNumber == _lastTurn) return;
        _lastTurn = state.TurnNumber;
        // A full-hand Add would redirect the original back into discard and reorder it.
        if (state.Hand.Cards.Count >= CardPile.MaxCardsInHand) return;
        var attack = state.DiscardPile.Cards.LastOrDefault(c => c.Type == CardType.Attack);
        if (attack == null) return;
        Flash();
        await CardPileCmd.Add(attack, PileType.Hand);
    }
}
