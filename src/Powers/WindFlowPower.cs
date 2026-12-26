using GZR_KZB.Assets;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Content;

namespace GZR_KZB.Powers;

[RegisterPower]
public sealed class WindFlowPower : ModPowerTemplate
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;
    public override PowerAssetProfile AssetProfile => new(
        ModAssetPaths.PowerIcon(nameof(WindFlowPower)), ModAssetPaths.PowerIcon("WindFlowPower_p"));

    private int _stormTurn = -1;
    private bool Active(Player player) => player.Creature == Owner && Owner.IsAlive &&
        Owner.CombatState?.CurrentSide == CombatSide.Player && !CombatManager.Instance.IsOverOrEnding;

    // Only CardCmd.Discard emits this event, not normal card play or end-of-turn cleanup.
    public override async Task AfterCardDiscarded(PlayerChoiceContext context, CardModel card)
    {
        if (!Active(card.Owner)) return;
        Flash();
        await CreatureCmd.GainBlock(Owner, 3, ValueProp.Unpowered, null);
    }

    public override async Task AfterShuffle(PlayerChoiceContext context, Player shuffler)
    {
        // A refill during opening draws precedes AfterPlayerTurnStart. Use the turn counter instead.
        if (!Active(shuffler) || shuffler.PlayerCombatState is not { } state || state.DrawPile.IsEmpty ||
            _stormTurn == state.TurnNumber || Owner.CombatState is not { } combat) return;
        var targets = combat.HittableEnemies.ToArray();
        if (targets.Length == 0) return;
        _stormTurn = state.TurnNumber;
        Flash();
        await PlayerCmd.GainEnergy(1, shuffler);
        await CreatureCmd.Damage(context, targets, 6, ValueProp.Unpowered, Owner);
    }
}
