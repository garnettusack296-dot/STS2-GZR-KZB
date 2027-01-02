using HarmonyLib;
using MegaCrit.Sts2.Core.Runs;

namespace GZR_KZB.Core;

// A menu toggle is not evidence that this particular save contains the extra act.
// Observe the real itinerary, never append an act or redirect an existing run.
internal static class HeavenRouteLog
{
    internal static void Initialize()
    {
        var harmony = new Harmony(Entry.ModId + ".RouteLog");
        try
        {
            foreach (var method in new[] { nameof(RunManager.SetUpNewSingleplayer), nameof(RunManager.SetUpSavedSingleplayer) })
                harmony.Patch(AccessTools.Method(typeof(RunManager), method), postfix: new HarmonyMethod(typeof(HeavenRouteLog), nameof(ReportSetup)));
            foreach (var method in new[] { nameof(RunManager.SetUpNewMultiplayer), nameof(RunManager.SetUpSavedMultiplayer) })
                harmony.Patch(AccessTools.Method(typeof(RunManager), method), prefix: new HarmonyMethod(typeof(HeavenRouteLog), nameof(ReportParty)));
            harmony.Patch(AccessTools.Method(typeof(RunManager), nameof(RunManager.EnterNextAct)),
                prefix: new HarmonyMethod(typeof(HeavenRouteLog), nameof(ReportExit)));
        }
        catch (Exception ex)
        {
            harmony.UnpatchAll(harmony.Id);
            Entry.Logger.Warn($"Route logging unavailable: {ex.Message}");
        }
    }

    private static void ReportSetup(RunState __0, System.Reflection.MethodBase __originalMethod)
    {
        Report(__0, __originalMethod.Name);
        // Both mod load orders have finished by now. Only bind the optional
        // restart method here; never rewrite the itinerary of a loaded save.
        QuickRestartCourt.EnsureInstalled();
    }

    private static void ReportExit(RunManager __instance)
    {
        if (__instance.DebugOnlyGetState() is not { CurrentActIndex: 2 } run) return;
        if (run.Players.Count > 1) Party(run, "leaving-act-3");
        else Report(run, "leaving-act-3");
    }

    private static void ReportParty(RunState __0, System.Reflection.MethodBase __originalMethod) => Party(__0, __originalMethod.Name);

    // Log the incoming route even if loading later fails. No Steam IDs, seed,
    // deck contents, extra random draws or network messages. Never gate entry.
    private static void Party(RunState run, string step)
    {
        try
        {
            if (!run.Players.Any(p => p.Character is FangYuanCharacter)) return;
            bool icon = Godot.ResourceLoader.Exists($"res://{ParentMod.Id}/scenes/fang_yuan_icon.tscn");
            bool bg = Godot.ResourceLoader.Exists($"res://{ParentMod.Id}/scenes/fang_yuan_bg.tscn");
            Entry.Logger.Info($"[PartyRoute] {step} v{Entry.Version} {ParentMod.Id} players={run.Players.Count} " +
                $"act={run.CurrentActIndex + 1}/{run.Acts.Count} icon={icon} bg={bg} " +
                $"selection={run.Rng.CombatCardSelection.ToSerializable().counter} targets={run.Rng.CombatTargets.ToSerializable().counter}");
        }
        catch (Exception ex) { Entry.Logger.Warn($"[PartyRoute] Diagnostic skipped: {ex.GetType().Name}"); }
    }

    private static void Report(RunState run, string reason)
    {
        if (run.Players.Count != 1 || run.Players[0].Character is not FangYuanCharacter) return;
        Entry.Logger.Info($"[HeavenRoute] {reason} {ParentMod.Id} mode={run.GameMode} custom={run.IsCustomGame} " +
                          $"A{run.AscensionLevel} acts={string.Join(',', run.Acts.Select(a => a.Id.Entry))}");
    }
}
