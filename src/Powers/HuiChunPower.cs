using GZR_KZB.Assets;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Content;

namespace GZR_KZB.Powers;

[RegisterPower]
public sealed class HuiChunPower : ModPowerTemplate
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override PowerAssetProfile AssetProfile => new(
        ModAssetPaths.PowerIcon(nameof(HuiChunPower)), ModAssetPaths.PowerIcon("HuiChunPower_p"));

    // One charge is one future turn, not an increase in output. Healing and Wood marks
    // never create new charges. Use the same timing as the game's EnergyNextTurnPower.
    public override async Task AfterEnergyReset(Player player)
    {
        if (player != Owner.Player || !Owner.IsAlive || Amount <= 0) return;
        Flash();
        await PowerCmd.Decrement(this);
        await PlayerCmd.GainEnergy(1, player);
        await CreatureCmd.Heal(player.Creature, 2);
    }
}
