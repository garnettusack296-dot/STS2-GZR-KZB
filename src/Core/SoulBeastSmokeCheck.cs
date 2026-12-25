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
using MegaCrit.Sts2.Core.Models.Monsters;
using MegaCrit.Sts2.Core.TestSupport;
using Strike = MegaCrit.Sts2.Core.Models.Cards.StrikeIronclad;

namespace GZR_KZB.Core;

internal static class SoulBeastSmokeCheck
{
    private static void Require(bool result, string reason)
    {
        if (!result) throw new InvalidOperationException("Soul Beasts: " + reason);
    }

    internal static async Task Run(Player player, CombatState combat)
    {
        var body = player.Creature;
        var state = player.PlayerCombatState!;
        var context = new ThrowingPlayerChoiceContext();
        var selector = new TestCardSelector();
        using var selection = CardSelectorStack.SetTestSelector(selector);
        var deck = player.Deck.Cards.ToArray();
        int Beasts() => body.GetPower<SoulBeastPower>()?.Amount ?? 0;
        int Souls() => SoulPower.Current(body);
        YamaPower? Robe() => body.GetPower<YamaPower>();
        void NoOrders() => Require(!state.AllCards.OfType<SoulOrder>().Any() && player.Deck.Cards.SequenceEqual(deck),
            "temporary choices leaked into a pile or the deck");

        await CardPileCmd.RemoveFromCombat(state.AllCards.ToArray(), skipVisuals: true);
        foreach (var power in body.Powers.ToArray())
            if (body.Powers.Contains(power)) await PowerCmd.Remove(power);
        state.ResetEnergy();
        for (var i = 0; i < 40; i++)
            await CardPileCmd.Add(combat.CreateCard<Strike>(player), PileType.Draw, skipVisuals: true);
        var first = combat.Enemies.Single();
        var weak = await CreatureCmd.Add<BigDummy>(combat);
        await CreatureCmd.SetCurrentHp(first, 200);
        await CreatureCmd.SetCurrentHp(weak, 150);

        async Task Play<T>(int cost, bool plus = false) where T : CardModel
        {
            var card = combat.CreateCard<T>(player);
            if (plus) { card.UpgradeInternal(silent: true); card.FinalizeUpgradeInternal(); }
            await CardPileCmd.Add(card, PileType.Hand, skipVisuals: true);
            Require(card.Pile == state.Hand && card.CanPlayTargeting(null), $"cannot play {card.Id}");
            var before = state.Energy;
            var (energy, stars) = await card.SpendResources();
            Require(energy == cost && state.Energy == before - cost, $"wrong cost for {card.Id}: {energy}");
            var paid = new ResourceInfo { EnergySpent = energy, EnergyValue = energy, StarsSpent = stars, StarValue = stars };
            await card.OnPlayWrapper(context, null, false, paid, skipCardPileVisuals: true).WaitAsync(TimeSpan.FromSeconds(3));
            Require(card.Pile?.Type != PileType.Play, $"stalled {card.Id}");
            NoOrders();
        }

        await Play<HunShouLingGu>(1);
        Require(Beasts() == 2 && Souls() == 0, "empty reserve must not block a basic order");
        var block = body.Block;
        await Play<HunShouZhaoLai>(1, plus: true);
        await SoulBeastPower.Rally(context, body, 20);
        Require(Beasts() == 5 && body.Block == block + 8, "beast cap and upgraded guard");
        await CombatSmokeCheck.NextPlayerTurn(player, combat);
        Require(first.CurrentHp == 190 && weak.CurrentHp == 140 && Beasts() == 4, "combined strike and attrition");

        selector.PrepareToSelect(new int[] { 0 });
        block = body.Block;
        await Play<YanDi>(2);
        Require(Robe() is { Amount: 2, Wounded: 1 } && weak.CurrentHp == 130 && first.CurrentHp == 190 && Souls() == 0 && body.Block == block + 9,
            "paid sortie must wound one Child and strike only the weakest enemy");
        await CombatSmokeCheck.NextPlayerTurn(player, combat);
        Require(body.Block == 2 && Beasts() == 3 && Souls() == 0, "no Soul must guard without a prompt");
        await Play<HunShouZhanChang>(2);
        Require(Beasts() == 5 && body.HasPower<SoulHuntPower>(), "battlefield did not rally");

        selector.PrepareToSelect(new int[] { 1 }); // Return to robe: repair one, convert one.
        await CombatSmokeCheck.NextPlayerTurn(player, combat);
        Require(Robe() is { Amount: 3, Wounded: 0 } && Beasts() == 4 && Souls() == 0, "repair, conversion and harvest");
        selector.PrepareToSelect(Array.Empty<int>());
        await CombatSmokeCheck.NextPlayerTurn(player, combat);
        Require(body.Block == 6 && Beasts() == 4 && Souls() == 1, "skipping must guard without spending");

        for (var remaining = 2; remaining >= 0; remaining--)
        {
            // Recall is omitted when all three are intact. Blast is always last.
            selector.PrepareToSelect(new int[] { remaining == 2 ? 1 : 2 });
            var hp = first.CurrentHp;
            var otherHp = weak.CurrentHp;
            await CombatSmokeCheck.NextPlayerTurn(player, combat);
            Require(hp - first.CurrentHp == 22 && otherHp - weak.CurrentHp == 22 && Souls() == 1 && Beasts() == 4 &&
                (Robe()?.Amount ?? 0) == remaining, $"8 pack damage + 14 blast, {remaining} Children left");
            NoOrders();
        }
        Require(Robe() == null, "last sacrifice must end Emperor Yama");
        await PowerCmd.Remove<SoulBeastPower>(body);
        await SoulPower.Gain(context, body, 4, null);
        var order = state.AllCards.OfType<HunShouLingGu>().Single();
        async Task ReplayOrder()
        {
            if (order.Pile != state.Hand) await CardPileCmd.Add(order, PileType.Hand, skipVisuals: true);
            var (energy, stars) = await order.SpendResources();
            await order.OnPlayWrapper(context, null, false, new ResourceInfo { EnergySpent = energy, EnergyValue = energy,
                StarsSpent = stars, StarValue = stars }, skipCardPileVisuals:true);
        }
        await ReplayOrder();
        Require(Beasts() == 3 && Souls() == 3, "paid extra beast");
        await ReplayOrder();
        Require(Beasts() == 5 && Souls() == 3, "capacity must not waste Soul");
        await RelicCmd.Obtain<Parent.Relics.GuiBuJue>(player);
        await PlayerCmd.GainEnergy(2, player);
        selector.PrepareToSelect(Array.Empty<int>());
        await Play<YanDi>(2, plus: true);
        Require(Robe() is { Amount: 3, Wounded: 0 } && Souls() == 5, "Ghostly Concealment bonus");
        GD.Print("[CombatCheck] Soul Beasts: paid cards, bounded pack, harvest, sortie, guard, repair, conversion and final blast passed");
    }
}
#endif
