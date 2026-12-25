using GZR_KZB.Powers;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves.Runs;
using STS2RitsuLib.Interop.AutoRegistration;

namespace GZR_KZB.Relics;

// Player-owned progression, never part of a shuffled or duplicated combat card.
[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class SoulLedger : ExtensionRelicBase
{
    public override RelicRarity Rarity => RelicRarity.Event;
    public override bool IsAllowedInShops => false;
    protected override bool IsAllowedInternal(IRunState runState) => false;
    public override bool ShowCounter => true;
    public override int DisplayAmount => Sessions;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar(nameof(Sessions), 0)];

    [SavedProperty]
    public int Sessions
    {
        get => DynamicVars[nameof(Sessions)].IntValue;
        set { AssertMutable(); DynamicVars[nameof(Sessions)].BaseValue = Math.Clamp(value, 0, 6); InvokeDisplayAmountChanged(); }
    }

    [SavedProperty] public bool Pending { get; set; }
    [SavedProperty] public bool SettledThisCombat { get; set; }

    public override async Task AfterRoomEntered(AbstractRoom room)
    {
        if (room is not CombatRoom || IsMelted) return;
        Pending = SettledThisCombat = false;
        var opening = Sessions switch { >= 6 => 3, >= 3 => 2, >= 1 => 1, _ => 0 };
        await SoulPower.Gain(new ThrowingPlayerChoiceContext(), Owner.Creature, opening, null);
    }

    internal void Settle()
    {
        if (!Pending || IsMelted) return;
        Pending = false;
        if (SettledThisCombat || Sessions >= 6) return;
        SettledThisCombat = true;
        Sessions++;
        Flash();
    }

    public override Task AfterCombatVictory(CombatRoom room)
    {
        // Finishing a fight before your next turn must not punish the player.
        if (Owner.Creature.IsAlive) Settle();
        return Task.CompletedTask;
    }
}
