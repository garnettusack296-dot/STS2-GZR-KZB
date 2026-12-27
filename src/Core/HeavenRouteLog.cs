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
        if (__instance.DebugOnlyGetState() is { CurrentActIndex: 2 } run) Report(run, "leaving-act-3");
    }

    private static void Report(RunState run, string reason)
    {
        if (run.Players.Count != 1 || run.Players[0].Character is not FangYuanCharacter) return;
        Entry.Logger.Info($"[HeavenRoute] {reason} {ParentMod.Id} mode={run.GameMode} custom={run.IsCustomGame} " +
                          $"A{run.AscensionLevel} acts={string.Join(',', run.Acts.Select(a => a.Id.Entry))}");
    }
}
