using GZR_KZB.Core;
using GZR_KZB.Events;
using MegaCrit.Sts2.Core.Entities.Merchant;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves.Runs;
using STS2RitsuLib.Interop.AutoRegistration;

namespace GZR_KZB.Relics;

// One receipt per run, not one relic per visit. Keep the shop stamp even
// after delivery so going back to the same merchant cannot refresh stock.
[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class MarketLetter : ExtensionRelicBase
{
    public override RelicRarity Rarity => RelicRarity.Event;
    public override bool IsAllowedInShops => false;
    protected override bool IsAllowedInternal(IRunState runState) => false;
    [SavedProperty] public int Kind { get; set; }
    [SavedProperty] public int Act { get; set; } = -1;
    [SavedProperty] public int Floor { get; set; } = -1;
    [SavedProperty] public string Target { get; set; } = "";
    [SavedProperty] public string Formula { get; set; } = "";
    [SavedProperty] public bool Upgraded { get; set; }
    [SavedProperty] public int ExtraTrailFlags { get; set; }
    [SavedProperty] public int TrailCount { get; set; }
    protected override IEnumerable<DynamicVar> CanonicalVars => [new ContractVar()];

    private sealed class ContractVar() : DynamicVar("Contract", 0)
    {
        public override string ToString() => _owner is MarketLetter { IsMutable:true } letter
            ? (letter.Kind > 0 ? "\n" + MarketRumors.Describe(letter) : "") + TrailPacts.Describe(letter) : "";
    }

    internal void Settle()
    {
        Kind = 0;
        Target = Formula = "";
        Upgraded = false;
        Flash();
    }

    // A map is only relevant at an ordinary, unclaimed ? on a reachable route.
    // Both hooks see the real entering point, not an EventRoom nested in combat.
    public override IReadOnlySet<RoomType> ModifyUnknownMapPointRoomTypes(IReadOnlySet<RoomType> roomTypes) =>
        roomTypes.Contains(RoomType.Event) && MarketRumors.AtMarkedPoint(this)
            ? new HashSet<RoomType> { RoomType.Event } : roomTypes;

    public override EventModel ModifyNextEvent(EventModel currentEvent) => MarketRumors.AtMarkedPoint(this)
        ? EncounterPaths.ForRumor(Owner) : currentEvent;

    public override Task AfterRoomEntered(AbstractRoom room) => MarketRumors.OnEntry(this, room);
    public override decimal ModifyMerchantPrice(Player player, MerchantEntry entry, decimal originalPrice) =>
        player == Owner && !IsMelted && ExtraTrailFlags != 0 && Pilgrimage.Solo(player)
            ? TrailPacts.Discount(this, originalPrice) : originalPrice;

    public override async Task AfterCombatVictory(CombatRoom room)
    {
        await MarketRumors.OnVictory(this, room);
        if (!IsMelted && ExtraTrailFlags != 0 && Pilgrimage.Solo(Owner)) await TrailPacts.Victory(this);
    }
}
