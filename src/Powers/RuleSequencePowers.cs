using GZR_KZB.Assets;
using GZR_KZB.Core;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Content;

namespace GZR_KZB.Powers;

public abstract class RuleChargePower : ModPowerTemplate
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override PowerAssetProfile AssetProfile => new(
        ModAssetPaths.PowerIcon(GetType().Name), ModAssetPaths.PowerIcon(GetType().Name + "_p"));
}

[RegisterPower]
public sealed class RuleNextHitPower : RuleChargePower
{
    // The engine calls the commit hook once per actual receiver/hit, never for previews.
    public override decimal ModifyDamageMultiplicative(Creature? target, decimal amount, ValueProp props,
        Creature? dealer, CardModel? cardSource, CardPlay? cardPlay) =>
        Amount > 0 && amount > 0 && dealer == Owner && (target == null || target.IsEnemy) ? 2m : 1m;

    public override Task AfterModifyingDamageAmount(CardModel? cardSource)
    {
        Flash();
        return PowerCmd.Decrement(this);
    }
}

[RegisterPower]
public sealed class RuleAmplifyPower : RuleChargePower
{
    private CardModel? _paid;

    // Bind to the physical card at payment. A nested auto-play and tooltip calculation
    // must not consume a charge intended for the next manual play.
    public override Task AfterEnergySpent(CardModel card, int amount)
    {
        if (card.Owner.Creature == Owner)
        {
            _paid = card;
            if (card.EnergyCost.CostsX && amount > 0) card.EnergyCost.CapturedXValue = Math.Max(0, amount - Amount);
        }
        return Task.CompletedTask;
    }

    public override bool ShouldPlay(CardModel card, AutoPlayType autoPlayType) =>
        autoPlayType != AutoPlayType.None || card.Owner.Creature != Owner || !card.EnergyCost.CostsX ||
        Owner.HasPower<RuleGatePower>() || card.Owner.PlayerCombatState?.Energy >= Amount;

    public override int ModifyCardPlayCount(CardModel card, Creature? target, int playCount) =>
        card == _paid && playCount > 0 ? playCount + Amount : playCount;

    public override async Task AfterModifyingCardPlayCount(CardModel card)
    {
        if (card != _paid) return;
        _paid = null;
        Flash();
        await PowerCmd.Remove(this);
        RulePricing.Refresh(card.Owner);
    }
}

[RegisterPower]
public sealed class RuleGatePower : RuleParityPower
{
    public override async Task AfterEnergySpent(CardModel card, int amount)
    {
        if (card.Owner.Creature != Owner) return;
        if (card.EnergyCost.CostsX && amount == 0) card.EnergyCost.CapturedXValue = card.Owner.PlayerCombatState?.Energy ?? 0;
        Flash();
        await PowerCmd.Remove(this);
        RulePricing.Refresh(card.Owner);
    }
}

[RegisterPower]
public sealed class RuleLinkPower : RuleParityPower
{
    private Dictionary<string, int>? _plays;
    private int _turn = -1;
    internal bool PaysSurplus { get; private set; }
    internal void AllowRefund() => PaysSurplus = true;
    protected override string SmartDescriptionLocKey => PaysSurplus ? Id.Entry + ".refund" : base.SmartDescriptionLocKey;

    // Use the stable card ID rather than the upgraded/localized display title. Newly
    // drawn cards and cards returned from other piles share the same per-turn price.
    internal int Discount(CardModel card) => card.Owner.Creature == Owner &&
        _turn == card.Owner.PlayerCombatState?.TurnNumber ? _plays?.GetValueOrDefault(card.Id.Entry) ?? 0 : 0;

    public override Task AfterCardPlayed(PlayerChoiceContext context, CardPlay play)
    {
        if (!play.IsFirstInSeries || play.Player.Creature != Owner ||
            play.Player.PlayerCombatState is not { } state || Owner.CombatState?.CurrentSide != CombatSide.Player)
            return Task.CompletedTask;
        _plays ??= new(StringComparer.Ordinal);
        if (_turn != state.TurnNumber)
        {
            _turn = state.TurnNumber;
            _plays.Clear();
        }
        var key = play.Card.Id.Entry;
        _plays[key] = _plays.GetValueOrDefault(key) + 1;
        RulePricing.Refresh(play.Player);
        return Task.CompletedTask;
    }

    public override Task AfterSideTurnEnd(PlayerChoiceContext context, CombatSide side, IEnumerable<Creature> participants)
    {
        if (side == CombatSide.Player && participants.Contains(Owner))
        {
            _plays?.Clear();
            if (Owner.Player is { } player) RulePricing.Refresh(player);
        }
        return Task.CompletedTask;
    }
}
