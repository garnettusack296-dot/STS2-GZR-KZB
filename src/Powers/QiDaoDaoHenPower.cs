using GZR_KZB.Assets;
using GZR_KZB.Relics;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Content;

namespace GZR_KZB.Powers;

[RegisterPower]
public sealed class QiDaoDaoHenPower : AbstractDaoHenPower
{
    public override PowerAssetProfile AssetProfile => new(
        ModAssetPaths.PowerIcon(nameof(QiDaoDaoHenPower)), ModAssetPaths.PowerIcon("QiDaoDaoHenPower_p"));

    private bool _awarding;

    // Check resulting stacks, not cumulative gain. The power can be removed,
    // reapplied or reduced by Hu Ang; the relic is still run-owned.
    public override async Task AfterPowerAmountChanged(PlayerChoiceContext context, PowerModel power, decimal amount,
        Creature? applier, CardModel? cardSource)
    {
        if (power != this || amount <= 0 || Amount < TwoMillionQi.Threshold || _awarding ||
            Owner?.Player is not { PlayerCombatState: not null } player || !CombatManager.Instance.IsInProgress ||
            player.Relics.Any(r => r is TwoMillionQi)) return;
        _awarding = true;
        try
        {
            await RelicCmd.Obtain<TwoMillionQi>(player);
            Flash();
        }
        finally { _awarding = false; }
    }
}
