#if COMBAT_CHECK
using Godot;
using GZR_KZB.Powers;
using GZR_KZB.Shazhao;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Acts;
using MegaCrit.Sts2.Core.Models.Encounters.Mocks;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.MonsterMoves.MonsterMoveStateMachine;
using MegaCrit.Sts2.Core.Multiplayer;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.TestSupport;
using MegaCrit.Sts2.Core.Unlocks;
using MegaCrit.Sts2.Core.ValueProps;
using WoundCard = MegaCrit.Sts2.Core.Models.Cards.Wound;

namespace GZR_KZB.Core;

// Offline party, real card payment, power hooks and patched MoveState execution.
internal static class PartySealCheck
{
    private static void Check(bool ok, string detail)
    {
        if (!ok) throw new InvalidOperationException("Party seal: " + detail);
    }

    internal static async Task Run()
    {
        var manager = RunManager.Instance;
        Check(TestMode.IsOn && !manager.ShouldSave, "requires an isolated unsaved run");
        var viewer = LocalContext.NetId;
        manager.CleanUp();
        try
        {
            var players = Enumerable.Range(1, 3).Select(i => Player.CreateForNewRun<FangYuanCharacter>(UnlockState.all, (ulong)i)).ToArray();
            var run = RunState.CreateForTest(players, [ModelDb.Act<Overgrowth>()], seed: "PARTY-SEAL");
            LocalContext.NetId = players[0].NetId;
            manager.SetUpTest(run, new NetSingleplayerGameService(), shouldSave: false);
            await Exercise(run, players[0], players[1], repeat: true, removeFirst: false);
            await Exercise(run, players[1], players[0], repeat: false, removeFirst: false);
            await Exercise(run, players[0], players[1], repeat: false, removeFirst: true);
            GD.Print("[PartySeal] 3 players, both casting orders, individual costs, duplicate, removal, shared guard and next move passed");
        }
        finally
        {
            manager.CleanUp();
            LocalContext.NetId = viewer;
        }
    }

    private static async Task Exercise(RunState run, Player first, Player second, bool repeat, bool removeFirst)
    {
        var combat = await CombatSmokeCheck.EnterEncounter<MockMonsterEncounter>(run);
        var ctx = new ThrowingPlayerChoiceContext();
        var enemy = combat.Enemies.Single();
        var monster = enemy.Monster!;
        var original = monster.NextMove;
        var party = combat.Players;
        Check(party.Count == 3, "missing observer");
        foreach (var p in party)
        {
            var s = p.PlayerCombatState!;
            await CardPileCmd.RemoveFromCombat(s.AllCards.ToArray(), skipVisuals: true);
            s.ResetEnergy();
        }
        if (repeat) await PlayerCmd.GainEnergy(3, first);
        var energy = party.ToDictionary(p => p, p => p.PlayerCombatState!.Energy);
        // Measure the unsealed move in this party; enemy Block can scale with party size.
        int baseline = enemy.Block;
        await CreatureCmd.GainBlock(enemy, 9, ValueProp.Move, null);
        int expectedBlock = enemy.Block - baseline;
        Check(expectedBlock > 0, "control did not grant enemy block");
        await CreatureCmd.LoseBlock(ctx, enemy, expectedBlock, null);
        int calls = 0;
        var move = new MoveState("PARTY_SEAL_MIXED", async targets =>
        {
            calls++;
            int guards = party.Count(p => p.Creature.GetPower<QianJieSealPower>() is { } seal &&
                seal.ModifyBlockMultiplicative(enemy, 9, ValueProp.Move, null, null) == 0m);
            Check(guards == (calls == 1 ? 1 : 0), $"shared guard applied {guards} times on move {calls}");
            await CreatureCmd.GainBlock(enemy, 9, ValueProp.Move, null);
            foreach (var target in targets)
            {
                await PowerCmd.Apply<WeakPower>(ctx, target, 1, enemy, null);
                var wound = combat.CreateCard<WoundCard>(target.Player!);
                await CardPileCmd.AddGeneratedCardToCombat(wound, PileType.Discard, null);
                bool protect = calls == 1 && (target == second.Creature || target == first.Creature && !removeFirst);
                Check(target.HasPower<WeakPower>() == !protect && (wound.Pile == null) == protect,
                    $"wrong protection for {target.Player!.NetId} on move {calls}, removed={removeFirst}");
            }
        }, new DefendIntent(), new DebuffIntent(), new StatusIntent(1));

        async Task Cast(Player p)
        {
            var card = combat.CreateCard<QianJie>(p);
            await CardPileCmd.Add(card, PileType.Hand, skipVisuals: true);
            var aim = new UnravelTarget(UnravelKind.Intent, enemy);
            Check(UnravelRules.Valid(card, aim) && UnravelCast.Quote(card, 3) == (3, true), $"cannot target for {p.NetId}");
            await UnravelCast.Play(ctx, card, aim).WaitAsync(TimeSpan.FromSeconds(5));
            energy[p] -= 3;
            Check(card.Pile == p.PlayerCombatState!.DiscardPile && p.PlayerCombatState.Energy == energy[p], $"payment for {p.NetId}");
            Check(p.Creature.GetPowerAmount<QianJieSealPower>() == 1, $"missing or duplicate seal for paid caster {p.NetId}");
        }

        try
        {
            monster.SetMoveImmediate(move, forceTransition: true);
            await Cast(first);
            await Cast(second);
            if (repeat) await Cast(first);
            if (removeFirst) await PowerCmd.Remove<QianJieSealPower>(first.Creature);
            var before = enemy.Block;
            await move.PerformMove(party.Select(p => p.Creature));
            Check(calls == 1 && enemy.Block == before && party.All(p => !p.Creature.HasPower<QianJieSealPower>()),
                "enemy move repeated, shared block leaked or a seal remained");
            foreach (var p in party)
                if (p.Creature.HasPower<WeakPower>()) await PowerCmd.Remove<WeakPower>(p.Creature);
            await move.PerformMove(party.Select(p => p.Creature));
            Check(calls == 2 && enemy.Block == before + expectedBlock && party.All(p => p.PlayerCombatState!.Energy == energy[p]),
                $"calls={calls}, block={enemy.Block}/{before + expectedBlock}, energy=" +
                string.Join('/', party.Select(p => $"{p.PlayerCombatState!.Energy}:{energy[p]}")));
        }
        finally { monster.SetMoveImmediate(original, forceTransition: true); }
    }
}
#endif
