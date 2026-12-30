using System.Runtime.CompilerServices;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;

namespace GZR_KZB.Core;

// The native negative Strength counter is the debuff. Never overwrite a player's
// total Strength: keep just the part actually lost to occupied slots this fight.
internal static class DominionBurden
{
    private static readonly ConditionalWeakTable<PlayerCombatState, Dictionary<Creature, int>> Charges = new();

    internal static async Task Sync(Player owner, IEnumerable<Creature> roster)
    {
        var body = owner.Creature;
        if (owner.PlayerCombatState is not { } state || body.CombatState == null || !body.IsAlive) return;
        var team = roster.Where(c => c.IsAlive && c.PetOwner == owner && c.Monster != null &&
            c.CombatState == body.CombatState).ToArray();
        if (team.Length == 0 && !Charges.TryGetValue(state, out _)) return;
        var paid = Charges.GetOrCreateValue(state);
        var leaving = paid.Keys.Except(team).ToArray();
        var joining = team.Where(c => !paid.ContainsKey(c)).ToArray();
        if (joining.Length == 0 && leaving.Length == 0) return;

        // A replacement reuses the existing slots, including any that were
        // protected by Artifact. Only the net increase inflicts a new debuff.
        int incoming = joining.Sum(c => Dominion.Cost(c.Monster!));
        int extra = incoming - leaving.Sum(c => Dominion.Cost(c.Monster!));
        int carried = leaving.Sum(c => paid[c]);
        foreach (var old in leaving) paid.Remove(old);
        foreach (var recruit in joining) paid.Add(recruit, 0);
        body.PowerRemoved -= OnRemoved;
        if (paid.Count > 0) body.PowerRemoved += OnRemoved;

        var context = new ThrowingPlayerChoiceContext();
        if (extra > 0)
        {
            int before = body.GetPowerAmount<StrengthPower>();
            await PowerCmd.Apply<StrengthPower>(context, body, -extra, body, null);
            carried += Math.Clamp(before - body.GetPowerAmount<StrengthPower>(), 0, extra);
        }
        foreach (var recruit in joining)
        {
            int cost = Math.Min(carried, Dominion.Cost(recruit.Monster!));
            paid[recruit] = cost;
            carried -= cost;
        }
        if (carried > 0) await PowerCmd.Apply<StrengthPower>(context, body, carried, body, null);
    }

    private static void OnRemoved(PowerModel power)
    {
        // Cleansing a negative stack already restores that much Strength. A
        // normal crossing through zero (e.g. a Strength potion) is not a cleanse.
        if (power is not StrengthPower { Amount: < 0 } || power.Owner.Player?.PlayerCombatState is not { } state ||
            !Charges.TryGetValue(state, out var paid)) return;
        int restored = -power.Amount;
        foreach (var member in paid.Keys.ToArray())
        {
            int amount = Math.Min(restored, paid[member]);
            paid[member] -= amount;
            restored -= amount;
            if (restored == 0) break;
        }
    }
}
