#if COMBAT_CHECK
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Models.Events;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Multiplayer;
using MegaCrit.Sts2.Core.Multiplayer.Game.Lobby;
using MegaCrit.Sts2.Core.Nodes.Screens.CharacterSelect;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.TestSupport;
using MegaCrit.Sts2.Core.Unlocks;

namespace GZR_KZB.Core;

internal static class ActFourCheck
{
    private static void Expect(bool ok, string reason)
    {
        if (!ok) throw new InvalidOperationException("Act4: " + reason);
    }

    // Run the installed BeginRun prefixes, not the menu's animation, settings write or real embark.
    private static bool SkipUi() => false;

    internal static async Task Run(bool quickSl = false)
    {
        Expect(TestMode.IsOn && !RunManager.Instance.IsInProgress, "requires an isolated idle test process");
        var selection = ParentMod.FindType("Systems.LongGongAct4Selection")!;
        var enabled = AccessTools.Field(selection, "_enabled");
        var loaded = AccessTools.Field(selection, "_loaded");
        var previous = enabled.GetValue(null);
        var wasLoaded = loaded.GetValue(null);
        var probe = new Harmony("GZR_KZB.Test.Act4");
        var begin = AccessTools.Method(typeof(NCharacterSelectScreen), nameof(NCharacterSelectScreen.BeginRun));
        var progress = AccessTools.Method(typeof(SaveManager), nameof(SaveManager.SaveProgressFile));
        var skip = new HarmonyMethod(typeof(ActFourCheck), nameof(SkipUi)) { priority = Priority.Last };
        try
        {
            // The public option setter persists to user://; change only the disposable process's cache.
            loaded.SetValue(null, true);
            probe.Patch(begin, prefix: skip);
            probe.Patch(progress, prefix: skip);
            var unlocks = new UnlockState(SaveManager.Instance.Progress);
            var fang = ModelDb.Character<FangYuanCharacter>();
            enabled.SetValue(null, true);
            Expect(SelectActs(ModelDb.Character<Ironclad>(), unlocks, "CONTROL").Count == 3, "other character gained an act");
            if (quickSl)
            {
                await QuickRestartCheck.Run(unlocks, open => enabled.SetValue(null, open));
                return;
            }
            var route = SelectActs(fang, unlocks, "COURT-COOP");
            foreach (var mode in new[] { GameMode.Standard, GameMode.Dread })
            {
                var first = await PairedBosses(route, mode, 1);
                Expect(first == await PairedBosses(route, mode, 2), "party view changed second boss or RNG");
                GD.Print($"[CourtPair] {mode} N10 both views match, earlier save repaired before map, no extra run RNG");
            }
            foreach (var (open, ascension, seed, reload) in new[]
                     { (true, 10, "GATE1", false), (false, 10, "GATE1", false),
                       (true, 10, "GATE1", true), (true, 9, "GATE2", false) })
            {
                enabled.SetValue(null, open);
                GD.Print($"[CombatCheck] Act4: {ParentMod.Id} A{ascension} open={open} seed={seed} reload={reload}");
                var acts = SelectActs(fang, unlocks, seed);
                Expect(acts.Count == (open ? 4 : 3), $"BeginRun produced {string.Join(',', acts.Select(a => a.Id.Entry))}");
                var player = Player.CreateForNewRun<FangYuanCharacter>(unlocks, 1);
                LocalContext.NetId = player.NetId;
                var run = RunState.CreateForNewRun([player], acts.Select(a => a.ToMutable()).ToList(), [],
                    GameMode.Standard, false, ascension, seed);
                try { await PlayThirdAct(run, open, reload); }
                finally { RunManager.Instance.CleanUp(); }
            }
        }
        finally
        {
            enabled.SetValue(null, previous);
            loaded.SetValue(null, wasLoaded);
            probe.Unpatch(begin, HarmonyPatchType.Prefix, probe.Id);
            probe.Unpatch(progress, HarmonyPatchType.Prefix, probe.Id);
        }
    }

    internal static List<ActModel> SelectActs(CharacterModel character, UnlockState unlocks, string seed)
    {
        var screen = new NCharacterSelectScreen();
        var service = new NetSingleplayerGameService();
        var lobby = new StartRunLobby(GameMode.Standard, false, service, screen, 1);
        try
        {
            lobby.Players.Add(new() { id = service.NetId, character = character, unlockState = unlocks.ToSerializable() });
            AccessTools.Field(typeof(NCharacterSelectScreen), "_lobby").SetValue(screen, lobby);
            var rng = new Rng(StringHelper.GetDeterministicHashCode(seed), "act_selection");
            var acts = ActModel.GetRandomList(rng, unlocks, false).ToList();
            screen.BeginRun(seed, acts, []);
            return acts;
        }
        finally
        {
            lobby.CleanUp(disconnectSession: false);
            screen.Free();
        }
    }

    private static async Task<string> PairedBosses(List<ActModel> route, GameMode mode, ulong viewer)
    {
        var manager = RunManager.Instance;
        var run = RunState.CreateForNewRun([Player.CreateForNewRun<FangYuanCharacter>(UnlockState.all, 1),
            Player.CreateForNewRun<Ironclad>(UnlockState.all, 2)], route.Select(a => a.ToMutable()).ToList(), [],
            mode, false, 10, "COURT-COOP");
        LocalContext.NetId = viewer;
        try
        {
            manager.SetUpTest(run, new NetSingleplayerGameService(), shouldSave: false);
            LocalContext.NetId = viewer;
            manager.GenerateRooms();
            var third = run.Acts[2];
            var second = third.SecondBossEncounter;
            Expect(second != null && second.Id != third.BossEncounter.Id && !run.Acts[3].HasSecondBoss, "N10 generation");
            var streams = OpeningDeckCheck.StreamState(run);
            CourtChallenge.EnsureDoubleBoss(manager);
            Expect(third.SecondBossEncounter == second && OpeningDeckCheck.StreamState(run) == streams, "rerolled existing boss");
            // Model an old run whose room list is missing its second boss.
            third.SetSecondBossEncounter(null);
            CourtChallenge.EnsureDoubleBoss(manager);
            Expect(third.HasSecondBoss && OpeningDeckCheck.StreamState(run) == streams, "repair changed shared streams");
            third.SetSecondBossEncounter(null);
            await manager.EnterAct(2, doTransition: false);
            Expect(third.HasSecondBoss && run.Map.SecondBossMapPoint != null &&
                run.Map.BossMapPoint.Children.Contains(run.Map.SecondBossMapPoint), "repair after map generation");
            return $"{second!.Id}/{third.SecondBossEncounter!.Id}/{OpeningDeckCheck.StreamState(run)}";
        }
        finally { manager.CleanUp(); }
    }

    private static async Task PlayThirdAct(RunState run, bool open, bool reload)
    {
        var manager = RunManager.Instance;
        manager.SetUpNewSingleplayer(run, shouldSave: false);
        await FinishThirdAct(run, open, reload);
    }

    internal static async Task FinishThirdAct(RunState run, bool open, bool reload)
    {
        var manager = RunManager.Instance;
        await manager.EnterAct(2, doTransition: false);
        if (reload) run = await Reload(run);
        var second = run.Act.SecondBossEncounter;
        var needsDouble = run.AscensionLevel == 10;
        Expect((second != null) == needsDouble && (run.Map.SecondBossMapPoint != null) == needsDouble,
            $"incorrect third-act boss count: {run.Act.BossEncounter.Id}, {second?.Id}");
        if (second != null)
            Expect(second.Id != run.Act.BossEncounter.Id && run.Map.BossMapPoint.Children.Contains(run.Map.SecondBossMapPoint!),
                "duplicate or disconnected third-act bosses");
        await DefeatBoss(run, run.Map.BossMapPoint, run.Act.BossEncounter);
        if (second != null)
        {
            await manager.ProceedFromTerminalRewardsScreenAsync();
            await DefeatBoss(run, run.Map.SecondBossMapPoint!, second);
        }
        await manager.EnterNextAct();
        if (open)
        {
            Expect(run.CurrentActIndex == 3 && run.Act.GetType() == ParentMod.FindType($"Acts.{ParentMod.Id}FinalAct") &&
                   run.CurrentRoom is MapRoom && run.Act.BossEncounter is Parent.Encounters.LongGongEncounter &&
                   !run.Act.HasSecondBoss && run.Map.SecondBossMapPoint == null,
                $"expected Heavenly Court, got {run.Act.Id} / {run.CurrentRoom?.ModelId}");
        }
        else
            Expect(run.CurrentRoom is EventRoom { CanonicalEvent: TheArchitect }, "disabled option did not lead to The Architect");
        GD.Print($"[CombatCheck] Act4: A{run.AscensionLevel} open={open} bosses={(second == null ? 1 : 2)} -> " +
                 (open ? run.Act.Id.Entry : "TheArchitect"));
    }

    private static async Task<RunState> Reload(RunState run)
    {
        var manager = RunManager.Instance;
        var json = SaveManager.ToJson(manager.ToSave(null));
        var read = SaveManager.FromJson<SerializableRun>(json);
        var save = read.SaveData ?? throw new InvalidOperationException($"Act4: save unreadable: {read.Status}");
        manager.CleanUp();
        var restored = RunState.FromSerializable(save);
        LocalContext.NetId = restored.Players.Single().NetId;
        // In TestMode IncrementNumReloads changes only the snapshot. Disable subsequent disk saves before travelling.
        await manager.SetUpSavedSingleplayer(restored, save);
        AccessTools.Property(typeof(RunManager), nameof(RunManager.ShouldSave)).SetValue(manager, false);
        await manager.GenerateMap();
        await manager.LoadIntoLatestMapCoord(null);
        Expect(restored.CurrentActIndex == 2 && restored.AscensionLevel == run.AscensionLevel &&
               restored.Acts.Select(a => a.Id).SequenceEqual(run.Acts.Select(a => a.Id)) &&
               restored.Act.BossEncounter.Id == run.Act.BossEncounter.Id &&
               restored.Act.SecondBossEncounter?.Id == run.Act.SecondBossEncounter?.Id &&
               restored.Map is SavedActMap && (restored.Map.SecondBossMapPoint != null) == run.Act.HasSecondBoss &&
               restored.Acts[^1].BossEncounter.Id == run.Acts[^1].BossEncounter.Id,
            "route, boss or map changed after save/load");
        GD.Print($"[CombatCheck] Act4: reloaded {restored.Acts.Count} acts, third-act map and boss order preserved");
        return restored;
    }

    private static async Task DefeatBoss(RunState run, MapPoint point, EncounterModel boss)
    {
        await RunManager.Instance.EnterMapCoord(point.coord).WaitAsync(TimeSpan.FromSeconds(5));
        var combat = CombatManager.Instance;
        for (var i = 0; i < 100 && (!combat.IsInProgress || combat.PlayerActionsDisabled); i++) await Task.Delay(25);
        if (run.CurrentRoom is not CombatRoom room || room.Encounter.Id != boss.Id || !combat.IsInProgress || combat.PlayerActionsDisabled)
            throw new InvalidOperationException($"Act4: expected boss {boss.Id}, got {run.CurrentRoom?.ModelId}");
        // `kill all` once per form. The Test Subject's Adaptable power prevents victory until two enemy turns revive it.
        for (var form = 1; form <= 3; form++)
        {
            foreach (var enemy in room.CombatState.Enemies.ToArray()) await CreatureCmd.Kill(enemy);
            await combat.CheckWinCondition();
            if (!combat.IsInProgress || form == 3 || !room.CombatState.Enemies.Any(e => e.HasPower<AdaptablePower>())) break;
            GD.Print($"[CombatCheck] Act4: {boss.Id} form {form} down, waiting for revival");
            await CombatSmokeCheck.NextPlayerTurn(run.Players.Single(), room.CombatState);
        }
        Expect(room.IsPreFinished && !combat.IsInProgress,
            $"{boss.Id} did not finish: round={room.CombatState.RoundNumber} preFinished={room.IsPreFinished} active={combat.IsInProgress}");
        GD.Print($"[CombatCheck] Act4: defeated {boss.Id}");
    }
}
#endif
