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
    private const int PartsPerPoint = 3;

    public override RelicRarity Rarity => RelicRarity.Event;
    public override bool IsAllowedInShops => false;
    protected override bool IsAllowedInternal(IRunState runState) => false;
    public override bool ShowCounter => true;
    public override int DisplayAmount => Meals;
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new DynamicVar(nameof(Meals), 0), new DynamicVar(nameof(HealthGained), 0),
         new DynamicVar(nameof(Might), 0), new DynamicVar(nameof(Agility), 0),
         new DynamicVar(nameof(MightParts), 0), new DynamicVar(nameof(AgilityParts), 0)];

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
        set { AssertMutable(); DynamicVars[nameof(Might)].BaseValue = Math.Max(0, value); }
    }

    [SavedProperty]
    public int Agility
    {
        get => DynamicVars[nameof(Agility)].IntValue;
        set { AssertMutable(); DynamicVars[nameof(Agility)].BaseValue = Math.Max(0, value); }
    }

    // Old saves already contain whole points. Only new kills contribute to these remainders.
    [SavedProperty]
    public int MightParts
    {
        get => DynamicVars[nameof(MightParts)].IntValue;
        set { AssertMutable(); DynamicVars[nameof(MightParts)].BaseValue = Math.Clamp(value, 0, PartsPerPoint - 1); }
    }

    [SavedProperty]
    public int AgilityParts
    {
        get => DynamicVars[nameof(AgilityParts)].IntValue;
        set { AssertMutable(); DynamicVars[nameof(AgilityParts)].BaseValue = Math.Clamp(value, 0, PartsPerPoint - 1); }
    }

    public override async Task AfterRoomEntered(AbstractRoom room)
    {
        if (room is not CombatRoom || IsMelted) return;
        if (Might == 0 && Agility == 0) return;
        Flash();
        var context = new ThrowingPlayerChoiceContext();
        if (Might > 0) await PowerCmd.Apply<StrengthPower>(context, Owner.Creature, Might, Owner.Creature, null);
        if (Agility > 0) await PowerCmd.Apply<DexterityPower>(context, Owner.Creature, Agility, Owner.Creature, null);
    }

    internal async Task Nourish(int meals, int maxHpPerMeal, bool strength, bool dexterity)
    {
        if (meals <= 0 || IsMelted) return;
        int extra = Owner.GetRelic<GluttonFeast>()?.ExtraPart() ?? 0;
        (int points, int parts) Accrue(int points, int parts)
        {
            var (earned, remainder) = Math.DivRem(parts + meals + extra, PartsPerPoint);
            return (points + earned, remainder);
        }
        if (strength) (Might, MightParts) = Accrue(Might, MightParts);
        if (dexterity) (Agility, AgilityParts) = Accrue(Agility, AgilityParts);
        var before = Owner.Creature.MaxHp;
        await CreatureCmd.GainMaxHp(Owner.Creature, maxHpPerMeal * meals);
        HealthGained += Math.Max(0, Owner.Creature.MaxHp - before);
        Meals += meals;
        Flash();
    }
}
