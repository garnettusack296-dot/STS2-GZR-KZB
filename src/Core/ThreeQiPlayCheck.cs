#if COMBAT_CHECK
using Godot;
using GZR_KZB.Cards;
using GZR_KZB.Powers;
using GZR_KZB.Shazhao;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Acts;
using MegaCrit.Sts2.Core.Models.Encounters.Mocks;
using MegaCrit.Sts2.Core.Models.Monsters;
using MegaCrit.Sts2.Core.Multiplayer;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.TestSupport;
using MegaCrit.Sts2.Core.Unlocks;
using MegaCrit.Sts2.Core.ValueProps;

namespace GZR_KZB.Core;

internal static class ThreeQiPlayCheck
{
    private static void Check(bool condition, string why)
    {
        if (!condition) throw new InvalidOperationException("Three Qi play: " + why);
    }

    private static async Task<SanQiGuiLai> Put(CombatState combat, Player owner)
    {
        var card = combat.CreateCard<SanQiGuiLai>(owner);
        await CardPileCmd.Add(card, PileType.Hand, skipVisuals: true);
        return card;
    }

    private static async Task Play(CardModel card, Creature target, int cost, bool queued = false)
    {
        var state = card.Owner.PlayerCombatState!;
        var aim = UnravelRules.Options(card).Single(x => x.Unit == target);
        int energy = state.Energy;
        Check(UnravelCast.Quote(card, aim.Tier) == (cost, true), "quote for " + card.Id);
        if (queued)
        {
            Check(UnravelCast.Submit(card, aim), "failed to enqueue " + card.Id);
            await RunManager.Instance.ActionExecutor.FinishedExecutingActions().WaitAsync(TimeSpan.FromSeconds(5));
        }
        else await UnravelCast.Play(new ThrowingPlayerChoiceContext(), card, aim).WaitAsync(TimeSpan.FromSeconds(5));
        if (card.Owner.Creature.IsDead) return;
        var destination = card is SanQiGuiLai && target.IsEnemy ? state.DiscardPile : state.ExhaustPile;
        Check(card.Pile == destination && state.Energy == energy - cost,
            $"{card.Id}: {energy} -> {state.Energy}, pile {card.Pile?.Type}, wanted {destination.Type}");
    }

    private static T Form<T>(Player player) where T : ThreeQiForm =>
        (T)player.PlayerCombatState!.Hand.Cards.OfType<ThreeQiForm>().Single();

    internal static async Task Solo(Player player, CombatState combat, RunState run)
    {
        var me = player.Creature;
        var state = player.PlayerCombatState!;
        var enemy = combat.Enemies.Single();
        var ctx = new ThrowingPlayerChoiceContext();
        var moves = ModelDb.AllCards.Where(c => c is SanQiGuiLai or ThreeQiForm).ToArray();
        Check(moves.Length == 4 && !CardFactory.FilterForCombat(moves).Any() &&
            !moves.Any(MainDaoResonanceSystem.IsStandardDroppableCard), "random pool");
        await CardPileCmd.RemoveFromCombat(state.AllCards.ToArray(), skipVisuals: true);
        state.ResetEnergy();
        var main = await Put(combat, player);
        var self = new UnravelTarget(UnravelKind.QiHeal, me);
        var before = PartyWireCheck.Snapshot(run);
        Check(state.Energy == 3 && UnravelCast.Quote(main, 4) == (4, false) && UnravelCast.Quote(main, 3) == (3, true) &&
            !UnravelCast.Submit(main, self) && !UnravelCast.Submit(main, new(UnravelKind.Enemy, me)), "invalid aim or 3-energy heal");
        await UnravelCast.Play(ctx, main, self);
        Check(before == PartyWireCheck.Snapshot(run) && main.EnergyCost.GetResolved() == 3, "preview or cancellation mutated state");
        await CreatureCmd.GainBlock(enemy, 1, ValueProp.Unpowered, null);
        int hp = me.CurrentHp, victim = enemy.CurrentHp;
        await Play(main, enemy, 3, queued: true);
        Check(me.CurrentHp == hp - (int)(me.MaxHp * .3m) && enemy.CurrentHp == victim && enemy.Block == 1 &&
            !state.AllCards.OfType<ThreeQiForm>().Any() && !ThreeQiEffects.IsSealed(player), "one Block must cause only backlash");
        for (int i = 0; i < 2; i++)
        {
            await CreatureCmd.SetCurrentHp(me, 1);
            await CardPileCmd.Add(main, PileType.Hand, skipVisuals: true);
            await PlayerCmd.GainEnergy(4, player);
            await Play(main, me, 4, queued: true);
            Check(me.CurrentHp == me.MaxHp && !ThreeQiEffects.IsSealed(player) && !state.AllCards.OfType<ThreeQiForm>().Any(),
                "full heal, exhaust and retrieval");
        }
        await CreatureCmd.LoseBlock(ctx, enemy, enemy.Block, me);
        await CardPileCmd.Add(main, PileType.Hand, skipVisuals: true);
        main.BaseReplayCount = 1;
        await PlayerCmd.GainEnergy(3, player);
        await Play(main, enemy, 3, queued: true);
        Check(enemy.CurrentHp == victim && me.CurrentHp == me.MaxHp, "opening dealt damage");
        var fragile = await CreatureCmd.Add<BigDummy>(combat);
        await CreatureCmd.SetCurrentHp(fragile, 1);
        var first = Form<TianQiGuiLai>(player);
        first.BaseReplayCount = 2;
        await Play(first, fragile, 0, queued: true);
        Check(fragile.IsDead, "first target should die");
        await Play(Form<DiQiGuiLai>(player), enemy, 0, queued: true);
        await Play(Form<RenQiGuiLai>(player), me, 0, queued: true);
        Check(state.ExhaustPile.Cards.OfType<ThreeQiForm>().Count() == 3 && !state.Hand.Cards.OfType<ThreeQiForm>().Any() &&
            enemy.HasPower<DiQiShiHengPower>() && me.HasPower<RenQiShiHengPower>() && !ThreeQiEffects.IsSealed(player), "split forms or replay");
        await PowerCmd.Remove<RenQiShiHengPower>(me);
        await CreatureCmd.Heal(me, me.MaxHp);
        GD.Print("[ThreeQiPlay] queued self 4 twice, enemy 3, rejection, backlash, replay, lethal retarget and own form passed");
    }

    internal static async Task Party()
    {
        var manager = RunManager.Instance;
        Check(TestMode.IsOn && !manager.ShouldSave, "offline only");
        var previous = LocalContext.NetId;
        manager.CleanUp();
        try
        {
            var host = await View(1);
            Check(host == await View(2), "local view changed state or RNG");
            GD.Print("[ThreeQiParty] both viewpoints, shared marks, friendly fourth hit, intact shield, personal lock, new combat and lethal backlash passed");
        }
        finally { LocalContext.NetId = previous; }
    }

    private static async Task<string> View(ulong viewer)
    {
        var a = Player.CreateForNewRun<FangYuanCharacter>(UnlockState.all, 1);
        var b = Player.CreateForNewRun<FangYuanCharacter>(UnlockState.all, 2);
        var run = RunState.CreateForTest([a, b], [ModelDb.Act<Overgrowth>()], seed: "THREE-QI");
        LocalContext.NetId = viewer;
        RunManager.Instance.SetUpTest(run, new NetSingleplayerGameService(), shouldSave: false);
        try
        {
            LocalContext.NetId = viewer;
            PartyWireCheck.RebuildRemote(run, viewer);
            var combat = await CombatSmokeCheck.EnterEncounter<MockMonsterEncounter>(run);
            foreach (var p in combat.Players)
            {
                await CardPileCmd.RemoveFromCombat(p.PlayerCombatState!.AllCards.ToArray(), skipVisuals: true);
                await PlayerCmd.GainEnergy(9, p);
            }
            var foe = combat.Enemies.Single();
            var one = await Put(combat, a);
            var two = await Put(combat, b);
            Check(!UnravelRules.Options(one).Any(x => x.Unit == b.Creature), "main card targets teammate");
            await Play(one, foe, 3);
            await Play(two, foe, 3);
            // A starts the set on B. B aims Heaven elsewhere and completes the set on self.
            var shield = await RelicCmd.Obtain<Parent.Relics.FeiGuDunGu>(b);
            int hp = b.Creature.CurrentHp;
            await Play(Form<TianQiGuiLai>(a), b.Creature, 0);
            await Play(Form<TianQiGuiLai>(b), foe, 0);
            await Play(Form<DiQiGuiLai>(b), b.Creature, 0);
            await Play(Form<RenQiGuiLai>(b), b.Creature, 0);
            Check(b.Creature.CurrentHp == hp - 4 * (b.Creature.MaxHp / 10) && !b.Creature.Powers.OfType<ThreeQiImbalancePower>().Any() &&
                !ThreeQiEffects.IsSealed(a) && ThreeQiEffects.IsSealed(b), "teammate executed, marks retained or wrong finisher");
            Check(shield.Counter == 3, "true HP loss consumed a shield charge");
            await CardPileCmd.Add(two, PileType.Hand, skipVisuals: true);
            var copy = await Put(combat, b);
            foreach (var card in new[] { two, copy })
                Check(!card.CanPlay() && !UnravelRules.Options(card).Any() && !card.ShouldPlay(card, AutoPlayType.Default), "sealed copy");
            await CardPileCmd.Add(one, PileType.Hand, skipVisuals: true);
            Check(one.CanPlay() && UnravelRules.Options(one).Any(x => x.Kind == UnravelKind.QiHeal), "partner locked out");
            var result = PartyWireCheck.Snapshot(run);
            combat = await CombatSmokeCheck.EnterEncounter<MockMonsterEncounter>(run);
            Check(!ThreeQiEffects.IsSealed(b), "lock persisted");
            foe = combat.Enemies.Single();
            await CreatureCmd.GainBlock(foe, 1, ValueProp.Unpowered, null);
            await CreatureCmd.SetCurrentHp(b.Creature, 1);
            await Play(await Put(combat, b), foe, 3);
            Check(b.Creature.IsDead && a.Creature.IsAlive, "backlash incorrectly capped at one HP");
            return result;
        }
        finally { RunManager.Instance.CleanUp(); }
    }
}
#endif
