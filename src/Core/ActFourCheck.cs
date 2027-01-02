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
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Models.Events;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Multiplayer;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Multiplayer.Game.Lobby;
using MegaCrit.Sts2.Core.Nodes.Screens.CharacterSelect;
using MegaCrit.Sts2.Core.Nodes.Screens.Dread;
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
            var dread = DreadSelection(selection, unlocks);
            foreach (var mode in new[] { GameMode.Standard, GameMode.Dread })
            {
                var route = mode == GameMode.Dread ? dread : SelectActs(fang, unlocks, "COURT-COOP");
                var first = await PairedBosses(route, mode, 1);
                Expect(first == await PairedBosses(route, mode, 2), "party view changed second boss or RNG");
                GD.Print($"[CourtPair] {mode} N10 both views match, earlier save repaired before map, no extra run RNG");
            }
            foreach (var (mode, open, ascension, seed, reload) in new[]
                     { (GameMode.Dread, true, 10, "COURT-COOP", false),
                       (GameMode.Standard, true, 10, "GATE1", false), (GameMode.Standard, false, 10, "GATE1", false),
                       (GameMode.Standard, true, 10, "GATE1", true), (GameMode.Standard, true, 9, "GATE2", false) })
            {
                enabled.SetValue(null, open);
                GD.Print($"[CombatCheck] Act4: {ParentMod.Id} A{ascension} open={open} seed={seed} reload={reload} mode={mode}");
                var acts = mode == GameMode.Dread ? dread : SelectActs(fang, unlocks, seed);
                Expect(acts.Count == (open ? 4 : 3), $"BeginRun produced {string.Join(',', acts.Select(a => a.Id.Entry))}");
                var player = Player.CreateForNewRun<FangYuanCharacter>(unlocks, 1);
                LocalContext.NetId = player.NetId;
                var run = RunState.CreateForNewRun([player], acts.Select(a => a.ToMutable()).ToList(), [],
                    mode, false, ascension, seed);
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

    // The real host's NetId getter requires a live connection, even when only
    // constructing the lobby's input synchronizer. Keep the real message bus.
    private sealed class Host() : NetHostGameService(new NetSingleplayerGameService().LocalVersion), INetGameService
    {
        ulong INetGameService.NetId => 1;
    }

    private sealed class Client() : NetReplayGameService(2), INetGameService
    {
        NetGameType INetGameService.Type => NetGameType.Client;
    }

    // Only suppress the surrounding menu, disk writes and actual embark. Run the
    // installed screen hooks, the parent's real toggle and its lobby receiver.
    private static List<ActModel> DreadSelection(Type selection, UnlockState unlocks)
    {
        var probe = new Harmony("GZR_KZB.Test.DreadSelection");
        var skip = new HarmonyMethod(typeof(ActFourCheck), nameof(SkipUi)) { priority = Priority.Last };
        var network = AccessTools.Field(selection, "_networkEnabled");
        var previous = network.GetValue(null);
        try
        {
            probe.Patch(AccessTools.DeclaredMethod(selection, "Save"), prefix: skip);
            foreach (var name in new[] { nameof(NDreadScreen._Ready), nameof(NDreadScreen.InitializeSingleplayer),
                nameof(NDreadScreen.InitializeMultiplayerAsHost), nameof(NDreadScreen.InitializeMultiplayerAsClient),
                nameof(NDreadScreen.PlayerChanged), nameof(NDreadScreen.RemotePlayerDisconnected),
                nameof(NDreadScreen.BeginRun), nameof(NDreadScreen.OnSubmenuClosed) })
                probe.Patch(AccessTools.DeclaredMethod(typeof(NDreadScreen), name), prefix: skip);

            var route = Exercise(new NetSingleplayerGameService());
            Expect(Exercise(new Host()).SequenceEqual(route) &&
                   Exercise(new Client()).SequenceEqual(route), "Dread lobby routes diverged");
            GD.Print("[DreadCourt] solo toggle, non-Fang, mixed host/client, host settings and disconnect passed");
            return route;
        }
        finally
        {
            probe.UnpatchAll(probe.Id);
            network.SetValue(null, previous);
        }

        List<ActModel> Exercise(INetGameService service)
        {
            var screen = new NDreadScreen { Size = new Vector2(1920, 1080), ProcessMode = Node.ProcessModeEnum.Disabled };
            var lobby = new StartRunLobby(GameMode.Dread, false, service, screen, 2);
            var solo = service.Type == NetGameType.Singleplayer;
            var client = service.Type == NetGameType.Client;
            const string seed = "COURT-COOP";
            var acts = ActModel.GetRandomList(new Rng(StringHelper.GetDeterministicHashCode(seed), "act_selection"), unlocks, false).ToList();
            var original = acts.ToArray();
            void Embark(bool open)
            {
                screen.BeginRun(seed, acts, []);
                Expect(acts.Take(3).SequenceEqual(original) && acts.Count == (open ? 4 : 3) &&
                       (!open || acts[3].GetType() == ParentMod.FindType($"Acts.{ParentMod.Id}FinalAct")),
                    $"Dread {service.Type} open={open} wrong route");
            }
            try
            {
                ((SceneTree)Engine.GetMainLoop()).Root.AddChild(screen);
                AccessTools.Field(typeof(NDreadScreen), "_lobby").SetValue(screen, lobby);
                lobby.Players.Add(new() { id = solo ? service.NetId : 1, character = ModelDb.Character<Ironclad>() });
                if (solo) screen.InitializeSingleplayer();
                else if (client) screen.InitializeMultiplayerAsClient(service, default);
                else screen.InitializeMultiplayerAsHost(service, 2);
                var panel = screen.GetNodeOrNull<Control>(ParentMod.Id + "LongGongAct4Option");
                Expect(panel != null && !panel.Visible, $"Dread {service.Type} panel missing or shown for Ironclad");
                Embark(false);
                if (solo) lobby.SetLocalCharacter(ModelDb.Character<FangYuanCharacter>());
                else
                {
                    lobby.Players.Add(new() { id = 2, character = ModelDb.Character<FangYuanCharacter>() });
                    screen.PlayerChanged(lobby.Players[1]);
                }
                var toggle = panel!.FindChildren("*", "Button", true, false).OfType<Button>().Single();
                Expect(toggle.IsVisibleInTree() && toggle.Disabled == client && toggle.ButtonPressed, $"Dread {service.Type} toggle");
                Embark(true);
                if (solo)
                {
                    toggle.ButtonPressed = false;
                    Embark(false);
                    toggle.ButtonPressed = true;
                    Embark(true);
                    lobby.SetLocalCharacter(ModelDb.Character<Ironclad>());
                }
                else
                {
                    if (client)
                    {
                        var binding = panel.GetNode<Node>("LobbyBinding");
                        var receive = AccessTools.DeclaredMethod(binding.GetType(), "HandleState");
                        var state = Activator.CreateInstance(receive.GetParameters()[0].ParameterType)!;
                        foreach (bool open in new[] { false, true })
                        {
                            AccessTools.Field(state.GetType(), "Enabled").SetValue(state, open);
                            receive.Invoke(binding, [state, 1UL]);
                            Expect(toggle.ButtonPressed == open && toggle.Disabled, "host state not applied");
                            Embark(open);
                        }
                    }
                    var departed = lobby.Players[1];
                    lobby.Players.RemoveAt(1);
                    screen.RemotePlayerDisconnected(departed);
                }
                Expect(!panel.Visible, "Dread panel remained without Fang");
                screen.OnSubmenuClosed();
                return acts;
            }
            finally
            {
                screen.Free();
                lobby.CleanUp(disconnectSession: false);
            }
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
        if (run.GameMode == GameMode.Dread)
            Expect(run.Dominion != null, "Dread third act lost its dominion");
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
        int banes = run.Players.Single().Deck.Cards.OfType<AscendersBane>().Count();
        await manager.EnterNextAct();
        if (open)
        {
            Expect(run.CurrentActIndex == 3 && run.Act.GetType() == ParentMod.FindType($"Acts.{ParentMod.Id}FinalAct") &&
                   run.CurrentRoom is MapRoom && run.Act.BossEncounter is Parent.Encounters.LongGongEncounter &&
                   !run.Act.HasSecondBoss && run.Map.SecondBossMapPoint == null,
                $"expected Heavenly Court, got {run.Act.Id} / {run.CurrentRoom?.ModelId}");
            if (run.GameMode == GameMode.Dread)
                Expect(run.Dominion?.Id == run.Act.DominionBossEncounter.GetDominion()?.Id &&
                       run.Players.Single().Deck.Cards.OfType<AscendersBane>().Count() == banes + 1,
                    "Dread fourth-act dominion or curse mismatch");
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
