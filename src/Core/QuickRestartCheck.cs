#if COMBAT_CHECK
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.TestSupport;
using MegaCrit.Sts2.Core.Unlocks;

namespace GZR_KZB.Core;

// Optional, offline-only integration fixture. Invoke the actual Workshop runtime
// (not a home-grown reimplementation of its list builder). Keep setup, room
// generation and game transitions real; substitute only presentation and disk I/O.
internal static class QuickRestartCheck
{
    private static string? _snapshot;
    private static string? _submitted;
    private static void NoSave(ref bool shouldSave, IReadOnlyList<ActModel> acts)
    {
        shouldSave = false;
        _submitted = string.Join(',', acts.Select(a => a.Id.Entry));
    }
    private static bool SkipPresentation(ref Task __result) { __result = Task.CompletedTask; return false; }
    private static bool LoadSnapshot(ref ReadSaveResult<SerializableRun> __result)
    {
        __result = SaveManager.FromJson<SerializableRun>(_snapshot ?? throw new InvalidOperationException("No test snapshot"));
        return false;
    }

    private static string Route(RunState state) => string.Join(',', state.Acts.Select(a => a.Id.Entry));

    private static void CheckScope(RunState source, UnlockState unlocks)
    {
        const NetGameType solo = NetGameType.Singleplayer;
        var rolled = source.Acts.Take(3).ToList();
        RunState Fixture(Player player, bool custom) => RunState.CreateForTest([player],
            source.Acts.Select(a => a.CanonicalInstance).Cast<ActModel>().ToList(), isCustomGame:custom, seed:"GATE-CONTROL");
        var custom = Fixture(Player.CreateForNewRun<FangYuanCharacter>(unlocks,1), true);
        var warrior = Fixture(Player.CreateForNewRun<Ironclad>(unlocks,1), false);
        if (!QuickRestartCourt.ShouldCarry(source,solo,rolled) ||
            QuickRestartCourt.ShouldCarry(source,solo,source.Acts) ||
            QuickRestartCourt.ShouldCarry(source,solo,[.. rolled,rolled[0]]) ||
            QuickRestartCourt.ShouldCarry(source,solo,[rolled[0],rolled[1],source.Acts[3]]) ||
            QuickRestartCourt.ShouldCarry(custom,solo,rolled) || QuickRestartCourt.ShouldCarry(warrior,solo,rolled) ||
            new[] { NetGameType.Host, NetGameType.Client, NetGameType.Replay }.Any(mode => QuickRestartCourt.ShouldCarry(source,mode,rolled)))
            throw new InvalidOperationException("QuickSL scope, duplicate or other mod final act");
        GD.Print("[CombatCheck] QuickSL guard: custom, warrior, existing or foreign act, host, client and replay untouched");
    }

    private static async Task EnterLongGong(RunManager manager)
    {
        var court = manager.DebugOnlyGetState()!;
        await manager.EnterMapCoord(court.Map.BossMapPoint.coord).WaitAsync(TimeSpan.FromSeconds(5));
        var combat = CombatManager.Instance;
        for (var i = 0; i < 100 && (!combat.IsInProgress || combat.PlayerActionsDisabled); i++) await Task.Delay(25);
        if (court.CurrentRoom is not CombatRoom { Encounter: Parent.Encounters.LongGongEncounter } room ||
            !combat.IsInProgress || combat.PlayerActionsDisabled ||
            room.CombatState.Enemies.Count(e => e.Monster is Parent.Monsters.LongGong && e.IsAlive) != 1)
            throw new InvalidOperationException("QuickSL: Court exists but Long Gong did not start");
        GD.Print("[CombatCheck] QuickSL reached live Long Gong encounter; player actions enabled");
    }

    internal static async Task Run(UnlockState unlocks, Action<bool> setOpen)
    {
        var manager = RunManager.Instance;
        if (!TestMode.IsOn || manager.IsInProgress || DisplayServer.GetName() != "headless")
            throw new InvalidOperationException("QuickSL test requires an isolated idle game");
        var runtime = AppDomain.CurrentDomain.GetAssemblies().Single(a => a.GetName().Name == "QuickSlAndRerollStart.Runtime");
        var service = runtime.GetType("QuickSlAndRerollStart.QuickRestartService", throwOnError:true)!;
        var enabled = AccessTools.DeclaredMethod(ParentMod.FindType("Systems.LongGongAct4Selection"),
            "GetEffectiveEnabled", [typeof(bool)]).CreateDelegate<Func<bool,bool>>();
        var restart = AccessTools.DeclaredMethod(service,"RestartCurrentRunAsync",[typeof(RunManager),typeof(bool)])
            .CreateDelegate<Func<RunManager,bool,Task>>();
        var quickLoad = AccessTools.DeclaredMethod(service,"QuickLoadAsync",[typeof(RunManager)])
            .CreateDelegate<Func<RunManager,Task>>();
        var probe = new Harmony("GZR_KZB.Test.QuickRestart");
        void Patch(Type type, string method, string replacement = nameof(SkipPresentation)) => probe.Patch(
            AccessTools.DeclaredMethod(type,method) ?? throw new MissingMethodException(type.Name,method),
            prefix:new HarmonyMethod(typeof(QuickRestartCheck), replacement));
        try
        {
            Patch(typeof(NTransition),nameof(NTransition.FadeOut));
            Patch(typeof(NTransition),nameof(NTransition.FadeIn));
            Patch(typeof(NGame),"StartRun");
            Patch(typeof(NGame),nameof(NGame.LoadRun));
            Patch(typeof(NGame),nameof(NGame.StartNewSingleplayerRun),nameof(NoSave));
            Patch(typeof(SaveManager),nameof(SaveManager.LoadRunSave),nameof(LoadSnapshot));
            Patch(typeof(SaveManager),nameof(SaveManager.SaveRun));
            // Only the opening dialogue waits on a visual scene; run the real encounter.
            Patch(typeof(Parent.Monsters.LongGong),"PlayIntroAfterCombatStarts");
            foreach (var (open, same, a) in new[] { (true,false,10), (true,true,10), (false,false,10), (false,true,10), (true,false,9) })
            {
                setOpen(open);
                const string seed = "GATE-RESTART";
                var acts = ActFourCheck.SelectActs(ModelDb.Character<FangYuanCharacter>(),unlocks,seed);
                var player = Player.CreateForNewRun<FangYuanCharacter>(unlocks,1);
                LocalContext.NetId = player.NetId;
                var initial = RunState.CreateForNewRun([player], acts.Select(act => act.ToMutable()).ToList(), [], GameMode.Standard, false, a, seed);
                manager.SetUpNewSingleplayer(initial,false);
                await manager.EnterAct(0,doTransition:false);
                var original = Route(initial);
                if (initial.Acts.Count != (open ? 4 : 3)) throw new InvalidOperationException("wrong starting route: " + original);
                _snapshot = SaveManager.ToJson(manager.ToSave(null));
                await quickLoad(manager).WaitAsync(TimeSpan.FromSeconds(5));
                var loaded = manager.DebugOnlyGetState()!;
                if (loaded == initial || original != Route(loaded)) throw new InvalidOperationException("QuickLoad changed itinerary");
                if (open && !same && a == 10) CheckScope(loaded,unlocks);
                _submitted = null;
                var before = enabled(false);
                await restart(manager,same).WaitAsync(TimeSpan.FromSeconds(5));
                var fresh = manager.DebugOnlyGetState()!;
                GD.Print($"[CombatCheck] QuickSL effective={before}->{enabled(false)}, submitted={_submitted}");
                if (enabled(false) != open || before != open || Route(fresh) != _submitted)
                    throw new InvalidOperationException("selection changed or route replaced during initialization");
                GD.Print($"[CombatCheck] QuickSL {ParentMod.Id} A{a} open={open} same={same} initial=quickload={original} restart={Route(fresh)}");
                if (fresh == loaded || fresh is not { GameMode: GameMode.Standard, IsCustomGame: false, Players: [{ Character: FangYuanCharacter }] } ||
                    manager.ShouldSave || fresh.AscensionLevel != a ||
                    (fresh.Rng.StringSeed == seed) != same) throw new InvalidOperationException("restart did not create expected new game");
                var rng = new Rng(StringHelper.GetDeterministicHashCode(fresh.Rng.StringSeed),"act_selection");
                var expected = ActModel.GetRandomList(rng,SaveManager.Instance.GenerateUnlockStateFromProgress(),false);
                if (!fresh.Acts.Take(3).Select(act => act.Id).SequenceEqual(expected.Select(act => act.Id)) ||
                    fresh.Acts.Any(act => loaded.Acts.Any(old => ReferenceEquals(act,old))))
                    throw new InvalidOperationException("restart altered the rolled acts or reused a previous act instance");
                // Follow the actual route, even when wrong, so a failure reports
                // the architectural ending, not just a missing element in a list.
                var hasCourt = fresh.Acts.Last() is { } last && last.GetType() == ParentMod.FindType($"Acts.{ParentMod.Id}FinalAct");
                await ActFourCheck.FinishThirdAct(fresh,hasCourt,reload:true);
                if (open != hasCourt || fresh.Acts.Count != (open ? 4 : 3))
                    throw new InvalidOperationException($"QuickSL: requested Court={open}, actual={(hasCourt ? "LongGong" : "TheArchitect")}");
                if (open) await EnterLongGong(manager);
                manager.CleanUp();
            }
        }
        finally
        {
            if (manager.IsInProgress) manager.CleanUp();
            _snapshot = null;
            probe.UnpatchAll(probe.Id);
        }
    }

}
#endif
