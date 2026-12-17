using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves.Runs;
using STS2RitsuLib.Interop.AutoRegistration;

namespace GZR_KZB.Relics;

// Like Girya, this is part of the owning player's run, not a profile setting or a card copy.
// Max HP is already saved by the game. Never grant it again when restoring the ledger.
[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class ShiDaoDiYun : ExtensionRelicBase
{
    internal const int StatLimit = 3;
    public override RelicRarity Rarity => RelicRarity.Event;
    public override bool IsAllowedInShops => false;
    protected override bool IsAllowedInternal(IRunState runState) => false;
    public override bool ShowCounter => true;
    public override int DisplayAmount => Meals;
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new DynamicVar(nameof(Meals), 0), new DynamicVar(nameof(HealthGained), 0),
         new DynamicVar(nameof(Might), 0), new DynamicVar(nameof(Agility), 0)];

    [SavedProperty]
    public int Meals
    {
        get => DynamicVars[nameof(Meals)].IntValue;
        set { AssertMutable(); DynamicVars[nameof(Meals)].BaseValue = value; InvokeDisplayAmountChanged(); }
    }

    [SavedProperty]
    public int HealthGained
    {
        get => DynamicVars[nameof(HealthGained)].IntValue;
        set { AssertMutable(); DynamicVars[nameof(HealthGained)].BaseValue = value; }
    }

    [SavedProperty]
    public int Might
    {
        get => DynamicVars[nameof(Might)].IntValue;
        set { AssertMutable(); DynamicVars[nameof(Might)].BaseValue = Math.Clamp(value, 0, StatLimit); }
    }

    [SavedProperty]
    public int Agility
    {
        get => DynamicVars[nameof(Agility)].IntValue;
        set { AssertMutable(); DynamicVars[nameof(Agility)].BaseValue = Math.Clamp(value, 0, StatLimit); }
    }

    // Player.SyncWithSerializedPlayer replaces relic instances even within a room.
    // Only entering combat should refresh this budget, not reconstructing the relic.
    private bool _fed;

    [SavedProperty]
    public bool FedThisCombat
    {
        get => _fed;
        set
        {
            AssertMutable();
            _fed = value;
            Status = value ? RelicStatus.Disabled : RelicStatus.Normal;
        }
    }

    public override async Task AfterRoomEntered(AbstractRoom room)
    {
        if (room is not CombatRoom || IsMelted) return;
        FedThisCombat = false;
        if (Might == 0 && Agility == 0) return;
        Flash();
        var context = new ThrowingPlayerChoiceContext();
        if (Might > 0) await PowerCmd.Apply<StrengthPower>(context, Owner.Creature, Might, Owner.Creature, null);
        if (Agility > 0) await PowerCmd.Apply<DexterityPower>(context, Owner.Creature, Agility, Owner.Creature, null);
    }

    internal async Task Nourish(int maxHp, bool strength, bool dexterity)
    {
        if (FedThisCombat || IsMelted) return;
        FedThisCombat = true; // Reserve before any command can trigger further actions or replays.
        if (strength) Might++;
        if (dexterity) Agility++;
        var before = Owner.Creature.MaxHp;
        await CreatureCmd.GainMaxHp(Owner.Creature, maxHp);
        HealthGained += Math.Max(0, Owner.Creature.MaxHp - before);
        Meals++;
        Flash();
    }
}
