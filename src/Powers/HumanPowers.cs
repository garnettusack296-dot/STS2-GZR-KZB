using GZR_KZB.Assets;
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

internal static class HumanWill
{
    internal static bool Eligible(CardModel card) => card is not AbstractBenMingGuCard &&
        card.Type is CardType.Attack or CardType.Skill or CardType.Power;

    internal static int Count(CardModel source)
    {
        // Canonical models cannot read Owner; even a mutable preview can be ownerless.
        if (!source.IsMutable || source.CombatState == null || source.Owner?.PlayerCombatState is not { } state) return 0;
        return state.Hand.Cards.Count(c => !ReferenceEquals(c, source) && c.IsUpgraded && Eligible(c));
    }
}

public abstract class HumanBuff : ModPowerTemplate
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;
    public override PowerAssetProfile AssetProfile => new(
        ModAssetPaths.PowerIcon(GetType().Name), ModAssetPaths.PowerIcon(GetType().Name + "_p"));

    public override bool TryModifyPowerAmountReceived(PowerModel power, Creature target, decimal amount,
        Creature? applier, out decimal modifiedAmount)
    {
        var duplicate = target == Owner && power.GetType() == GetType() && amount > 0;
        modifiedAmount = duplicate ? 0m : amount;
        return duplicate;
    }

    protected bool Qualifies(CardPlay play) => play.Player.Creature == Owner && play.Card.Owner == play.Player &&
        play.Card.IsUpgraded && HumanWill.Eligible(play.Card);
}

[RegisterPower]
public sealed class PassTorchPower : HumanBuff
{
    private CardPlay? _first;

    public override Task AfterPlayerTurnStart(PlayerChoiceContext context, Player player)
    {
        if (player.Creature == Owner) _first = null;
        return Task.CompletedTask;
    }

    public override Task BeforeCardPlayed(CardPlay play)
    {
        // Reserve before the card can play another card or upgrade itself.
        if (_first == null && !play.IsAutoPlay && play.IsFirstInSeries && !play.Card.IsDupe && !play.Card.IsClone &&
            Owner.CombatState?.CurrentSide == CombatSide.Player && Qualifies(play)) _first = play;
        return Task.CompletedTask;
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext context, CardPlay play)
    {
        if (play != _first || !Owner.IsAlive || CombatManager.Instance.IsOverOrEnding ||
            play.Player.PlayerCombatState is not { } state) return;
        var next = state.Hand.Cards.FirstOrDefault(c => HumanWill.Eligible(c) && c.IsUpgradable);
        Flash();
        if (next != null) CardCmd.Upgrade(next);
        else await CardPileCmd.Draw(context, 1, play.Player);
    }
}

[RegisterPower]
public sealed class HeroesPower : HumanBuff
{
    // Each nested play (including a replay of the same card) owns its own snapshot.
    private Dictionary<CardPlay, int>? _bonuses;

    public override Task BeforeCardPlayed(CardPlay play)
    {
        if (Qualifies(play)) (_bonuses ??= [])[play] = 2 * HumanWill.Count(play.Card);
        return Task.CompletedTask;
    }

    public override Task AfterCardPlayed(PlayerChoiceContext context, CardPlay play)
    {
        _bonuses?.Remove(play);
        return Task.CompletedTask;
    }

    private int Bonus(CardModel? card, CardPlay? play)
    {
        if (card == null) return 0;
        if (play != null) return play.Card == card ? _bonuses?.GetValueOrDefault(play) ?? 0 : 0;
        // Only hand previews may read the live hand instead of the play snapshot.
        return card.Pile?.Type == PileType.Hand && card.Owner.Creature == Owner && card.IsUpgraded && HumanWill.Eligible(card)
            ? 2 * HumanWill.Count(card) : 0;
    }

    public override decimal ModifyDamageAdditive(Creature? target, decimal amount, ValueProp props,
        Creature? dealer, CardModel? cardSource, CardPlay? cardPlay) =>
        dealer == Owner && props.IsPoweredAttack() ? Bonus(cardSource, cardPlay) : 0;

    public override decimal ModifyBlockAdditive(Creature target, decimal block, ValueProp props,
        CardModel? cardSource, CardPlay? cardPlay) =>
        target == Owner && props.IsPoweredCardOrMonsterMoveBlock() ? Bonus(cardSource, cardPlay) : 0;
}
