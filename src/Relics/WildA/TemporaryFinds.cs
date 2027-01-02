using GZR_KZB.Assets;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Content;
using STS2RitsuLib.Scaffolding.Content.Patches;

namespace GZR_KZB.Relics;

// Let the game expire only the temporary portion. The displayed source is the
// actual relic rather than a potion, a card, or a second copy of its description.
[RegisterPower]
public sealed class OxHornPower : TemporaryStrengthPower, IModPowerAssetOverrides
{
    public override AbstractModel OriginModel => ModelDb.Relic<AzureOxHorn>();
    public PowerAssetProfile AssetProfile => new(
        ModAssetPaths.PowerIcon("NianShouFormPower"), ModAssetPaths.PowerIcon("NianShouFormPower_p"));
    public string? CustomIconPath => AssetProfile.IconPath;
    public string? CustomBigIconPath => AssetProfile.BigIconPath;
}

[RegisterPower]
public sealed class BeastStrandPower : TemporaryThornsPower, IModPowerAssetOverrides
{
    public override AbstractModel OriginModel => ModelDb.Relic<BeastBoneStrand>();
    public PowerAssetProfile AssetProfile => new(
        ModAssetPaths.PowerIcon("JianJiaoFormPower"), ModAssetPaths.PowerIcon("JianJiaoFormPower_p"));
    public string? CustomIconPath => AssetProfile.IconPath;
    public string? CustomBigIconPath => AssetProfile.BigIconPath;
}
