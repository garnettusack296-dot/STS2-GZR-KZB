using System.Runtime.CompilerServices;
using GZR_KZB.Relics;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rooms;

namespace GZR_KZB.Core;

using Aperture = Parent.Relics.AbstractKongQiaoRelic;

internal static class TribulationImprint
{
    private const int Pending = 1;
    private sealed record Trial(ICombatState Combat, Player Player, int Rank, int Xp, TribulationLedger.Mark Mark);
    private static readonly ConditionalWeakTable<Aperture, Trial> Trials = new();

    internal static void Initialize()
    {
        var harmony = new Harmony(Entry.ModId + ".TribulationImprint");
        try
        {
            var type = typeof(Aperture);
            var start = AccessTools.DeclaredMethod(type, nameof(RelicModel.BeforeCombatStart), Type.EmptyTypes);
            var win = AccessTools.DeclaredMethod(type, nameof(RelicModel.AfterCombatVictory), [typeof(CombatRoom)]);
            if (start?.ReturnType != typeof(Task) || win?.ReturnType != typeof(Task))
                throw new MissingMethodException(type.Name, "Tribulation callbacks");
            HarmonyMethod Hook(string name) => new(typeof(TribulationImprint), name);
            harmony.Patch(start, postfix: Hook(nameof(AfterStart)));
            harmony.Patch(win, prefix: Hook(nameof(BeforeWin)), postfix: Hook(nameof(AfterWin)));
        }
        catch (Exception ex)
        {
            harmony.UnpatchAll(harmony.Id);
            Entry.Logger.Warn($"[TribulationImprint] No new marks: {ex.Message}");
        }
    }

    private static void AfterStart(Aperture __instance, ref Task __result) =>
        __result = Remember(__result, __instance);

    // The final applied trial may differ from the roll in co-op, and its power is gone at victory.
    private static async Task Remember(Task opening, Aperture aperture)
    {
        await opening;
        Trials.Remove(aperture);
        if (aperture is Parent.Relics.XianTaiGu || aperture.IsMelted || aperture.Rank is < 5 or >= 10 ||
            aperture.TribulationState != Pending || aperture.Owner is not { } player ||
            player.GetRelic<Aperture>() != aperture || player.Creature.CombatState is not { } combat ||
            player.Creature.GetPower<PlayerTribulationPower>() is not { } effect || effect.Applier != player.Creature ||
            !TribulationSystem.TryDecodeDefinition(effect.Amount, out var definition) ||
            definition.Type != TribulationSystem.GetNextType(aperture.Rank, aperture.Xp) ||
            TribulationLedger.Find(definition.Id) is not { } mark) return;
        Trials.Add(aperture, new(combat, player, aperture.Rank, aperture.Xp, mark));
    }

    private static void BeforeWin(Aperture __instance, CombatRoom __0, out Trial? __state)
    {
        __state = null;
        if (!Trials.TryGetValue(__instance, out var trial) || trial.Combat != __0.CombatState || !Trials.Remove(__instance)) return;
        if (!__instance.IsMelted && __instance.TribulationState == Pending && trial.Player.Creature.IsAlive &&
            trial.Player.GetRelic<Aperture>() == __instance && __instance.Rank == trial.Rank && __instance.Xp == trial.Xp)
            __state = trial;
    }

    private static void AfterWin(Trial? __state, ref Task __result)
    {
        if (__state != null) __result = Settle(__result, __state);
    }

    private static async Task Settle(Task victory, Trial trial)
    {
        await victory;
        var player = trial.Player;
        // Ascension replaces the aperture. The next trial may already be pending at rank eight.
        var current = player.GetRelic<Aperture>();
        if (!player.Creature.IsAlive || current is null or Parent.Relics.XianTaiGu || current.IsMelted ||
            !(current.Rank == trial.Rank + 1 || (current.Rank == trial.Rank && current.Xp == trial.Xp + 1))) return;
        var ledger = player.GetRelic<TribulationLedger>() ?? await RelicCmd.Obtain<TribulationLedger>(player);
        if (!ledger.IsMelted) ledger.Earn(trial.Mark);
    }
}
