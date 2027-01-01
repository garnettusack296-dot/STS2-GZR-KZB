#if COMBAT_CHECK
using Godot;
using GZR_KZB.Cards;
using GZR_KZB.Powers;
using GZR_KZB.Shazhao;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.MonsterMoves.MonsterMoveStateMachine;
using MegaCrit.Sts2.Core.ValueProps;
using BurnCard = MegaCrit.Sts2.Core.Models.Cards.Burn;
using WoundCard = MegaCrit.Sts2.Core.Models.Cards.Wound;
using CurseCard = MegaCrit.Sts2.Core.Models.Cards.Injury;

namespace GZR_KZB.Core;

internal static class UnravelCheck
{
    private static void Expect(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException("Unravel: " + message);
    }

    internal static async Task Run(Player player, CombatState combat)
    {
        var context = new ThrowingPlayerChoiceContext();
        var me = player.Creature;
        var enemy = combat.Enemies.Single();
        var monster = enemy.Monster!;
        var original = monster.NextMove;
        var state = player.PlayerCombatState!;
        var deck = player.Deck.Cards.Select(c => (c, c.CurrentUpgradeLevel)).ToArray();
        await CardPileCmd.RemoveFromCombat(state.AllCards.ToArray(), skipVisuals: true);
        state.ResetEnergy();
        async Task<T> Put<T>(PileType pile = PileType.Hand) where T : CardModel
        {
            var card = combat.CreateCard<T>(player);
            await CardPileCmd.Add(card, pile, skipVisuals: true);
            return card;
        }
        Expect(UnravelCast.Ready, "manual targeting not installed");
        var jie = await Put<JieXianGu>();
        await PowerCmd.Apply<WeakPower>(context, me, 2, enemy, null);
        await PowerCmd.Apply<StrengthPower>(context, me, -2, enemy, null);
        await PowerCmd.Apply<StrengthPower>(context, enemy, 5, enemy, null);
        await UnravelCast.Play(context, jie, new(UnravelKind.Self, me));
        Expect(state.Energy == 1 && jie.Pile == state.ExhaustPile && !me.HasPower<WeakPower>() &&
            !me.HasPower<StrengthPower>() && enemy.GetPowerAmount<StrengthPower>() == 5, "Jie: self scope or payment");
        var move = await Put<QianJie>();
        var guard = await Put<StartStoneSkin>();
        Expect(UnravelCast.Quote(move, 1) == (1, true) && !UnravelCast.Quote(move, 3).Payable &&
            move.EnergyCost.GetResolved() == 3, "one-energy play blocked or quote leaked");
        async Task Use(UnravelTarget aim, int price)
        {
            if (move.Pile != state.Hand) await CardPileCmd.Add(move, PileType.Hand, skipVisuals: true);
            int energy = state.Energy;
            await UnravelCast.Play(context, move, aim).WaitAsync(TimeSpan.FromSeconds(5));
            Expect(move.Pile == state.DiscardPile && state.Energy == energy - price,
                $"{aim.Kind}: energy {energy} -> {state.Energy}, pile {move.Pile?.Type}");
        }
        await Use(new(UnravelKind.Upgrade, Item: guard), 1);
        Expect(guard.IsUpgraded && state.Energy == 0, "temporary upgrade");
        await PlayerCmd.GainEnergy(40, player);
        var curse = await Put<CurseCard>();
        var burn = await Put<BurnCard>();
        await Use(new(UnravelKind.Purge, Item: curse), 1);
        Expect(curse.Pile == null && burn.Pile == state.Hand && !state.ExhaustPile.Cards.Contains(curse), "purge vs exhaust");
        await Use(new(UnravelKind.Self, me), 2);
        Expect(burn.Pile == null && guard.Pile == state.Hand, "hand cleanse");
        await CardPileCmd.Add(move, PileType.Hand, skipVisuals: true);
        var energy = state.Energy;
        await UnravelCast.Play(context, move, new(UnravelKind.Discard, Item: jie));
        Expect(state.Energy == energy && move.Pile == state.Hand, "stale target paid");
        var draw = await Put<StartFlurry>(PileType.Draw);
        var discard = await Put<StartFlurry>(PileType.Discard);
        var picker = new AscensionCheck.Picker(player, [_ => null, cards => cards.Single(c => c == draw)]);
        using (CardSelectorStack.SetTestSelector(picker))
        {
            var cancel = await UnravelRules.PickCard(context, player, new(UnravelKind.Draw));
            Expect(cancel == null && state.Energy == energy && move.Pile == state.Hand, "cancel spent a play");
            var chosen = await UnravelRules.PickCard(context, player, new(UnravelKind.Draw));
            Expect(chosen?.Item == draw, "draw identity");
            await Use(chosen!, 2);
        }
        await Use(new(UnravelKind.Discard, Item: discard), 1);
        await Use(new(UnravelKind.Exhaust, Item: jie), 3);
        Expect(draw.Pile == state.Hand && discard.Pile == state.Hand && jie.Pile == state.Hand, "retrieve originals");
        CardCmd.Upgrade(jie);
        await CreatureCmd.GainBlock(enemy, 25, ValueProp.Unpowered, null);
        await UnravelCast.Play(context, jie, new(UnravelKind.Enemy, enemy));
        Expect(!enemy.HasPower<StrengthPower>() && enemy.Block == 25 && jie.Pile == state.ExhaustPile, "Jie: enemy");
        int hp = enemy.CurrentHp;
        await Use(new(UnravelKind.Enemy, enemy), 3);
        Expect(enemy.Block == 0 && hp - enemy.CurrentHp == 24, "strip before attack");

        var wound = combat.CreateCard<WoundCard>(player);
        var compound = new MoveState("UNRAVEL_MIXED", async _ =>
        {
            await CreatureCmd.GainBlock(enemy, 9, ValueProp.Move, null);
            await PowerCmd.Apply<StrengthPower>(context, enemy, 4, enemy, null);
            await PowerCmd.Apply<WeakPower>(context, me, 2, enemy, null);
            await CreatureCmd.Heal(enemy, 5);
            await CardPileCmd.AddGeneratedCardToCombat(wound, PileType.Discard, null);
        }, new MultiAttackIntent(8, 3), new BuffIntent(), new DefendIntent(), new DebuffIntent(), new HealIntent(), new StatusIntent(1));
        try
        {
            monster.SetMoveImmediate(compound, forceTransition: true);
            int before = me.Block;
            hp = enemy.CurrentHp;
            Expect(QianJieSealPower.BlockFor(enemy, me) == 24, "mixed preview");
            await Use(new(UnravelKind.Intent, enemy), 3);
            Expect(me.Block == before + 24 && me.HasPower<QianJieSealPower>(), "block or pending move");
            await compound.PerformMove([me]);
            Expect(enemy.Block == 0 && !enemy.HasPower<StrengthPower>() && enemy.CurrentHp == hp &&
                wound.Pile == null && !me.HasPower<WeakPower>() && !me.HasPower<QianJieSealPower>(), "mixed move");
            await PowerCmd.Apply<StrengthPower>(context, enemy, 1, enemy, null);
            Expect(enemy.GetPowerAmount<StrengthPower>() == 1, "next action was sealed");
            await PowerCmd.Remove<StrengthPower>(enemy);
            var single = new MoveState("UNRAVEL_SINGLE", _ => Task.CompletedTask, new SingleAttackIntent(29));
            monster.SetMoveImmediate(single, forceTransition: true);
            move.EnergyCost.SetThisTurnOrUntilPlayed(1, reduceOnly: true);
            await Use(new(UnravelKind.Intent, enemy), 1);
            Expect(me.Block == before + 53 && move.EnergyCost.GetResolved() == 3, "single hit or cost leak");
        }
        finally { monster.SetMoveImmediate(original, forceTransition: true); }
        // Price by target first, then by Link. Repeated forecasts cannot generate Energy.
        var link = await PowerCmd.Apply<RuleLinkPower>(context, me, 1, me, null);
        link!.AllowRefund();
        await Use(new(UnravelKind.Upgrade, Item: draw), 1);
        await Use(new(UnravelKind.Upgrade, Item: discard), 0);
        var third = await Put<StartStoneSkin>();
        await CardPileCmd.Add(move, PileType.Hand, skipVisuals: true);
        energy = state.Energy;
        Expect(UnravelCast.Quote(move, 1) == (-1, true) && UnravelCast.Quote(move, 3) == (1, true) &&
            state.Energy == energy, "Link target discount or preview changed energy");
        await Use(new(UnravelKind.Upgrade, Item: third), -1);
        Expect(third.IsUpgraded && state.Energy == energy + 1, "Link refund at low-tier payment");
        Expect(player.Deck.Cards.Select(c => (c, c.CurrentUpgradeLevel)).SequenceEqual(deck), "deck changed");
        GD.Print("[CombatCheck] Unravel: both Gu targets, 8 actions, cancel, actual costs, piles, single and mixed intents passed");
    }
}
#endif
