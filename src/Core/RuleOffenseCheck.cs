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
using MegaCrit.Sts2.Core.ValueProps;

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
                // The game retains fractions in PreviewValue, but displays its integer ShownValue.
                Check(card.DynamicVars.Damage.ToString() == perHit.ToString(),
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

        // A Power neither interrupts Combo nor consumes a hit. Enlarge applies to
        // the attack after Strength and Combo, including auto-plays and replays.
        await PowerCmd.Apply<StrengthPower>(context, body, 2, body, null);
        var big = await Put<DaGu>();
        var energy = state.Energy;
        big.BaseReplayCount = 1;
        await Use(big, false);
        Check(big.Type == CardType.Power && state.Energy == energy - 1 && big.Pile == null &&
            body.GetPowerAmount<RuleFloorPower>() == 1, "Big: cost, destination or duplicate");
        var combined = await Put<StartFlurry>();
        combined.UpdateDynamicVarPreview(CardPreviewMode.Normal, null, combined.DynamicVars);
        Check(combined.DynamicVars.Damage.PreviewValue == 9.1m, "Enlarge must multiply the full 3+2+2");
        combined.BaseReplayCount = 1;
        await Use(combined, false, 9, 9, 6, 6); // (3+2+2)*1.3 then (3+2)*1.3
        var copy = previous.CreateClone();
        await CardPileCmd.Add(copy, PileType.Hand, skipVisuals: true);
        await Use(copy, false, 6, 6);
        await Use(await Put<StartFlurry>(), true, 6, 6);
        await Use(await Put<StartFlurry>(), false, 11, 11); // (3+2+4)*1.3
        var hpBefore = enemy.CurrentHp;
        await CreatureCmd.Damage(context, enemy, 10, ValueProp.Unpowered, body);
        Check(hpBefore - enemy.CurrentHp == 10, "Enlarge affected non-attack damage");
        await PowerCmd.Remove<RuleChainPower>(body);
        await PowerCmd.Remove<StrengthPower>(body);
        await CombatSmokeCheck.NextPlayerTurn(player, combat);
        await CardPileCmd.RemoveFromCombat(state.AllCards.ToArray(), skipVisuals: true);
        await PlayerCmd.GainEnergy(20, player);
        Check(body.HasPower<RuleFloorPower>(), "Enlarge expired on turn change");
        await Use(await Put<StartFlurry>(plus: true), false, 5, 5);
        await PowerCmd.Remove<RuleFloorPower>(body);
        await Use(await Put<StartFlurry>(), false, 3, 3);
        await PowerCmd.Apply<RuleChainPower>(context, body, 2, body, null);
        var last = await Put<StartFlurry>(plus: true);
        await Use(last, false, 6, 6);
        GD.Print("[CombatCheck] Enlarge: +30% after Strength and Combo, copies, replay, indirect damage and next turn passed");

        // Supply neutral draws so a reshuffle cannot masquerade as recovery. A newer
        // discarded skill must not hide the last Attack; the exact upgraded object matters.
        for (var i = 0; i < 15; i++) await Put<StartStoneSkin>(PileType.Draw);
        await Use(await Put<StartStoneSkin>(), false);
        await Use(await Put<HengGu>(), false);
        Check(body.GetPower<LuDaoDaoHenPower>()?.Amount == 2 && body.HasPower<RuleEchoPower>(), "Heng did not grant both powers");
        await PowerCmd.Apply<RuleEchoPower>(context, body, 1, body, null);
        Check(body.GetPower<RuleEchoPower>()?.Amount == 1 && last.Pile == state.DiscardPile,
            "Echo stacked or retrieved early");
        await CombatSmokeCheck.NextPlayerTurn(player, combat);
        Check(last.Pile == state.Hand && last.IsUpgraded &&
            state.Hand.Cards.Count(c => c.Type == CardType.Attack) == 1, "first recovery");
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
        GD.Print("[CombatCheck] Rule Echo: original upgraded card, no stacking, full hand, no attack and chain carry passed");
    }
}
#endif
