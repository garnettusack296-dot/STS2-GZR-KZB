#if COMBAT_CHECK
using Godot;
using GZR_KZB.Cards;
using GZR_KZB.Powers;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Combat.History.Entries;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Encounters.Mocks;
using MegaCrit.Sts2.Core.Models.Powers;

namespace GZR_KZB.Core;

internal static class RuleOffenseCheck
{
    internal static async Task Run(Player player, CombatState combat)
    {
        var context = new ThrowingPlayerChoiceContext();
        var body = player.Creature;
        var state = player.PlayerCombatState!;
        var enemy = combat.Enemies.Single();
        var history = CombatManager.Instance.History;
        var deck = player.Deck.Cards.ToArray();

        void Check(bool ok, string why)
        {
            if (!ok) throw new InvalidOperationException($"Rule offense: {why}; turn={combat.RoundNumber}, hand={state.Hand.Cards.Count}, enemy={enemy.CurrentHp}");
        }

        async Task<T> Put<T>(PileType pile = PileType.Hand, bool plus = false) where T : CardModel
        {
            var card = combat.CreateCard<T>(player);
            if (plus) { card.UpgradeInternal(silent: true); card.FinalizeUpgradeInternal(); }
            await CardPileCmd.Add(card, pile, skipVisuals: true);
            Check(card.Pile?.Type == pile && card.IsUpgraded == plus, $"could not place {card.Id} in {pile}");
            return card;
        }

        void Preview(CardModel card, int perHit)
        {
            for (var i = 0; i < 4; i++)
            {
                card.UpdateDynamicVarPreview(CardPreviewMode.Normal, i % 2 == 0 ? null : enemy, card.DynamicVars);
                Check(card.DynamicVars.Damage.PreviewValue == perHit,
                    $"{card.Id} preview {i}: wanted {perHit}, got {card.DynamicVars.Damage.PreviewValue}");
            }
        }

        async Task Use(CardModel card, bool auto, params int[] hits)
        {
            var target = card.TargetType == TargetType.AnyEnemy ? enemy : null;
            Check(card.Pile == state.Hand && card.CanPlayTargeting(target), $"unplayable {card.Id}");
            if (!auto && hits.Length > 0) Preview(card, hits[0]);
            var before = history.Entries.Count();
            var hp = enemy.CurrentHp;
            ResourceInfo payment = default;
            if (!auto)
            {
                var (energy, stars) = await card.SpendResources();
                payment = new ResourceInfo { EnergySpent = energy, EnergyValue = energy, StarsSpent = stars, StarValue = stars };
            }
            await card.OnPlayWrapper(context, target, auto, payment, skipCardPileVisuals: true).WaitAsync(TimeSpan.FromSeconds(4));
            var actual = history.Entries.Skip(before).OfType<DamageReceivedEntry>().Where(e => e.Receiver == enemy)
                .Select(e => e.Result.UnblockedDamage).ToArray();
            Check(hp - enemy.CurrentHp == hits.Sum() && actual.SequenceEqual(hits),
                $"{card.Id} auto={auto}: wanted [{string.Join(',', hits)}], got [{string.Join(',', actual)}]");
        }

        Check(combat.Encounter is MockMonsterEncounter && !body.HasPower<RuleChainPower>(), "expected a fresh fight");
        await CardPileCmd.RemoveFromCombat(state.AllCards.ToArray(), skipVisuals: true);
        await PlayerCmd.GainEnergy(30, player);

        // Only the last manual attack is remembered on acquisition: no retroactive streak.
        await Use(await Put<StartFlurry>(), false, 3, 3);
        var previous = await Put<StartFlurry>();
        await Use(previous, false, 3, 3);
        await Use(await Put<StartCharge>(), true, 7);
        await PowerCmd.Apply<RuleChainPower>(context, body, 2, body, null);
        await Use(await Put<StartStoneSkin>(), false);
        var tip = body.GetPower<RuleChainPower>()!.HoverTips.OfType<HoverTip>().First().Description;
        Check(tip.Contains(previous.Title) && tip.Contains('2') && !tip.Contains('{'), "missing chain preview: " + tip);
        var repeat = await Put<StartFlurry>();
        var clone = repeat.CreateClone();
        await CardPileCmd.Add(clone, PileType.Hand, skipVisuals: true);
        await Use(clone, false, 3, 3);
        await Use(await Put<StartFlurry>(), true, 3, 3);
        repeat.BaseReplayCount = 1;
        await Use(repeat, false, 5, 5, 3, 3);
        await Use(await Put<StartFlurry>(), false, 7, 7);
        await Use(await Put<StartFlurry>(), false, 9, 9);
        await Use(await Put<StartFlurry>(), false, 11, 11);
        await Use(await Put<StartFlurry>(), false, 13, 13);
        await Use(await Put<StartCharge>(), false, 7);
        await Use(await Put<StartFlurry>(), false, 3, 3);
        GD.Print("[CombatCheck] Rule offense: uncapped chains through +10, previews, clones, autoplay, replay and reset passed");

        int Floor() => body.GetPower<RuleFloorPower>()?.Amount ?? 0;
        await RuleFloorPower.Grant(context, previous, 8);
        await Use(await Put<StartFlurry>(), false, 10, 10); // floor + chain
        Check(Floor() == 0, "floor survived the second hit");
        await PowerCmd.Apply<StrengthPower>(context, body, 2, body, null);
        await RuleFloorPower.Grant(context, previous, 8);
        await RuleFloorPower.Grant(context, previous, 10);
        await RuleFloorPower.Grant(context, previous, 8);
        var copy = previous.CreateClone();
        await CardPileCmd.Add(copy, PileType.Hand, skipVisuals: true);
        await Use(copy, false, 5, 5);
        await Use(await Put<StartFlurry>(), true, 5, 5);
        await Use(await Put<StartStoneSkin>(), false);
        Check(Floor() == 10, "regrant stacked or an ineligible play spent the floor");
        var combined = await Put<StartFlurry>();
        var panel = CombatSmokeCheck.DisplayCard(combined, PileType.Hand).Text;
        Check(panel.Contains("16") && !panel.Contains('{'), "floor + two links + Strength on hand card: " + panel);
        await Use(combined, false, 16, 16);
        Check(Floor() == 0, "combined floor persisted");

        // The parent forbids a second physical immortal. Retrieve and upgrade the real one.
        var big = await Put<DaGu>();
        await Use(big, false, 12);
        Check(Floor() == 8, "Big spent its own grant");
        await RuleFloorPower.Grant(context, big, 13); // high enough to affect Big itself
        await CardPileCmd.Add(big, PileType.Hand, skipVisuals: true);
        CardCmd.Upgrade(big);
        await Use(big, false, 17); // 13 + 2 chain + 2 Strength, before refreshing to 10
        Check(Floor() == 10, "second Big must replace the spent floor, not keep or add to it");
        await Use(await Put<StartFlurry>(), false, 12, 12); // Strength only
        Check(Floor() == 0, "upgraded Big was not spent");

        // Reverse the order of all three powers. Neither late bonus may be counted twice.
        await PowerCmd.Remove<RuleChainPower>(body);
        await PowerCmd.Remove<StrengthPower>(body);
        await RuleFloorPower.Grant(context, big, 8);
        await PowerCmd.Apply<StrengthPower>(context, body, 2, body, null);
        await PowerCmd.Apply<RuleChainPower>(context, body, 2, body, null);
        var last = await Put<StartFlurry>(plus: true);
        await Use(last, false, 12, 12);
        await PowerCmd.Remove<StrengthPower>(body);
        GD.Print("[CombatCheck] Rule floor: max grant, Strength and links in both orders, Big 8 → 13 → 10 passed");

        // Supply neutral draws so a reshuffle cannot masquerade as recovery. A newer
        // discarded skill must not hide the last Attack; the exact upgraded object matters.
        for (var i = 0; i < 15; i++) await Put<StartStoneSkin>(PileType.Draw);
        await RuleFloorPower.Grant(context, big, 8);
        await Use(await Put<StartStoneSkin>(), false);
        await Use(await Put<HengGu>(), false);
        Check(body.GetPower<LuDaoDaoHenPower>()?.Amount == 2 && body.HasPower<RuleEchoPower>(), "Heng did not grant both powers");
        await PowerCmd.Apply<RuleEchoPower>(context, body, 1, body, null);
        Check(body.GetPower<RuleEchoPower>()?.Amount == 1 && last.Pile == state.DiscardPile && Floor() == 8,
            "Echo stacked, retrieved early or spent the pending floor");
        await CombatSmokeCheck.NextPlayerTurn(player, combat);
        Check(Floor() == 0 && last.Pile == state.Hand && last.IsUpgraded &&
            state.Hand.Cards.Count(c => c.Type == CardType.Attack) == 1, "expiry or first recovery");
        await Use(last, false, 8, 8); // upgraded 4 + two links, unaffected by the skill, Power or turn

        for (var i = state.Hand.Cards.Count; i < CardPile.MaxCardsInHand; i++) await Put<StartStoneSkin>();
        foreach (var held in state.Hand.Cards) held.AddKeyword(CardKeyword.Retain);
        var discard = state.DiscardPile.Cards.ToArray();
        await CombatSmokeCheck.NextPlayerTurn(player, combat);
        Check(state.Hand.Cards.Count == CardPile.MaxCardsInHand && state.DiscardPile.Cards.SequenceEqual(discard),
            "a full hand lost or moved the discarded attack");
        await CardPileCmd.RemoveFromCombat(state.Hand.Cards.ToArray(), skipVisuals: true);
        await CombatSmokeCheck.NextPlayerTurn(player, combat);
        Check(last.Pile == state.Hand && state.Hand.Cards.Count(c => c.Type == CardType.Attack) == 1,
            "Echo failed to resume after a full hand");
        await PowerCmd.Apply<RuleChainPower>(context, body, 1, body, null);
        Preview(last, 13); // 4 + three links at the new Amount of 3
        var raised = body.GetPower<RuleChainPower>()!.HoverTips.OfType<HoverTip>().First().Description;
        Check(raised.Contains('9'), "chain tooltip did not follow the raised Amount: " + raised);

        await CardPileCmd.RemoveFromCombat(state.AllCards.ToArray(), skipVisuals: true);
        var skill = await Put<StartStoneSkin>(PileType.Discard);
        for (var i = 0; i < 8; i++) await Put<StartStoneSkin>(PileType.Draw);
        await CombatSmokeCheck.NextPlayerTurn(player, combat);
        Check(skill.Pile == state.DiscardPile && state.Hand.Cards.Count == 5, "empty attack pool retrieved a skill or drew extra");
        await PowerCmd.Remove<RuleChainPower>(body);
        await PowerCmd.Apply<RuleChainPower>(context, body, 2, body, null);
        await Use(await Put<StartFlurry>(), false, 3, 3); // no seeding from previous turns
        Check(player.Deck.Cards.SequenceEqual(deck), "combat changed the permanent deck");
        GD.Print("[CombatCheck] Rule Echo: original upgraded card, no stacking, full hand, no attack, chain carry and floor expiry passed");
    }
}
#endif
