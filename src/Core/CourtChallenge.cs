using GZR_KZB.Powers;
using HarmonyLib;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves.Managers;
#if MY_GUZHENREN
using Court = MyGuZhenRen.Acts.MyGuZhenRenFinalAct;
#else
using Court = GuZhenRen.Acts.GuZhenRenFinalAct;
#endif

namespace GZR_KZB.Core;

// Opt in at combat entry. No changes to the act list, boss stats or move machine.
internal static class CourtChallenge
{
    internal static void Initialize()
    {
        // 0.115 has a fourth switch arm with no unlock, just two errors. Leave
        // the rest of UpdateAfterCombatWon (stats, milestones, kills) intact.
        try
        {
            var unlock = AccessTools.DeclaredMethod(typeof(ProgressSaveManager), "ObtainCharUnlockEpoch", [typeof(Player), typeof(int)]);
            if (unlock?.ReturnType == typeof(void) && PatchProcessor.GetOriginalInstructions(unlock)
                .Any(i => i.operand is string text && text.Contains("is not yet implemented.", StringComparison.Ordinal)))
                new Harmony(Entry.ModId + ".CourtEpoch").Patch(unlock,
                    prefix: new HarmonyMethod(typeof(CourtChallenge), nameof(HasCharacterEpoch)));
        }
        catch (Exception ex) { Entry.Logger.Warn($"Court epoch guard unavailable: {ex.Message}"); }
        try
        {
            var added = AccessTools.DeclaredMethod(typeof(Parent.Monsters.LongGong), "AfterAddedToRoom", Type.EmptyTypes);
            if (added?.ReturnType != typeof(Task))
            {
                Entry.Logger.Warn("Court challenge unavailable on this parent version; using the original battle.");
                return;
            }
            new Harmony(Entry.ModId + ".CourtChallenge").Patch(added,
                postfix: new HarmonyMethod(typeof(CourtChallenge), nameof(OnEntry)));
        }
        catch (Exception ex) { Entry.Logger.Warn($"Court challenge unavailable: {ex.Message}"); }
    }

    private static bool HasCharacterEpoch(Player __0, int __1) => __1 != 3 ||
        __0.RunState is not { CurrentActIndex: 3, Act: Court };

    internal static int Resolve(string tier, NetGameType mode, int players) =>
        mode != NetGameType.Singleplayer || players != 1 ? 0 : tier switch { "guard" => 2, "fate" => 3, _ => 0 };

    private static void OnEntry(Parent.Monsters.LongGong __instance, ref Task __result)
    {
        var combat = __instance.CombatState;
        if (combat.Encounter is not Parent.Encounters.LongGongEncounter ||
            combat.Players is not [{ Character: FangYuanCharacter }]) return;
        var mode = RunManager.Instance.NetService?.Type ?? NetGameType.None;
        var tier = Resolve(ModSettingsPage.CourtDifficulty(), mode, combat.Players.Count);
        if (tier > 0) __result = Apply(__result, __instance, tier);
    }

    private static async Task Apply(Task original, Parent.Monsters.LongGong boss, int tier)
    {
        await original;
        var body = boss.Creature;
        if (!body.IsAlive || body.HasPower<CourtWardPower>()) return;
        var context = new ThrowingPlayerChoiceContext();
        await PowerCmd.Apply<CourtWardPower>(context, body, tier, body, null);
        if (tier == 3) await PowerCmd.Apply<FateClockPower>(context, body, 3, body, null);
    }
}
