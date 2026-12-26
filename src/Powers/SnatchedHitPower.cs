using GZR_KZB.Assets;
using GZR_KZB.Core;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Commands.Builders;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Content;

namespace GZR_KZB.Powers;

[RegisterPower]
public sealed class SnatchedHitPower : ModPowerTemplate
{
    public override PowerType Type => PowerType.Debuff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override PowerAssetProfile AssetProfile => new(
        ModAssetPaths.PowerIcon(nameof(SnatchedHitPower)), ModAssetPaths.PowerIcon("SnatchedHitPower_p"));

    public override Task AfterApplied(Creature? applier, CardModel? cardSource) =>
        RuleIntent.SingleReady && Owner.IsEnemy ? Task.CompletedTask : PowerCmd.Remove(this);

    private int Reduce(int hits) => hits > 1 && Amount > 0 ? Math.Max(1, hits - Amount) : hits;

    // Intent and theft queries start from the raw repeat count. Actual commands already
    // run through each power in turn, so our hit hook only applies our own reduction.
    internal static int Remaining(Creature enemy, int repeats)
    {
        if (repeats <= 1 || !enemy.IsEnemy) return repeats;
        if (enemy.GetPower<RuleSinglePower>() is { Amount: > 0 }) return 1;
        return enemy.GetPower<SnatchedHitPower>()?.Reduce(repeats) ?? repeats;
    }

    public override int ModifyAttackHitCount(AttackCommand attack, int hitCount) =>
        RuleAttacks.Matches(attack, Owner) ? Reduce(hitCount) : hitCount;

    public override Task AfterSideTurnEnd(PlayerChoiceContext context, CombatSide side, IEnumerable<Creature> participants) =>
        side == CombatSide.Enemy && participants.Contains(Owner) ? PowerCmd.Remove(this) : Task.CompletedTask;
}
