#if COMBAT_CHECK
using Godot;
using GZR_KZB.Cards;
using GZR_KZB.Powers;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Acts;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Multiplayer;
using MegaCrit.Sts2.Core.Multiplayer.Game;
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
                GD.Print("[DukeParty] both local viewpoints: two players, phase change, HP and RNG agree (offline)");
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
        var run = RunState.CreateForTest(party, [ModelDb.Act<Overgrowth>()], seed: "COURT-PAIR");
        LocalContext.NetId = viewer;
        RunManager.Instance.SetUpTest(run, new NetSingleplayerGameService(), shouldSave: false);
        try
        {
            LocalContext.NetId = viewer;
            var combat = await CombatSmokeCheck.EnterEncounter<Parent.Encounters.LongGongEncounter>(run);
            var boss = combat.Enemies.Single(c => c.Monster is Parent.Monsters.LongGong);
            Check(combat.Players.Count == 2 && !boss.HasPower<CourtWardPower>() && !boss.HasPower<FateClockPower>(), "party difficulty");
            await CreatureCmd.Kill(combat.Enemies.Single(c => c != boss), true);
            await CreatureCmd.Kill(boss);
            await CombatSmokeCheck.NextPlayerTurn(party[0], combat);
            Check(boss.Monster is Parent.Monsters.LongGong { IsInSecondPhase: true } && boss.IsAlive, "party transition");
            var state = $"{boss.CurrentHp}:{party[0].Creature.CurrentHp}:{party[1].Creature.CurrentHp}:{OpeningDeckCheck.StreamState(run)}";
            await CreatureCmd.Kill(boss);
            await CombatManager.Instance.CheckWinCondition();
            return state;
        }
        finally { RunManager.Instance.CleanUp(); }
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
