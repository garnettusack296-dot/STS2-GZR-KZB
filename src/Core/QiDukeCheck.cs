#if COMBAT_CHECK
using Godot;
using GZR_KZB.Cards;
using GZR_KZB.Powers;
using GZR_KZB.Relics;
using GZR_KZB.Shazhao;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Acts;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Multiplayer;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.TestSupport;
using MegaCrit.Sts2.Core.Unlocks;
using MegaCrit.Sts2.Core.ValueProps;

namespace GZR_KZB.Core;

// CourtChallengeSmokeCheck owns the noninteractive intro guard. These still run
// the real boss, both wall models, managed action queue and phase-change move.
internal static class QiDukeCheck
{
    private static void Check(bool ok, string detail)
    {
        if (!ok) throw new InvalidOperationException("Qi Duke: " + detail);
    }

    internal static async Task Run(Player player, RunState run)
    {
        Check(TestMode.IsOn && !RunManager.Instance.ShouldSave, "requires an isolated unsaved run");
        await Walls(player, run);
        RunManager.Instance.CleanUp();
        // Two partial decks never combine. Two complete decks break only two
        // seals together. Compare both local viewpoints of the same first case.
        var host = await Phase(1, "split");
        Check(host == await Phase(2, "split"), "split rewards or RNG depend on local player");
        await Phase(1, "separate");
        await Phase(1, "full");
        GD.Print("[CombatCheck] Qi Duke: separate decks, no shared set, real and fused sets, one counter, original phase and heal passed");
    }

    private static async Task Walls(Player p, RunState run)
    {
        var ctx = new ThrowingPlayerChoiceContext();
        var xi = ModelDb.Relic<XiDi>().ToMutable();
        p.AddRelicInternal(xi, silent: true);
        Check(!QiDuke.CanDrain(p), "ordinary encounter");
        p.RemoveRelicInternal(xi, silent: true);
        var combat = await CombatSmokeCheck.EnterEncounter<Parent.Encounters.LongGongEncounter>(run);
        var s = p.PlayerCombatState!;
        var wall = combat.Enemies.Single(e => e.Monster is Parent.Monsters.QiQiang);
        var boss = combat.Enemies.Single(e => e.Monster is Parent.Monsters.LongGong);
        var deck = p.Deck.Cards.ToArray();
        Check(!QiDuke.CanDrain(p), "missing Xi Land");
        p.AddRelicInternal(ModelDb.Relic<XiDi>().ToMutable(), silent: true);
        var domain = p.GetRelic<XiDi>()!;
        domain.IsMelted = true;
        Check(!QiDuke.CanDrain(p), "melted Xi Land");
        domain.IsMelted = false;

        async Task Next()
        {
            await CreatureCmd.GainBlock(p.Creature, 150, ValueProp.Unpowered, null);
            await CombatSmokeCheck.NextPlayerTurn(p, combat);
        }
        async Task Stock(int count)
        {
            for (int i = s.DrawPile.Cards.Count; i < count; i++)
                await CardPileCmd.Add(combat.CreateCard<StartStoneSkin>(p), PileType.Draw, skipVisuals: true);
        }
        await Stock(3);
        var top = s.DrawPile.Cards.Take(3).ToArray();
        int before = wall.CurrentHp, cards = s.AllCards.Count();
        Check(QiAction.Submit(p, QiCommand.Drain), "cannot submit wall action");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions().WaitAsync(TimeSpan.FromSeconds(4));
        await QiDuke.Drain(ctx, p); // duplicate receipt must not spend a second time
        Check(before - wall.CurrentHp == 60 && boss.CurrentHp == boss.MaxHp && QiSea.Held(p).SequenceEqual(top) &&
            s.AllCards.Count() == cards && !QiSea.CanAbsorb(p) && !QiAction.Submit(p, QiCommand.Drain), "drain, identity or double use");
        await Next();
        await Stock(1);
        Check(QiDuke.CanDrain(p) && QiSea.CanAbsorb(p), "shared use did not reset");
        var picker = new TestCardSelector();
        picker.PrepareToSelect(new[] { 0 });
        using (CardSelectorStack.SetTestSelector(picker)) await QiSea.ManualAbsorb(ctx, p);
        Check(!QiDuke.CanDrain(p) && QiSea.Count(p) == 4, "hand absorption left a second use");
        await Next();
        if (!s.DrawPile.IsEmpty) await CardPileCmd.RemoveFromCombat(s.DrawPile.Cards.ToArray(), skipVisuals: true);
        Check(!QiDuke.CanDrain(p) && QiSea.XiReady(p), "empty draw should neither create nor shuffle cards");
        await Stock(2);
        await CreatureCmd.SetCurrentHp(wall, 18);
        await QiDuke.Drain(ctx, p);
        Check(wall is { IsAlive: true, CurrentHp: 1 } && QiSea.Count(p) == 5 && s.DrawPile.Cards.Count == 1,
            "17 HP should yield only one card and leave the wall alive");
        await Next(); // PerformSummon must still transform the surviving wall.
        var upgraded = combat.Enemies.Single(e => e.Monster is Parent.Monsters.YouLongQiQiang);
        await Stock(2);
        await CreatureCmd.SetCurrentHp(upgraded, 1);
        Check(!QiDuke.CanDrain(p) && QiSea.XiReady(p), "1 HP wall spent a use");
        await CreatureCmd.SetCurrentHp(upgraded, 22);
        await QiDuke.Drain(ctx, p);
        Check(upgraded is { IsAlive: true, CurrentHp: 1 } && QiSea.Count(p) == 7 && p.Deck.Cards.SequenceEqual(deck),
            "upgraded wall, 21 HP rounding or permanent deck mutation");
        GD.Print("[CombatCheck] Qi Duke: queue, Xi shared use, empty draw, both walls, 60/17/21 HP -> 3/1/2 physical cards passed");
    }

    private static async Task<string> Phase(ulong viewer, string scenario)
    {
        var a = Player.CreateForNewRun<FangYuanCharacter>(UnlockState.all, 1);
        var b = Player.CreateForNewRun<FangYuanCharacter>(UnlockState.all, 2);
        var run = RunState.CreateForTest([a, b], [ModelDb.Act<Overgrowth>()], seed: "QI-DUKE-PAIR");
        LocalContext.NetId = viewer;
        RunManager.Instance.SetUpTest(run, new NetSingleplayerGameService(), shouldSave: false);
        try
        {
            LocalContext.NetId = viewer;
            void Add<T>(Player p) where T : CardModel => p.Deck.AddInternal(run.CreateCard<T>(p), silent: true);
            if (scenario == "split")
            {
                Add<GuiHaiQiZong>(a);
                Add<RenQiXianGu>(b);
            }
            else if (scenario == "separate")
            {
                Add<TianQiXianGu>(a);
                Add<DiQiXianGu>(b);
            }
            else
            {
                Add<TianQiXianGu>(a); Add<DiQiXianGu>(a); Add<RenQiXianGu>(a);
                Add<GuiHaiQiZong>(b); Add<RenQiXianGu>(b);
            }
            PartyWireCheck.RebuildRemote(run, viewer);
            var combat = await CombatSmokeCheck.EnterEncounter<Parent.Encounters.LongGongEncounter>(run);
            var boss = combat.Enemies.Single(e => e.Monster is Parent.Monsters.LongGong);
            var dragon = (Parent.Monsters.LongGong)boss.Monster!;
            var first = a.PlayerCombatState!.Energy;
            var second = b.PlayerCombatState!.Energy;
            var seals = boss.GetPowerAmount<JiuLongWenHuShenPower>();
            if (scenario == "split")
            {
                var otherPile = b.PlayerCombatState!.DrawPile;
                var other = otherPile.Cards.ToArray();
                a.AddRelicInternal(ModelDb.Relic<XiDi>().ToMutable(), silent: true);
                await QiDuke.Drain(new ThrowingPlayerChoiceContext(), a);
                Check(QiSea.Count(a) == 3 && QiSea.Count(b) == 0 && otherPile.Cards.SequenceEqual(other),
                    "wall drain crossed player ownership");
                a.RemoveRelicInternal(a.GetRelic<XiDi>()!, silent: true);
            }
            await CreatureCmd.Kill(combat.Enemies.Single(e => e != boss), true);
            await CreatureCmd.Kill(boss);
            Check(!dragon.IsInSecondPhase && boss.IsAlive && !dragon.ShouldAllowHitting(boss), "skipped transition");
            await CombatSmokeCheck.NextPlayerTurn(a, combat);
            var full = scenario == "full";
            Check(dragon.IsInSecondPhase && boss.CurrentHp == boss.MaxHp && dragon.ShouldAllowHitting(boss) &&
                boss.HasPower<SanQiGuiLaiPower>() && boss.GetPowerAmount<JiuLongWenHuShenPower>() == seals - (full ? 2 : 0),
                "native phase, healing or shared seals: " + scenario);
            void Share(Player p, int block, int energy, int charges, int marks)
            {
                Check(p.Creature.Block == block && p.PlayerCombatState!.Energy == energy && QiSea.Charges(p) == charges &&
                    p.Creature.GetPowerAmount<QiDaoDaoHenPower>() == marks,
                    $"{scenario} {p.NetId}: Block={p.Creature.Block} Energy={p.PlayerCombatState!.Energy} Inhales={QiSea.Charges(p)} Marks={p.Creature.GetPowerAmount<QiDaoDaoHenPower>()}");
            }
            Share(a, 18, first + (scenario == "separate" ? 0 : 1), full ? 2 : 0, full ? 2 : 0);
            Share(b, full ? 18 : 0, second + (scenario == "split" ? 0 : 1), scenario == "separate" ? 0 : 2, full ? 2 : 0);
            var result = PartyWireCheck.Snapshot(run);
            // Long Yu also lowers the maximum by 200. A shallow wound would
            // disappear on that clamp without the native recurring heal firing.
            await CreatureCmd.SetCurrentHp(boss, 100);
            await CombatSmokeCheck.NextPlayerTurn(a, combat);
            Check(boss.CurrentHp == boss.MaxHp && a.Creature.HasPower<WeakPower>(), "native attack or recurring heal lost");
            Share(a, 0, first, 0, full ? 2 : 0);
            Share(b, 0, second, 0, full ? 2 : 0);
            await CreatureCmd.Kill(boss);
            await CombatManager.Instance.CheckWinCondition();
            Check(!CombatManager.Instance.IsInProgress, "victory blocked");
            return result;
        }
        finally { RunManager.Instance.CleanUp(); }
    }
}
#endif
