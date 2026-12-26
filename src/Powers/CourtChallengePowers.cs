using GZR_KZB.Assets;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Content;

namespace GZR_KZB.Powers;

// Amount is the selected tier for the whole combat. Only the visible remainder
// changes, so reaching zero never removes the rule for subsequent turns.
[RegisterPower]
public sealed class CourtWardPower : ModPowerTemplate
{
    private int _played;
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override int DisplayAmount => Math.Max(0, Amount - _played);
    public override PowerAssetProfile AssetProfile => new(
        ModAssetPaths.PowerIcon(nameof(CourtWardPower)), ModAssetPaths.PowerIcon("CourtWardPower_p"));

    public override Task BeforeSideTurnStart(PlayerChoiceContext context, CombatSide side,
        IReadOnlyList<Creature> participants, ICombatState combatState)
    {
        if (side == CombatSide.Player && _played > 0)
        {
            _played = 0;
            InvokeDisplayAmountChanged();
        }
        return Task.CompletedTask;
    }

    public override Task AfterCardPlayed(PlayerChoiceContext context, CardPlay play)
    {
        if (DisplayAmount == 0 || play.IsAutoPlay || !play.IsFirstInSeries || !Owner.IsAlive ||
            Owner.CombatState is not { CurrentSide: CombatSide.Player } fight || !fight.Players.Contains(play.Player))
            return Task.CompletedTask;
        _played++;
        InvokeDisplayAmountChanged();
        if (DisplayAmount == 0) Flash();
        return Task.CompletedTask;
    }

    public override decimal ModifyDamageMultiplicative(Creature? target, decimal amount, ValueProp props,
        Creature? dealer, CardModel? cardSource, CardPlay? cardPlay)
    {
        if (target != Owner || dealer == Owner || props.HasFlag(ValueProp.Unblockable) ||
            DisplayAmount == 0 || Owner.CombatState?.CurrentSide != CombatSide.Player) return 1m;
        return Amount == 3 ? 0.50m : 0.65m;
    }

    public override async Task AfterSideTurnEnd(PlayerChoiceContext context, CombatSide side, IEnumerable<Creature> participants)
    {
        // Delay growth until the enemy has already acted: never make a previewed attack hit harder.
        if (side != CombatSide.Enemy || DisplayAmount == 0 || !Owner.IsAlive || !participants.Contains(Owner) ||
            CombatManager.Instance.IsOverOrEnding) return;
        Flash();
        await PowerCmd.Apply<StrengthPower>(context, Owner, Amount, Owner, null);
    }
}

[RegisterPower]
public sealed class FateClockPower : ModPowerTemplate
{
    private bool _secondPhase;
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override PowerAssetProfile AssetProfile => new(
        ModAssetPaths.PowerIcon(nameof(FateClockPower)), ModAssetPaths.PowerIcon("FateClockPower_p"));
    private bool Broken => Owner.GetPower<CourtWardPower>() is not { DisplayAmount: > 0 };

    public override Task BeforeSideTurnStart(PlayerChoiceContext context, CombatSide side,
        IReadOnlyList<Creature> participants, ICombatState combatState)
    {
        // A phase change starts a fresh two-turn window, never a surprise immediate strike.
        if (side == CombatSide.Player && !_secondPhase && Owner.Monster is Parent.Monsters.LongGong { IsInSecondPhase: true })
        {
            _secondPhase = true;
            SetAmount(2);
        }
        return Task.CompletedTask;
    }

    public override decimal ModifyDamageMultiplicative(Creature? target, decimal amount, ValueProp props,
        Creature? dealer, CardModel? cardSource, CardPlay? cardPlay) =>
        target == Owner && Amount == 1 && Broken && dealer is { IsPlayer: true } && props.IsPoweredAttack() &&
        Owner.CombatState?.CurrentSide == CombatSide.Player ? 1.5m : 1m;

    public override async Task AfterSideTurnEnd(PlayerChoiceContext context, CombatSide side, IEnumerable<Creature> participants)
    {
        if (side != CombatSide.Player || !Owner.IsAlive || CombatManager.Instance.IsOverOrEnding ||
            Owner.Monster is not Parent.Monsters.LongGong boss || !boss.ShouldAllowHitting(Owner)) return;
        if (Amount > 1) { SetAmount(Amount - 1); return; }
        var target = participants.FirstOrDefault(c => c.IsPlayer && c.IsAlive);
        if (target == null) return;
        Flash();
        SetAmount(_secondPhase ? 2 : 3);
        await CreatureCmd.Damage(context, target, Broken ? 12 : 24, ValueProp.Unpowered, Owner);
    }
}
