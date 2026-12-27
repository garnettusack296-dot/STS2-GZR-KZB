#if COMBAT_CHECK
using Godot;
using GZR_KZB.Cards;
using GZR_KZB.Powers;
using GZR_KZB.Shazhao;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Combat.History.Entries;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Monsters;
using MegaCrit.Sts2.Core.TestSupport;
using MegaCrit.Sts2.Core.ValueProps;
using Defend = MegaCrit.Sts2.Core.Models.Cards.DefendIronclad;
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
        var token = ModelDb.Card<YanDiHaoLing>();
        Require(!MegaCrit.Sts2.Core.Factories.CardFactory.FilterForCombat([token]).Any() &&
            !MainDaoResonanceSystem.IsStandardDroppableCard(token), "command leaked into ordinary pools");
        int Beasts() => body.GetPower<SoulBeastPower>()?.Amount ?? 0;
        int Souls() => SoulPower.Current(body);
        YamaPower? Robe() => body.GetPower<YamaPower>();
        void NoOrders() => Require(!state.AllCards.OfType<SoulOrder>().Any() && player.Deck.Cards.SequenceEqual(deck) &&
            state.AllCards.OfType<YanDiHaoLing>().All(c => c.Pile == state.Hand),
            "temporary choices leaked into a pile or the deck");
        YanDiHaoLing Command()
        {
            var cards = state.Hand.Cards.OfType<YanDiHaoLing>().ToArray();
            Require(cards.Length == 1, $"expected one command on turn {state.TurnNumber}, got {cards.Length}");
            var card = cards[0];
            Require(card.Type == CardType.Skill && card.Rarity == CardRarity.Token && card.EnergyCost.GetResolved() == 0 &&
                card.Tags.Contains(ExpansionDaoTags.HunDao) && !card.IsUpgradable && !card.CanBeGeneratedInCombat &&
                !card.CanBeGeneratedByModifiers && !card.IsAllowedInBlitz && card.CanPlayTargeting(null) == (Souls() > 0),
                "wrong command type, availability or generation rules");
            return card;
        }
        async Task NextTurn(int guard = 0)
        {
            var old = state.AllCards.OfType<YanDiHaoLing>().ToArray();
            var history = CombatManager.Instance.History;
            var start = history.Entries.Count();
            await CombatSmokeCheck.NextPlayerTurn(player, combat);
            // Block is cleared before control returns. Check the actual gain on the previous turn,
            // not the new Block total (which would also accept a late, useless start-turn guard).
            var gains = history.Entries.Skip(start).OfType<BlockGainedEntry>().Where(e => e.Receiver == body).ToArray();
            Require(guard == 0 ? gains.Length == 0 : gains.Length == 1 && gains[0].HappenedLastPlayerTurn(player) &&
                gains[0].Amount == guard && gains[0].Props == ValueProp.Unpowered,
                $"expected end guard {guard} before turn {state.TurnNumber}, got {string.Join(", ", gains.Select(e => e.HumanReadableString))}");
            Require(old.All(c => c.Pile == null), "old command survived the turn");
            NoOrders();
        }

        await CardPileCmd.RemoveFromCombat(state.AllCards.ToArray(), skipVisuals: true);
        foreach (var power in body.Powers.ToArray())
            if (body.Powers.Contains(power)) await PowerCmd.Remove(power);
        state.ResetEnergy();
        for (var i = 0; i < 40; i++)
            await CardPileCmd.Add(combat.CreateCard<Strike>(player), PileType.Draw, skipVisuals: true);
        var first = combat.Enemies.Single();
        var weak = await CreatureCmd.Add<BigDummy>(combat);
        await CreatureCmd.SetCurrentHp(first, 200);
        await CreatureCmd.SetCurrentHp(weak, 180);

        async Task Play<T>(int cost, bool plus = false) where T : CardModel
        {
            var card = combat.CreateCard<T>(player);
            if (plus) { card.UpgradeInternal(silent: true); card.FinalizeUpgradeInternal(); }
            await CardPileCmd.Add(card, PileType.Hand, skipVisuals: true);
            await Use(card, cost);
        }

        async Task Use(CardModel card, int cost)
        {
            Require(card.Pile == state.Hand && card.CanPlayTargeting(null), $"cannot play {card.Id}");
            var before = state.Energy;
            var (energy, stars) = await card.SpendResources();
            Require(energy == cost && state.Energy == before - cost, $"wrong cost for {card.Id}: {energy}");
            var paid = new ResourceInfo { EnergySpent = energy, EnergyValue = energy, StarsSpent = stars, StarValue = stars };
            await card.OnPlayWrapper(context, null, false, paid, skipCardPileVisuals: true).WaitAsync(TimeSpan.FromSeconds(3));
            Require(card.Pile?.Type != PileType.Play, $"stalled {card.Id}");
            if (card is YanDiHaoLing) Require(card.Pile == null, "played command was not removed");
            NoOrders();
        }

        await Play<HunShouLingGu>(1);
        Require(Beasts() == 2 && Souls() == 0, "empty reserve must not block a basic order");
        var block = body.Block;
        await Play<HunShouZhaoLai>(1, plus: true);
        await SoulBeastPower.Rally(context, body, 20);
        Require(Beasts() == 5 && body.Block == block + 8, "beast cap and upgraded guard");

        // No selection is queued: an automatically equipped robe must not choose or spend.
        var automatic = combat.CreateCard<YanDi>(player);
        await CardPileCmd.Add(automatic, PileType.Hand, skipVisuals: true);
        await CardCmd.AutoPlay(context, automatic, null, skipCardPileVisuals: true);
        Require(Robe() is { Amount: 2, Wounded: 0 } && Souls() == 1 && body.Block == block + 8 + 15,
            "automatic robe spent the starting Soul or issued an order");
        await PowerCmd.Remove<YamaPower>(body);
        await PowerCmd.Remove<SoulPower>(body);
        await NextTurn();
        Require(first.CurrentHp == 190 && weak.CurrentHp == 170 && Beasts() == 4, "combined strike and attrition");

        selector.PrepareToSelect(new int[] { 0 });
        block = body.Block;
        await Play<YanDi>(2);
        Require(Robe() is { Amount: 2, Wounded: 1 } && weak.CurrentHp == 156 && first.CurrentHp == 190 && Souls() == 0 &&
            body.Block == block + 15 && !state.Hand.Cards.OfType<YanDiHaoLing>().Any(),
            "paid sortie must wound one Child and strike only the weakest enemy");
        await NextTurn();
        Require(body.Block == 0 && Beasts() == 3 && Souls() == 0 && !Command().CanPlayTargeting(null),
            "no Soul: leave one disabled command, do not guard early");
        await Play<HunShouZhanChang>(2);
        Require(Beasts() == 5 && body.HasPower<SoulHuntPower>(), "battlefield did not rally");

        await NextTurn(guard: 4);
        Require(Souls() == 1 && Beasts() == 5 && state.Hand.Cards.OfType<Strike>().Count() == 5, "harvest or normal draws lost");
        block = body.Block;
        selector.PrepareToSelect(new int[] { 1 }); // Return to robe: repair one, convert one.
        await Use(Command(), 0);
        Require(Robe() is { Amount: 3, Wounded: 0 } && Beasts() == 4 && Souls() == 0 && body.Block == block + 5,
            "repair, conversion and 5 Block for the wounded Child");

        // Keep the same full hand for two turns. First do nothing, then free a slot by playing a card.
        for (var i = state.Hand.Cards.Count; i < CardPile.MaxCardsInHand; i++)
            await CardPileCmd.Add(combat.CreateCard<Defend>(player), PileType.Hand, skipVisuals: true);
        foreach (var held in state.Hand.Cards) held.AddKeyword(CardKeyword.Retain);
        var heldCards = state.Hand.Cards.ToArray();
        await NextTurn();
        Require(state.Hand.Cards.SequenceEqual(heldCards) && Souls() == 1, "full hand displaced a card or spent Soul");
        await NextTurn(guard: 12);
        Require(state.Hand.Cards.SequenceEqual(heldCards) && Souls() == 2, "full hand lost its second opportunity");
        await Use(state.Hand.Cards.OfType<Defend>().First(), 1);
        block = body.Block;
        selector.PrepareToSelect(Array.Empty<int>());
        await Use(Command(), 0);
        Require(body.Block == block + 12 && Beasts() == 4 && Souls() == 2 && !state.Hand.Cards.OfType<YanDiHaoLing>().Any(),
            "skipping the replacement command must guard immediately, once, without spending");
        await CardPileCmd.RemoveFromCombat(state.Hand.Cards.ToArray(), skipVisuals: true);

        for (var remaining = 2; remaining >= 0; remaining--)
        {
            var hp = first.CurrentHp;
            var otherHp = weak.CurrentHp;
            await NextTurn();
            Require(hp - first.CurrentHp == 8 && otherHp - weak.CurrentHp == 8 && Souls() == 3 && Beasts() == 4,
                "pack strike, harvest or unexpected automatic order");
            var command = Command();
            if (remaining == 2)
            {
                var copy = command.CreateClone();
                await CardPileCmd.Add(copy, PileType.Hand, skipVisuals: true);
                Require(!copy.CanPlayTargeting(null), "copied command can issue orders");
                await CardCmd.AutoPlay(context, copy, null, skipCardPileVisuals: true);
                Require(Souls() == 3 && command.CanPlayTargeting(null), "automatic copy stole the original's command");
                command.BaseReplayCount = 1;
            }
            // Recall is omitted when all three are intact. Blast is always last.
            selector.PrepareToSelect(new int[] { remaining == 2 ? 1 : 2 });
            await Use(command, 0);
            var damage = 8 + (remaining == 0 ? 30 : 20);
            Require(hp - first.CurrentHp == damage && otherHp - weak.CurrentHp == damage && Souls() == 2 && Beasts() == 4 &&
                (Robe()?.Amount ?? 0) == remaining, $"single blast on both enemies, {remaining} Children left");
        }
        Require(Robe() == null, "last sacrifice must end Emperor Yama");
        await NextTurn();
        Require(!state.AllCards.OfType<YanDiHaoLing>().Any() && Souls() == 3, "command returned after the last sacrifice");
        await PowerCmd.Remove<SoulBeastPower>(body);
        await SoulPower.Gain(context, body, 2, null);
        var order = state.AllCards.OfType<HunShouLingGu>().Single();
        async Task ReplayOrder()
        {
            if (order.Pile != state.Hand) await CardPileCmd.Add(order, PileType.Hand, skipVisuals: true);
            await Use(order, 1);
        }
        await ReplayOrder();
        Require(Beasts() == 3 && Souls() == 3, "paid extra beast");
        await ReplayOrder();
        Require(Beasts() == 5 && Souls() == 3, "capacity must not waste Soul");
        await RelicCmd.Obtain<Parent.Relics.GuiBuJue>(player);
        await PlayerCmd.GainEnergy(2, player);
        block = body.Block;
        selector.PrepareToSelect(Array.Empty<int>());
        await Play<YanDi>(2, plus: true);
        Require(Robe() is { Amount: 3, Wounded: 0 } && Souls() == 5 && body.Block == block + 15 + 12,
            "Ghostly Concealment bonus, upgraded robe or immediate free guard");
        GD.Print("[CombatCheck] Soul Beasts: pack, harvest, sortie, repair, full hand, timed guard, replay and final blast passed");
    }
}
#endif
