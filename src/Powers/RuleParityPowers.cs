using GZR_KZB.Assets;
using GZR_KZB.Core;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Commands.Builders;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Content;

namespace GZR_KZB.Powers;

public abstract class RuleParityPower : ModPowerTemplate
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
}

[RegisterPower]
public sealed class RuleStrongPower : RuleParityPower
{
    private CardPlay? _reserved;
    private bool _renew;

    internal static Task Grant(PlayerChoiceContext context, CardModel source)
    {
        var me = source.Owner.Creature;
        if (me.GetPower<RuleStrongPower>() is not { } current)
            return PowerCmd.Apply<RuleStrongPower>(context, me, 1, me, source);
        // Consecutive Strong cards spend the old charge but keep the new one.
        if (current._reserved != null) current._renew = true;
        return Task.CompletedTask;
    }

    public override Task BeforeCardPlayed(CardPlay play)
    {
        if (_reserved == null && play.Player.Creature == Owner && !play.IsAutoPlay && play.IsFirstInSeries)
            _reserved = play;
        return Task.CompletedTask;
    }

    public override decimal ModifyDamageMultiplicative(Creature? target, decimal amount, ValueProp props,
        Creature? dealer, CardModel? cardSource, CardPlay? cardPlay)
    {
        if (dealer != Owner || target is { IsEnemy: false } || cardSource == null) return 1m;
        if (cardPlay != null) return cardPlay == _reserved && cardPlay.Card == cardSource ? 2m : 1m;
        return _reserved == null && cardSource.Pile?.Type == PileType.Hand && cardSource.Owner.Creature == Owner ? 2m : 1m;
    }

    public override Task AfterCardPlayed(PlayerChoiceContext context, CardPlay play)
    {
        if (play != _reserved) return Task.CompletedTask;
        _reserved = null;
        Flash();
        if (!_renew) return PowerCmd.Remove(this);
        _renew = false;
        return Task.CompletedTask;
    }
}

[RegisterPower]
public sealed class RuleWeakPower : RuleParityPower
{
    public override PowerType Type => PowerType.Debuff;
    private sealed record Frame(AttackCommand Command, Frame? Outer, bool Used = false);
    private Frame? _attack;

    public override Task AfterApplied(Creature? applier, CardModel? cardSource) =>
        RuleIntent.CapReady ? Task.CompletedTask : PowerCmd.Remove(this);

    public override Task BeforeAttack(AttackCommand command)
    {
        if (command.Attacker == Owner) _attack = new(command, _attack);
        return Task.CompletedTask;
    }

    public override decimal ModifyDamageMultiplicative(Creature? target, decimal amount, ValueProp props,
        Creature? dealer, CardModel? cardSource, CardPlay? cardPlay)
    {
        if (dealer != Owner || target?.Side != CombatSide.Player || amount <= 0m || !props.IsPoweredAttack()) return 1m;
        if (RuleIntent.Previewing(Owner)) return 0.5m;
        return _attack is { Outer: null, Command: var command } && props == command.DamageProps &&
            RuleAttacks.Matches(command, Owner) ? 0.5m : 1m;
    }

    // Only real damage commits modifiers. Keep halving until the last hit of the move.
    public override Task AfterModifyingDamageAmount(CardModel? cardSource)
    {
        if (_attack is { Used: false } active) _attack = active with { Used = true };
        return Task.CompletedTask;
    }

    public override Task AfterAttack(PlayerChoiceContext context, AttackCommand command)
    {
        if (_attack is not { } active || active.Command != command) return Task.CompletedTask;
        _attack = active.Outer;
        if (!active.Used) return Task.CompletedTask;
        Flash();
        return PowerCmd.Remove(this);
    }
}

[RegisterPower]
public sealed class UnderdogPower : RuleParityPower
{
    public override decimal ModifyDamageMultiplicative(Creature? target, decimal amount, ValueProp props,
        Creature? dealer, CardModel? cardSource, CardPlay? cardPlay) =>
        dealer == Owner && target is { IsEnemy: true } && target.MaxHp > Owner.MaxHp
            ? 1m + (target.MaxHp - Owner.MaxHp) / (decimal)target.MaxHp : 1m;
}

[RegisterPower]
public sealed class RuleMightPower : RuleParityPower
{
    public override decimal ModifyDamageMultiplicative(Creature? target, decimal amount, ValueProp props,
        Creature? dealer, CardModel? cardSource, CardPlay? cardPlay) =>
        dealer == Owner && (target == null || target.IsEnemy) ? 2m : 1m;
}

[RegisterPower]
public sealed class RuleDiminishPower : RuleParityPower
{
    // Amount counts protected enemy phases, never individual enemies or hits.
    public override PowerStackType StackType => PowerStackType.Counter;

    public override bool TryModifyPowerAmountReceived(PowerModel power, Creature target, decimal amount,
        Creature? applier, out decimal modifiedAmount)
    {
        // Recasting can refresh the duration, but replay cannot double it.
        bool refresh = target == Owner && power is RuleDiminishPower && amount > 0;
        modifiedAmount = refresh ? Math.Max(0m, amount - Amount) : amount;
        return refresh;
    }

    public override Task AfterSideTurnEndLate(PlayerChoiceContext context, CombatSide side, IEnumerable<Creature> participants) =>
        side == CombatSide.Enemy && Owner.GetPower<RuleDiminishPower>() == this
            ? PowerCmd.Decrement(this) : Task.CompletedTask;

    public override decimal ModifyDamageMultiplicative(Creature? target, decimal amount, ValueProp props,
        Creature? dealer, CardModel? cardSource, CardPlay? cardPlay)
    {
        if (dealer is not { IsEnemy: true, CombatState: { } combat } || target?.Side != CombatSide.Player) return 1m;

        // Select one active bearer in party order for both intent previews and actual hits.
        // Applying the same field on two players must not quarter the incoming damage.
        foreach (var player in combat.Players)
        {
            var bearer = player.Creature;
            if (bearer.IsAlive && bearer.GetPowerAmount<RuleDiminishPower>() > 0) return bearer == Owner ? 0.5m : 1m;
        }
        return 1m;
    }
}
