using GZR_KZB.Assets;
using GZR_KZB.Cards;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Content;

namespace GZR_KZB.Powers;

[RegisterPower]
public sealed class EarthGuardPower : ModPowerTemplate
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;
    public override PowerAssetProfile AssetProfile => new(
        ModAssetPaths.PowerIcon(nameof(EarthGuardPower)), ModAssetPaths.PowerIcon("EarthGuardPower_p"));

    private int _heldTurn;
    private int _rewardedTurn;

    public override Task AfterBlockCleared(Creature creature)
    {
        if (creature == Owner && Owner.Player?.PlayerCombatState is { TurnNumber: > 1 } state)
            _heldTurn = EarthGuard.KeptBlock(creature) ? state.TurnNumber : 0;
        return Task.CompletedTask;
    }

    // Energy is reset after the retention check. Pay once, and only for this player's turn.
    public override async Task AfterEnergyReset(Player player)
    {
        if (player.Creature != Owner || !Owner.IsAlive || _heldTurn <= 1 || _rewardedTurn == _heldTurn ||
            player.PlayerCombatState?.TurnNumber != _heldTurn) return;
        _rewardedTurn = _heldTurn;
        Flash();
        await PlayerCmd.GainEnergy(1, player);
    }
}
