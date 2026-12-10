using System.Reflection;
using GuZhenRen.Cards;
using HarmonyLib;

namespace GZR_KZB.Core;

/// <summary>
/// Harmony patch for GuZhenRen's LongLinGu:
/// Vanilla OnUpgrade only increases hidden CalculationBase (+1 hit) without visible Block change.
/// This patch additionally upgrades Block by +1 (2 -> 3) so the upgrade is clearly visible and rewarding.
/// </summary>
public static class LongLinGuPatch
{
    private static bool _initialized;

    public static void Initialize()
    {
        if (_initialized)
        {
            return;
        }

        _initialized = true;
        var method = typeof(LongLinGu).GetMethod("OnUpgrade", BindingFlags.Instance | BindingFlags.NonPublic);
        if (method == null)
        {
            Entry.Logger.Warn("LongLinGuPatch: LongLinGu.OnUpgrade not found.");
            return;
        }

        var harmony = new Harmony($"{Entry.ModId}.LongLinGuPatch");
        harmony.Patch(
            method,
            postfix: new HarmonyMethod(typeof(LongLinGuPatch), nameof(OnUpgradePostfix)));
    }

    private static void OnUpgradePostfix(LongLinGu __instance)
    {
        __instance.DynamicVars.Block.UpgradeValueBy(1m);
    }
}
