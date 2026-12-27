using GZR_KZB.Assets;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Content;

namespace GZR_KZB.Powers;

// The badge is a bank, not a second copy of ZhuanYun. Keep its turn stamp and
// Fate switch even when a winning roll spends the entire balance.
[RegisterPower]
public sealed class SpareLuckPower : ModPowerTemplate
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override PowerAssetProfile AssetProfile => new(
        ModAssetPaths.PowerIcon(nameof(SpareLuckPower)), ModAssetPaths.PowerIcon("SpareLuckPower_p"));
    internal const int PointsPerStack = 15;
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new DynamicVar("Stock", 0), new DynamicVar("Bonus", 0), new ShiftVar()];
    public override int DisplayAmount => DynamicVars["Stock"].IntValue;
    internal bool Foreseen { get; set; }
    private int _lastMisfortune = -1;
    private bool Unlocked => Foreseen || Owner?.GetPowerAmount<YunDaoDaoHenPower>() >= 8;

    private sealed class ShiftVar() : DynamicVar("Shift", 0)
    {
        public override string ToString()
        {
            if (_owner is not SpareLuckPower { IsMutable: true } bank) return "—";
            var key = bank._lastMisfortune == bank.Owner?.Player?.PlayerCombatState?.TurnNumber ? "spent" :
                bank.Unlocked ? "ready" : "locked";
            return new LocString("powers", bank.Id.Entry + "." + key).GetFormattedText();
        }
    }

    internal bool Settle(bool won, int turn)
    {
        if (won && DisplayAmount == 0) return false;
        bool shift = !won && turn != _lastMisfortune && Unlocked;
        if (shift) _lastMisfortune = turn;
        DynamicVars["Stock"].BaseValue = won ? 0 : Math.Min(2, DisplayAmount + 1);
        DynamicVars["Bonus"].BaseValue = DisplayAmount * PointsPerStack;
        InvokeDisplayAmountChanged();
        Flash();
        return shift;
    }
}
