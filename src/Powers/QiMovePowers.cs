using MegaCrit.Sts2.Core.Entities.Powers;
using STS2RitsuLib.Interop.AutoRegistration;

namespace GZR_KZB.Powers;

// QiSea tracks the first normal vent of the turn, including vents before this
// power was played. Neither replaying the card nor Hu Ang resets that ledger.
[RegisterPower]
public sealed class WuLiangQiHaiPower : QiCardPower
{
    public override PowerStackType StackType => PowerStackType.Single;
}
