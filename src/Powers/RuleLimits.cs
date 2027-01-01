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

internal static class RuleAttacks
{
    internal static bool CapsHits(Creature owner) => owner.HasPower<RuleSinglePower>() || owner.HasPower<RuleLimitPower>();

    internal static bool Matches(AttackCommand attack, Creature owner) =>
        attack.Attacker == owner && owner.IsEnemy && attack.TargetSide == CombatSide.Player &&
        attack.DamageProps.IsPoweredAttack() && !attack.DamageProps.HasFlag(ValueProp.Unblockable);
}

[RegisterPower]
public sealed class RuleLimitPower : RuleParityPower
{
    internal const int Cap = 1;
    private sealed record AttackFrame(AttackCommand Command, AttackFrame? Outer);
    private AttackFrame? _attack;

    public override PowerType Type => PowerType.Debuff;
    public override Task AfterApplied(Creature? applier, CardModel? cardSource) =>
        RuleIntent.CapReady && RuleIntent.SingleReady ? Task.CompletedTask : PowerCmd.Remove(this);

    public override int ModifyAttackHitCount(AttackCommand attack, int hitCount) =>
        hitCount > 1 && RuleAttacks.Matches(attack, Owner) ? 1 : hitCount;

    public override Task BeforeAttack(AttackCommand command)
    {
        // No frame for direct HP loss or other scripted effects.
        if (command.Attacker == Owner) _attack = new(command, _attack);
        return Task.CompletedTask;
    }

    public override decimal ModifyDamageCap(Creature? target, ValueProp props, Creature? dealer,
        CardModel? cardSource, CardPlay? cardPlay) =>
        _attack is { Command: var attack } && dealer == Owner && target?.Side == CombatSide.Player &&
        props == attack.DamageProps && RuleAttacks.Matches(attack, Owner) ? Cap : decimal.MaxValue;

    public override Task AfterAttack(PlayerChoiceContext context, AttackCommand command)
    {
        if (_attack?.Command == command) _attack = _attack.Outer;
        return Task.CompletedTask;
    }

    public override Task AfterSideTurnEnd(PlayerChoiceContext context, CombatSide side, IEnumerable<Creature> participants) =>
        side == CombatSide.Enemy && participants.Contains(Owner) ? PowerCmd.Remove(this) : Task.CompletedTask;
}

[RegisterPower]
public sealed class RuleSinglePower : ModPowerTemplate
{
    public override PowerType Type => PowerType.Debuff;
    public override PowerStackType StackType => PowerStackType.Single;
    public override PowerAssetProfile AssetProfile => new(
        ModAssetPaths.PowerIcon(nameof(RuleSinglePower)), ModAssetPaths.PowerIcon("RuleSinglePower_p"));

    public override Task AfterApplied(Creature? applier, CardModel? cardSource) =>
        RuleIntent.SingleReady ? Task.CompletedTask : PowerCmd.Remove(this);

    public override int ModifyAttackHitCount(AttackCommand attack, int hitCount) =>
        hitCount > 1 && RuleAttacks.Matches(attack, Owner) ? 1 : hitCount;

    public override Task AfterSideTurnEnd(PlayerChoiceContext context, CombatSide side, IEnumerable<Creature> participants) =>
        side == CombatSide.Enemy && participants.Contains(Owner) ? PowerCmd.Remove(this) : Task.CompletedTask;
}
