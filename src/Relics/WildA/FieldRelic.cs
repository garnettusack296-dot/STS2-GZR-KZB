using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.ValueProps;

namespace GZR_KZB.Relics;

// Ordinary finds, independent of main path, ascension and heirloom eligibility.
// Counters belong to the owner's mutable relic, never the shared canonical model.
public abstract class FieldRelic : ExtensionRelicBase
{
    private bool _spent;
    private int _spentTurn = -1;

    protected bool Active => !IsMelted && Owner.Creature is { IsAlive: true, CombatState: not null } &&
        Owner.PlayerCombatState != null && !CombatManager.Instance.IsOverOrEnding;
    protected bool MyTurn => Active && Owner.Creature.CombatState?.CurrentSide == CombatSide.Player;
    protected int Turn => Owner.PlayerCombatState?.TurnNumber ?? -1;

    public sealed override Task BeforeCombatStart()
    {
        _spent = false;
        _spentTurn = -1;
        ResetFight();
        return Task.CompletedTask;
    }

    protected virtual void ResetFight() { }

    // Reserve before issuing commands: drawing, burning and damage can re-enter hooks.
    protected bool FirstInFight()
    {
        if (_spent || !Active) return false;
        _spent = true;
        Flash();
        return true;
    }

    protected bool FirstInTurn()
    {
        if (!Active || _spentTurn == Turn) return false;
        _spentTurn = Turn;
        Flash();
        return true;
    }

    protected Creature? RandomEnemy()
    {
        var enemies = Owner.Creature.CombatState?.HittableEnemies.ToArray();
        return enemies is { Length: > 0 } ? Owner.RunState.Rng.CombatTargets.NextItem(enemies) : null;
    }

    protected Task Grant<T>(PlayerChoiceContext context, int amount) where T : PowerModel =>
        PowerCmd.Apply<T>(context, Owner.Creature, amount, Owner.Creature, null);
    protected Task Block(int amount) => CreatureCmd.GainBlock(Owner.Creature, amount, ValueProp.Unpowered, null);

    protected static bool Fallen(Creature creature, bool prevented) => !prevented && creature.IsEnemy && creature.IsDead;
    protected bool PaidBlood(Creature target, DamageResult result, ValueProp props, Creature? dealer, CardModel? source) =>
        target == Owner.Creature && source?.Owner == Owner && (dealer == null || dealer == target) &&
        props.HasFlag(ValueProp.Unblockable) && result.UnblockedDamage > 0 && MyTurn;
}

// Show the unfinished part of a payment on the native relic bar. It is not a
// run resource: never serialize a partial combat payment or display it on the map.
public abstract class TallyFind : FieldRelic
{
    private int _progress;
    public sealed override bool ShowCounter => _progress > 0;
    public sealed override int DisplayAmount => _progress;

    protected int CountPayments(int amount, int threshold)
    {
        var paid = Math.DivRem(_progress + amount, threshold, out _progress);
        InvokeDisplayAmountChanged();
        return paid;
    }

    protected sealed override void ResetFight()
    {
        _progress = 0;
        InvokeDisplayAmountChanged();
    }

    public sealed override Task AfterCombatEnd(CombatRoom room)
    {
        ResetFight();
        return Task.CompletedTask;
    }
}
