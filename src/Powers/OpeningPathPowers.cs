using GZR_KZB.Assets;
using GZR_KZB.Cards;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Content;
using STS2RitsuLib.Scaffolding.Content.Patches;

namespace GZR_KZB.Powers;

// The game's temporary-power bookkeeping adds real Thorns, including stacked copies,
// then subtracts only those stacks after the enemy turn. Keep our own origin for the tooltip.
[RegisterPower]
public sealed class StartRibsPower : TemporaryThornsPower, IModPowerAssetOverrides
{
    public override AbstractModel OriginModel => ModelDb.Card<StartRibs>();
    public PowerAssetProfile AssetProfile => new(
        ModAssetPaths.PowerIcon(nameof(JianJiaoFormPower)), ModAssetPaths.PowerIcon("JianJiaoFormPower_p"));
    public string? CustomIconPath => AssetProfile.IconPath;
    public string? CustomBigIconPath => AssetProfile.BigIconPath;
}
