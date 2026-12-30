using MegaCrit.Sts2.Core.Entities.Powers;
using STS2RitsuLib.Interop.AutoRegistration;

namespace GZR_KZB.Powers;

[RegisterPower]
public sealed class SuiXinLianGuPower : RefinementBuff
{
    public override PowerStackType StackType => PowerStackType.Single;
}
