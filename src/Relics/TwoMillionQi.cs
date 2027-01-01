using GZR_KZB.Core;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Runs;
using STS2RitsuLib.Interop.AutoRegistration;

namespace GZR_KZB.Relics;

// A milestone, not a shop/event roll. Ownership is the persistent flag;
// the name isn't a grant of two million actual stacks.
[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class TwoMillionQi : ExtensionRelicBase
{
    internal const int Threshold = 30;
    public override RelicRarity Rarity => RelicRarity.Event;
    public override bool IsAllowedInShops => false;
    protected override bool IsAllowedInternal(IRunState runState) => false;

    // RelicCmd calls this after insertion. Loading a save, querying Depth and
    // gaining more marks do not constitute another acquisition.
    public override Task AfterObtained()
    {
        if (!IsMelted && Owner.GetRelic<TwoMillionQi>() == this) QiMilestoneAudio.OnPickup(Owner);
        return Task.CompletedTask;
    }
}
