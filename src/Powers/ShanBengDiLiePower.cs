using GZR_KZB.Assets;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Content;

namespace GZR_KZB.Powers;

[RegisterPower]
public sealed class ShanBengDiLiePower : ModPowerTemplate
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override PowerAssetProfile AssetProfile => new(
        ModAssetPaths.PowerIcon(nameof(ShanBengDiLiePower)), ModAssetPaths.PowerIcon("ShanBengDiLiePower_p"));

    private Queue<(int Damage, int Stacks)>? _losses;
    private bool _resolving;

    public override Task AfterApplied(Creature? applier, CardModel? cardSource)
    {
        Owner.BlockChanged += Record;
        Removed += Detach;
        return Task.CompletedTask;
    }

    private void Detach()
    {
        Owner.BlockChanged -= Record;
        Removed -= Detach;
        _losses?.Clear();
    }

    public override Task AfterCombatEnd(CombatRoom room)
    {
        Detach();
        return Task.CompletedTask;
    }

    // BlockChanged is synchronous. Only record here, never run damage inside the setter.
    // Both versions of JiTu trim via LoseBlock and prevent the subsequent natural clear.
    private void Record(int before, int after)
    {
        if (before > after && Amount > 0 && Owner.IsAlive && !CombatManager.Instance.IsOverOrEnding)
            (_losses ??= new()).Enqueue((before - after, Amount));
    }

    public override Task AfterDamageReceived(PlayerChoiceContext context, Creature target, DamageResult result,
        ValueProp props, Creature? dealer, CardModel? cardSource) =>
        target == Owner ? ResolveLosses(context) : Task.CompletedTask;

    public override Task AfterBlockCleared(Creature creature) => creature == Owner && _losses is { Count: > 0 }
        ? ResolveLosses(new BlockingPlayerChoiceContext()) : Task.CompletedTask;

    internal async Task ResolveLosses(PlayerChoiceContext context)
    {
        if (_resolving || _losses is not { Count: > 0 } losses) return;
        _resolving = true;
        try
        {
            // A nested loss belongs behind the current burst. Every hit rolls again against
            // the live targets, including on remote clients and after killing the first target.
            while (losses.TryDequeue(out var loss))
            {
                for (var i = 0; i < loss.Stacks; i++)
                {
                    if (!Owner.IsAlive || Owner.Player is not { } player || Owner.CombatState is not { } combat ||
                        CombatManager.Instance.IsOverOrEnding || Owner.GetPower<ShanBengDiLiePower>() != this) return;
                    var enemies = combat.HittableEnemies.Where(e => e.IsAlive).ToArray();
                    if (enemies.Length == 0) return;
                    var target = player.RunState.Rng.CombatTargets.NextItem(enemies);
                    if (target == null) return;
                    if (i == 0) Flash();
                    await CreatureCmd.Damage(context, target, loss.Damage, ValueProp.Unpowered, Owner);
                }
            }
        }
        finally
        {
            losses.Clear();
            _resolving = false;
        }
    }
}
