using GZR_KZB.Assets;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Content;

namespace GZR_KZB.Powers;

// Unlike Dao Marks and the temporary miss bonus, only these stacks can pay costs.
[RegisterPower]
public sealed class StoredLuckPower : ModPowerTemplate
{
    internal const int PointsPerStack = 20;
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override PowerAssetProfile AssetProfile => new(
        ModAssetPaths.PowerIcon(nameof(StoredLuckPower)), ModAssetPaths.PowerIcon("StoredLuckPower_p"));
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BonusVar()];

    private sealed class BonusVar() : DynamicVar("Bonus", 0)
    {
        public override string ToString() => _owner is StoredLuckPower { IsMutable: true } luck
            ? (luck.Amount * (decimal)PointsPerStack).ToString("0") : "—";
    }
}
