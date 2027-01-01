using MegaCrit.Sts2.Core.Entities.Powers;
using STS2RitsuLib.Interop.AutoRegistration;

namespace GZR_KZB.Powers;

// Combat-long permissions. QiSea checks the owner's live powers when committing
// an action, so neither duplicated cards nor another player's grants unlock more uses.
[RegisterPower]
public sealed class TianQiPower : QiCardPower
{
    public override PowerStackType StackType => PowerStackType.Single;
}

[RegisterPower]
public sealed class DiQiPower : QiCardPower
{
    public override PowerStackType StackType => PowerStackType.Single;
}

[RegisterPower]
public sealed class RenQiPower : QiCardPower
{
    public override PowerStackType StackType => PowerStackType.Single;
}
