using System.Reflection;
using HarmonyLib;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Runs;
#if MY_GUZHENREN
using Court = MyGuZhenRen.Acts.MyGuZhenRenFinalAct;
#else
using Court = GuZhenRen.Acts.GuZhenRenFinalAct;
#endif

namespace GZR_KZB.Core;

// QuickSL builds replacement acts while the previous game is still active.
// It bypasses the character select prefix that normally appends Long Gong.
internal static class QuickRestartCourt
{
    private static bool _checked;
    private static Func<bool,bool>? _enabled;

    internal static void EnsureInstalled()
    {
        if (_checked) return;
        _checked = true;
        try
        {
            var runtime = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a =>
                a.GetName().Name == "QuickSlAndRerollStart.Runtime");
            if (runtime == null) return;
            const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.DeclaredOnly;
            var build = runtime.GetType("QuickSlAndRerollStart.QuickRestartService")?
                .GetMethod("BuildActsForRestart", flags, [typeof(string)]);
            var selection = ParentMod.FindType("Systems.LongGongAct4Selection")?
                .GetMethod("GetEffectiveEnabled", flags, [typeof(bool)]);
            if (build?.ReturnType != typeof(List<ActModel>) || selection?.ReturnType != typeof(bool))
            {
                Entry.Logger.Warn("[HeavenRoute] QuickSL or Court selection API changed; leaving restart untouched.");
                return;
            }
            _enabled = selection.CreateDelegate<Func<bool,bool>>();
            new Harmony(Entry.ModId + ".QuickRestartCourt").Patch(build,
                postfix: new HarmonyMethod(typeof(QuickRestartCourt), nameof(AfterBuild)) { priority = Priority.Last });
        }
        catch (Exception ex) { Entry.Logger.Warn($"[HeavenRoute] QuickSL compatibility unavailable: {ex.Message}"); }
    }

    internal static bool ShouldCarry(RunState? previous, NetGameType mode, IReadOnlyList<ActModel>? rolled) =>
        mode == NetGameType.Singleplayer && previous is
        {
            GameMode: GameMode.Standard, IsCustomGame: false,
            Players: [{ Character: FangYuanCharacter }], Acts: [_, _, _, Court]
        } && rolled is { Count: 3 } && !rolled.Any(act => act is Court);

    private static void AfterBuild(ref List<ActModel> __result)
    {
        try
        {
            var manager = RunManager.Instance;
            if (!ShouldCarry(manager.DebugOnlyGetState(), manager.NetService?.Type ?? NetGameType.None, __result) ||
                _enabled?.Invoke(false) != true) return;

            // Use the parent's canonical act, not the spent mutable encounter
            // list from the old run. NGame will create all four fresh instances.
            __result = [.. __result, ModelDb.Act<Court>()];
            Entry.Logger.Info($"[HeavenRoute] QuickSL restart: carried {ParentMod.Id} Court after three rolled acts.");
        }
        catch (Exception ex) { Entry.Logger.Warn($"[HeavenRoute] Keeping QuickSL's original route: {ex.Message}"); }
    }
}
