using System.Runtime.CompilerServices;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Rooms;

namespace GZR_KZB.Core;

// Only the kind is rolled on hit. Do not reserve a relic, change card rarity, or
// fill a potion slot during combat. The room owns and saves the actual rewards.
internal static class TheftSpoils
{
    private enum Kind { Potion, Card, Relic }
    private static readonly ConditionalWeakTable<ICombatState, Dictionary<Player, List<Kind>>> Pending = new();
    internal static bool Ready { get; private set; }

    internal static void Initialize()
    {
        var h = new Harmony(Entry.ModId + ".TheftSpoils");
        try
        {
            h.Patch(AccessTools.DeclaredMethod(typeof(Hook), nameof(Hook.AfterDamageGiven)),
                prefix: new HarmonyMethod(typeof(TheftSpoils), nameof(OnHit)));
            h.Patch(AccessTools.DeclaredMethod(typeof(Hook), nameof(Hook.AfterCombatVictory)),
                prefix: new HarmonyMethod(typeof(TheftSpoils), nameof(OnVictory)));
            Ready = true;
        }
        catch (Exception e)
        {
            h.UnpatchAll(h.Id);
            Entry.Logger.Warn("Theft spoils unavailable: " + e.Message);
        }
    }

#if COMBAT_CHECK
    internal static Func<int, int>? TestRoll;
#endif
    private static int Roll(Player player, int max)
    {
#if COMBAT_CHECK
        if (TestRoll != null) return TestRoll(max);
#endif
        return player.RunState.Rng.Niche.NextInt(max);
    }

    // The engine reports one committed hit per receiver, including lethal and fully
    // blocked hits. A preview, a miss, a self-hit, or an ownerless effect is not a hit.
    private static void OnHit(ICombatState __1, Creature? __2, DamageResult __3, Creature __5, CardModel? __6)
    {
        if (__2?.Player is not { } player || __6 is not { IsMutable: true } card || card.Owner != player ||
            !__5.IsEnemy || __3.TotalDamage <= 0 || !__3.Receiver.IsEnemy ||
            !GuZhenRenTagRules.HasEffectiveTag(card, GuZhenRenTags.TouDao) || Roll(player, 100) >= 5) return;
        var ledger = Pending.GetOrCreateValue(__1);
        if (!ledger.TryGetValue(player, out var spoils)) ledger[player] = spoils = [];
        spoils.Add((Kind)Roll(player, 3));
    }

    private static void OnVictory(CombatRoom __2)
    {
        var fight = __2.CombatState;
        if (!Pending.TryGetValue(fight, out var ledger)) return;
        Pending.Remove(fight);
        foreach (var player in fight.Players)
        {
            if (!ledger.TryGetValue(player, out var spoils)) continue;
            foreach (var kind in spoils)
            {
                Reward reward = kind switch
                {
                    Kind.Potion => new PotionReward(player),
                    Kind.Card => new CardReward(CardCreationOptions.ForRoom(player, RoomType.Monster), 1, player),
                    _ => new RelicReward(player)
                };
                __2.AddExtraReward(player, reward);
            }
        }
    }
}
