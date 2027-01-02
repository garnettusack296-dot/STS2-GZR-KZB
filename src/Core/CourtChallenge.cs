using GZR_KZB.Powers;
using HarmonyLib;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Ascension;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models.Dread;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Random;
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
        var rooms = new Harmony(Entry.ModId + ".CourtBosses");
        try
        {
            rooms.Patch(AccessTools.DeclaredMethod(typeof(RunManager), nameof(RunManager.GenerateRooms), Type.EmptyTypes),
                postfix: new HarmonyMethod(typeof(CourtChallenge), nameof(EnsureDoubleBoss)) { priority = Priority.Last });
            rooms.Patch(AccessTools.DeclaredMethod(typeof(RunManager), nameof(RunManager.SetActInternal), [typeof(int)]),
                prefix: new HarmonyMethod(typeof(CourtChallenge), nameof(BeforeAct)));
        }
        catch (Exception ex)
        {
            rooms.UnpatchAll(rooms.Id);
            Entry.Logger.Warn($"Court double boss integration unavailable: {ex.Message}");
        }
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
            var apply = AccessTools.DeclaredMethod(typeof(DreadRunModel), "ApplyCurrentDominion", Type.EmptyTypes);
            if (apply?.ReturnType == typeof(void))
                new Harmony(Entry.ModId + ".CourtDominion").Patch(apply,
                    prefix: new HarmonyMethod(typeof(CourtChallenge), nameof(ApplyBossDominion)));
        }
        catch (Exception ex) { Entry.Logger.Warn($"Court dominion guard unavailable: {ex.Message}"); }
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

    // Dread assumes every boss supplies a dominion, including on reload. Long
    // Gong has none: explicitly clear the previous one, not the other act hooks.
    private static bool ApplyBossDominion(RunState ____runState)
    {
        if (____runState is not { GameMode: GameMode.Dread, CurrentActIndex: 3,
                Act: Court { DominionBossEncounter: Parent.Encounters.LongGongEncounter boss } } ||
            boss.GetDominion() != null) return true;
        ____runState.SetDominion(null);
        return false;
    }

    // An older save may have rolled the rooms but not entered Act 3. Once
    // the player has a map, never splice a node into it or rewrite history.
    private static void BeforeAct(RunManager __instance, int __0)
    {
        if (__0 == 2) EnsureDoubleBoss(__instance);
    }

    // The game rolls the extra encounter for the LAST act, which here only
    // contains Long Gong. Respect the installed parent's choice when present.
    internal static void EnsureDoubleBoss(RunManager __instance)
    {
        if (__instance.DebugOnlyGetState() is not { CurrentActIndex: < 2, Acts: [_, _, var third, Court] } run ||
            third.Index != 2 || third.HasSecondBoss || __instance.SavedMapsToLoad?.ContainsKey(2) == true ||
            !__instance.AscensionManager.HasLevel(AscensionLevel.DoubleBoss)) return;
        var pool = third.AllBossEncounters.Where(b => b.Id != third.BossEncounter.Id)
            .DistinctBy(b => b.Id).OrderBy(b => b.Id.Entry, StringComparer.Ordinal).ToArray();
        if (pool.Length == 0) return;
        // No extra roll on UpFront, combat or reward streams, even on old runs.
        var index = new Rng(run.Rng.Seed, "GZR_KZB.Court.Act3Boss").NextInt(pool.Length);
        third.SetSecondBossEncounter(pool[index]);
        Entry.Logger.Info($"[HeavenRoute] Double boss: {third.BossEncounter.Id.Entry} + {pool[index].Id.Entry}");
    }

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
