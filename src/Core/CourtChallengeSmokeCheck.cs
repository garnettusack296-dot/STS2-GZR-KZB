#if COMBAT_CHECK
using Godot;
using GZR_KZB.Assets;
using GZR_KZB.Cards;
using GZR_KZB.Powers;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Multiplayer;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Unlocks;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Data;

namespace GZR_KZB.Core;

internal static class CourtChallengeSmokeCheck
{
    private static void Check(bool ok, string detail)
    {
        if (!ok) throw new InvalidOperationException("Court challenge: " + detail);
    }

    // NonInteractiveMode makes Cmd.Wait synchronous. The parent's pre-combat
    // dialogue otherwise loops forever waiting for combat to start. Skip only
    // that cosmetic coroutine in this isolated build, never a combat callback.
    private static bool SkipIntro(ref Task __result) { __result = Task.CompletedTask; return false; }

    internal static async Task Run(Player player, CombatState combat, RunState run, string filter)
    {
        var intro = AccessTools.DeclaredMethod(typeof(Parent.Monsters.LongGong), "PlayIntroAfterCombatStarts");
        var probe = new Harmony(Entry.ModId + ".Test.CourtIntro");
        probe.Patch(intro, prefix: new HarmonyMethod(typeof(CourtChallengeSmokeCheck), nameof(SkipIntro)));
        try
        {
            if (filter == "qiduke") await QiDukeCheck.Run(player, run);
            else if (filter == "duke")
            {
                await CheckRules(player, run);
                await StealLifeCheck.Duke(player, run);
                RunManager.Instance.CleanUp();
                var host = await TwoPlayers(1);
                var guest = await TwoPlayers(2);
                Check(host == guest, "different Long Gong phase state by local player");
                GD.Print("[DukeParty] both local viewpoints: remote packet rebuild, start, first move and phase change match in full combat checksums and RNG (offline)");
            }
            else await CourtPartySmokeCheck.Run(player, combat, run, filter);
            if (filter == "party") await DominionCourtCheck.Run();
        }
        finally { probe.Unpatch(intro, HarmonyPatchType.Prefix, probe.Id); }
    }

    // Isolate viewer-dependent game logic. These are sequential deterministic
    // simulations on one machine, not Steam clients or a transport test.
    private static async Task<string> TwoPlayers(ulong viewer)
    {
        var party = new[] { Player.CreateForNewRun<FangYuanCharacter>(UnlockState.all, 1),
            Player.CreateForNewRun<FangYuanCharacter>(UnlockState.all, 2) };
        var acts = ActModel.GetRandomList(new Rng(312UL), UnlockState.all, false)
            .Take(3).Select(a => a.ToMutable()).ToList();
#if MY_GUZHENREN
        acts.Add(ModelDb.Act<Parent.Acts.MyGuZhenRenFinalAct>().ToMutable());
#else
        acts.Add(ModelDb.Act<Parent.Acts.GuZhenRenFinalAct>().ToMutable());
#endif
        var run = RunState.CreateForNewRun(party, acts, [], GameMode.Standard, false, 0, "COURT-PAIR");
        LocalContext.NetId = viewer;
        RunManager.Instance.SetUpTest(run, new NetSingleplayerGameService(), shouldSave: false);
        try
        {
            LocalContext.NetId = viewer;
            RunManager.Instance.GenerateRooms();
            await RunManager.Instance.EnterAct(3, doTransition: false);
            PartyWireCheck.RebuildRemote(run, viewer);
            var combat = await CombatSmokeCheck.EnterEncounter<Parent.Encounters.LongGongEncounter>(run);
            var boss = combat.Enemies.Single(c => c.Monster is Parent.Monsters.LongGong);
            Check(combat.Players.Count == 2 && !boss.HasPower<CourtWardPower>() && !boss.HasPower<FateClockPower>(), "party difficulty");
            var start = PartyWireCheck.Snapshot(run);
            await CombatSmokeCheck.NextPlayerTurn(party[0], combat);
            var first = PartyWireCheck.Snapshot(run);
            PartyWireCheck.CheckRejoin(run);
            await CheckConfusion(combat, party[1], boss, run);
            await CreatureCmd.Kill(combat.Enemies.Single(c => c != boss), true);
            await CreatureCmd.Kill(boss);
            await CombatSmokeCheck.NextPlayerTurn(party[0], combat);
            Check(boss.Monster is Parent.Monsters.LongGong { IsInSecondPhase: true } && boss.IsAlive, "party transition");
            var state = $"{start}/{first}/{PartyWireCheck.Snapshot(run)}";
            await CreatureCmd.Kill(boss);
            await CombatManager.Instance.CheckWinCondition();
            return state;
        }
        finally { RunManager.Instance.CleanUp(); }
    }

    private static async Task CheckConfusion(CombatState combat, Player owner, Creature boss, RunState run)
    {
        // Begin with the real Yi Luan from the opening attack, whether it was drawn or not.
        var state = owner.PlayerCombatState!;
        var status = state.AllCards.OfType<YiLuan>().First();
        if (status.Pile != state.Hand) await CardPileCmd.Add(status, PileType.Hand, skipVisuals: true);
        var attack = combat.CreateCard<Shazhao.HuiXuanLongYa>(owner);
        await CardPileCmd.Add(attack, PileType.Hand, skipVisuals: true);
        var action = new PlayCardAction(attack, boss);
        var rng = run.Rng.CombatCardSelection;
        var before = rng.ToSerializable().counter;
        int hp = owner.Creature.CurrentHp;
        await CardPileCmd.Add(attack, PileType.Discard, skipVisuals: true);
        bool blocked = YiLuan.TryBlockManualPlay(action, out var resolution);
        await resolution;
        Check(!blocked && rng.ToSerializable().counter == before && owner.Creature.CurrentHp == hp,
            $"discarded queued attack triggered Yi Luan: RNG {before}->{rng.ToSerializable().counter}, HP {hp}->{owner.Creature.CurrentHp}");
        await CardPileCmd.Add(attack, PileType.Hand, skipVisuals: true);
        Check(attack.CanPlayTargeting(boss), "missing control attack");
        var noTarget = new PlayCardAction(attack, null);
        blocked = YiLuan.TryBlockManualPlay(noTarget, out resolution);
        await resolution;
        Check(!blocked && rng.ToSerializable().counter == before && owner.Creature.CurrentHp == hp,
            "missing target triggered Yi Luan");
        int energy = state.Energy;
        await PlayerCmd.LoseEnergy(energy, owner);
        blocked = YiLuan.TryBlockManualPlay(action, out resolution);
        await resolution;
        Check(!blocked && rng.ToSerializable().counter == before && owner.Creature.CurrentHp == hp,
            "unaffordable queued attack triggered Yi Luan");
        await PlayerCmd.GainEnergy(energy, owner);
        blocked = YiLuan.TryBlockManualPlay(action, out resolution);
        await resolution;
        Check(rng.ToSerializable().counter == before + 1 && owner.Creature.CurrentHp == hp - (blocked ? 6 : 0),
            "legal attack should still roll Yi Luan exactly once");
        GD.Print($"[DukeConfusion] discarded/no target/unaffordable 0 rolls, valid 1 roll, blocked={blocked}");
    }

    private static void CheckPortrait(MonsterModel dragon, RunState run)
    {
        Check(MegaCrit.Sts2.Core.TestSupport.TestMode.IsOn && !RunManager.Instance.ShouldSave, "isolated portrait check only");
        var toggle = STS2RitsuLib.Settings.ModSettingsRegistry.GetPages().Where(p => p.ModId == Entry.ModId)
            .SelectMany(p => p.Sections).Single(s => s.Id == "heavenly_court").Entries
            .OfType<STS2RitsuLib.Settings.ToggleModSettingsEntryDefinition>().Single(e => e.Id == "use_custom_duke_portrait");
        var binding = toggle.Binding;
        var saved = binding.Read();
        Check(new GzrKzbSettings().UseCustomDukePortrait && saved && toggle.Label.Resolve().Contains("龙公立绘"),
            "portrait default or setting label");
        var before = PartyWireCheck.Snapshot(run);
        var view = dragon.CreateVisuals();
        var original = ResourceLoader.Load<PackedScene>($"res://{ParentMod.Id}/scenes/monsters/long_gong.tscn").Instantiate();
        try
        {
            var sprite = view.GetNode<Sprite2D>("Visuals");
            var stock = original.GetNode<Sprite2D>("Visuals");
            var expected = ResourceLoader.Load<Texture2D>(DukePortrait.Art);
            Check(expected != null && sprite.Texture == expected && stock.Texture != expected &&
                sprite.Texture.GetSize() == new Vector2(1752, 1019) && stock.Texture.GetSize() == new Vector2(1340, 1019),
                "Long Gong texture missing or shared scene overwritten");
            var bounds = view.GetNode<Control>("Bounds").GetRect();
            Check(sprite.Transform == stock.Transform && sprite.Centered == stock.Centered &&
                bounds == original.GetNode<Control>("Bounds").GetRect(), "Long Gong placement");
            Vector2 Point(float x, float y) => sprite.Transform * (sprite.GetRect().Position + new Vector2(x, y));
            var chest = Point(980, 300);
            Check(Math.Abs(chest.X - bounds.GetCenter().X) < 8 && bounds.HasPoint(Point(977, 190)) &&
                bounds.HasPoint(Point(615, 255)) && bounds.HasPoint(Point(1350, 255)) && bounds.HasPoint(Point(1000, 977)) &&
                Point(918, 68).Y > view.GetNode<Marker2D>("IntentPos").Position.Y, "painted head, claws or feet off target");
            foreach (var marker in new[] { "IntentPos", "CenterPos", "TalkPos" })
                Check(view.GetNode<Marker2D>(marker).Position == original.GetNode<Marker2D>(marker).Position, marker);
            view.Visible = false;
            ((SceneTree)Engine.GetMainLoop()).Root.AddChild(view);
            var paintedOffset = sprite.Offset;
            Check(paintedOffset != stock.Offset, "missing custom offset");
            foreach (var custom in new[] { false, true, true, false })
            {
                binding.Write(custom);
                var image = custom ? expected : stock.Texture;
                var offset = custom ? paintedOffset : stock.Offset;
                Check(binding.Read() == custom && sprite.Texture == image && sprite.Offset == offset &&
                    sprite.Transform == stock.Transform && view.GetNode<Control>("Bounds").GetRect() == bounds,
                    $"live portrait or cumulative displacement: {custom}");
                var next = dragon.CreateVisuals();
                try
                {
                    var nextSprite = next.GetNode<Sprite2D>("Visuals");
                    Check(nextSprite.Texture == image && nextSprite.Offset == offset, $"new portrait: {custom}");
                }
                finally { next.Free(); }
            }
            Check(PartyWireCheck.Snapshot(run) == before && ModSettingsPage.CourtDifficulty() == "normal",
                "portrait changed combat, RNG or difficulty");
            // Save via the registered switch, change only memory, then read the
            // persisted value back in this disposable offline test account.
            var store = ModDataStore.For(Entry.ModId);
            var entry = AccessTools.GetDeclaredMethods(typeof(ModDataStore))
                .Single(m => m.Name == "GetEntry" && !m.IsGenericMethod &&
                    m.GetParameters() is [{ ParameterType: var type }] && type == typeof(string))
                .Invoke(store, ["settings"])!;
            binding.Save();
            binding.Write(true);
            AccessTools.DeclaredMethod(entry.GetType(), "Load").Invoke(entry, null);
            Check(!binding.Read(), "disabled portrait did not survive settings reload");
            GD.Print($"[DukeSwitch] {ParentMod.Id} {toggle.Label.Resolve()}: live + new off/on/on/off, persisted off, unchanged combat and RNG");
            var card = ResourceLoader.Load<Texture2D>(ModAssetPaths.CardArt("SanQiGuiLai"));
            Check(card != null && card.GetWidth() == 600 && card.GetHeight() == 844, "San Qi Gui Lai artwork");
            GD.Print($"[DukePortrait] {ParentMod.Id}: {expected!.GetSize()} pos={sprite.Position} scale={sprite.Scale} chest={chest}, " +
                $"bounds and anchors unchanged; stock scene intact; card={card!.GetSize()}");
        }
        finally
        {
            original.Free();
            view.Free();
            binding.Write(saved);
            binding.Save();
        }
    }

    private static async Task CheckRules(Player player, RunState run)
    {
        var settings = ModDataStore.For(Entry.ModId).Get<GzrKzbSettings>("settings");
        var previous = settings.CourtDifficulty;
        Check(new GzrKzbSettings().CourtDifficulty == "normal" && CourtChallenge.Resolve("bad", NetGameType.Singleplayer, 1) == 0,
            "default/unknown tier changed the run");
        foreach (var mode in new[] { NetGameType.Host, NetGameType.Client, NetGameType.Replay })
            Check(CourtChallenge.Resolve("fate", mode, 1) == 0, $"applied a local setting to {mode}");
        Check(CourtChallenge.Resolve("fate", NetGameType.Singleplayer, 2) == 0, "non-solo challenge");
        var context = new ThrowingPlayerChoiceContext();
        var body = player.Creature;
        try
        {
            foreach (var (id, tier) in new[] { ("normal", 0), ("guard", 2), ("fate", 3) })
            {
                settings.CourtDifficulty = id;
                var combat = await CombatSmokeCheck.EnterEncounter<Parent.Encounters.LongGongEncounter>(run);
                var boss = combat.Enemies.Single(e => e.Monster is Parent.Monsters.LongGong);
                var wall = combat.Enemies.Single(e => e != boss);
                var ward = boss.GetPower<CourtWardPower>();
                var clock = boss.GetPower<FateClockPower>();
                var dragon = (Parent.Monsters.LongGong)boss.Monster!;
                if (tier == 0)
                {
                    CheckPortrait(dragon, run);
                    settings = ModDataStore.For(Entry.ModId).Get<GzrKzbSettings>("settings");
                }
                int Strength() => boss.GetPower<StrengthPower>()?.Amount ?? 0;
                GD.Print($"[CombatCheck] Duke {id}: hp={boss.CurrentHp} guard={ward?.DisplayAmount} clock={clock?.Amount}");
                Check(boss.MaxHp == 800 && (ward?.DisplayAmount ?? 0) == tier && (clock?.Amount ?? 0) == (tier == 3 ? 3 : 0), "incorrect tier " + id);
                Check(!wall.HasPower<CourtWardPower>() && !wall.HasPower<FateClockPower>(), "companion affected");
                // Isolate the boss from the parent's damage-redirection wall for numeric checks.
                await CreatureCmd.Kill(wall, true);
                var start = boss.CurrentHp;
                await CreatureCmd.Damage(context, boss, 200, ValueProp.Move, body);
                var loss = start - boss.CurrentHp;
                GD.Print($"[CombatCheck] Duke {id}: 200 against native 9 seals -> {loss}");
                Check(loss == (tier switch { 0 => 20, 2 => 13, _ => 10 }), "actual mitigation changed: " + loss);
                if (tier == 0) continue;
                settings.CourtDifficulty = "normal"; // Settings are sampled once at entry.
                Check(ward!.ModifyDamageMultiplicative(boss, 100m, ValueProp.Unblockable, body, null, null) == 1m,
                    "changed an unblockable payment");
                async Task Play(bool automatic)
                {
                    var card = combat.CreateCard<DanShiGu>(player);
                    await CardPileCmd.Add(card, PileType.Hand, skipVisuals: true);
                    await card.OnPlayWrapper(context, null, automatic, default, skipCardPileVisuals: true);
                }
                await Play(true);
                Check(ward.DisplayAmount == tier, "automatic play advanced ward");
                await CreatureCmd.GainBlock(body, 120, ValueProp.Unpowered, null);
                var initial = Strength();
                await CombatSmokeCheck.NextPlayerTurn(player, combat);
                Check(Strength() == initial + 4 + tier && ward.DisplayAmount == tier, $"idle pressure {Strength() - initial}");
                if (clock != null)
                {
                    Check(clock.Amount == 2, "wrong countdown on turn two");
                    await CreatureCmd.GainBlock(body, 120, ValueProp.Unpowered, null);
                    await CombatSmokeCheck.NextPlayerTurn(player, combat);
                    Check(clock.Amount == 1, "missing warning turn");
                    await CreatureCmd.GainBlock(body, 60, ValueProp.Unpowered, null);
                    var block = body.Block;
                    await clock.AfterSideTurnEnd(context, CombatSide.Player, [body]);
                    Check(block - body.Block == 24 && clock.Amount == 3, $"unbroken pulse cost {block - body.Block}");
                    clock.SetAmount(1); // same turn, compare with the ward broken and identical target
                }
                for (int i = 1; i <= tier; i++)
                {
                    await Play(false);
                    Check(ward.DisplayAmount == tier - i, $"manual play {i} did not advance");
                }
                var beforeBurst = boss.CurrentHp;
                await CreatureCmd.Damage(context, boss, 200, ValueProp.Move, body);
                var burst = beforeBurst - boss.CurrentHp;
                Check(burst == (tier == 3 ? 60 : 40), $"burst against 8 seals: {burst}");
                var strength = Strength();
                if (clock != null)
                {
                    var block = body.Block;
                    await clock.AfterSideTurnEnd(context, CombatSide.Player, [body]);
                    Check(block - body.Block == 12, "broken pulse was not halved and blockable");
                }
                await CreatureCmd.GainBlock(body, 120, ValueProp.Unpowered, null);
                await CombatSmokeCheck.NextPlayerTurn(player, combat);
                Check(ward.DisplayAmount == tier && Strength() == strength + 4, "broken ward grew or did not reset");
                GD.Print($"[CombatCheck] Duke {id}: manual break, automatic exclusion, reset, next attack growth and burst={burst} passed");
                if (clock == null) continue;
                // Exercise the real death prevention and native phase-change move.
                await CreatureCmd.Kill(boss);
                Check(!dragon.IsInSecondPhase && boss.IsAlive && !dragon.ShouldAllowHitting(boss), "transition not pending");
                await CombatSmokeCheck.NextPlayerTurn(player, combat);
                Check(dragon.IsInSecondPhase && boss.GetPower<FateClockPower>()?.Amount == 2 &&
                    boss.GetPower<CourtWardPower>()?.DisplayAmount == 3, "phase two did not give a fresh window");
                await CreatureCmd.Kill(boss);
                await CombatManager.Instance.CheckWinCondition();
                Check(!CombatManager.Instance.IsInProgress, "challenge prevented victory");
                GD.Print("[CombatCheck] Duke phase two, two-turn clock and original victory passed");
            }
        }
        finally { settings.CourtDifficulty = previous; }
    }
}
#endif
