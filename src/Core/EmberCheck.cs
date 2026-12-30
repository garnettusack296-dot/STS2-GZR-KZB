#if COMBAT_CHECK
using Godot;
using GZR_KZB.Cards;
using GZR_KZB.Powers;
using GZR_KZB.Shazhao;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Combat.History.Entries;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Encounters.Mocks;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Runs;

namespace GZR_KZB.Core;

internal static class EmberCheck
{
    internal static async Task Run(Player player, CombatState combat, RunState run)
    {
        var ctx = new ThrowingPlayerChoiceContext();
        var state = player.PlayerCombatState!;
        var deck = player.Deck.Cards.ToArray();
        var history = CombatManager.Instance.History;
        var rng = run.Rng.CombatCardGeneration;
        void Check(bool ok, string reason)
        {
            if (!ok) throw new InvalidOperationException($"Ember: {reason}; turn={combat.RoundNumber}, " +
                $"hand={state.Hand.Cards.Count}, exhaust={state.ExhaustPile.Cards.Count}, energy={state.Energy}");
        }
        async Task<T> Put<T>(PileType pile = PileType.Hand) where T : CardModel
        {
            var card = combat.CreateCard<T>(player);
            await CardPileCmd.Add(card, pile, skipVisuals: true);
            Check(card.Pile?.Type == pile, "place " + card.Id);
            return card;
        }
        async Task Play(CardModel card, int cost)
        {
            Check(card.Pile == state.Hand && card.CanPlayTargeting(null), "unplayable " + card.Id);
            var before = state.Energy;
            var (energy, stars) = await card.SpendResources();
            Check(energy == cost && state.Energy == before - cost, $"{card.Id} paid {energy}, expected {cost}");
            var paid = new ResourceInfo { EnergySpent = energy, EnergyValue = energy, StarsSpent = stars, StarValue = stars };
            await card.OnPlayWrapper(ctx, null, false, paid, true).WaitAsync(TimeSpan.FromSeconds(4));
        }
        async Task<CardModel> Burn(CardModel source, Func<Task> action, PileType? destination = PileType.Hand)
        {
            var pool = CombatGuPool.Candidates(player);
            Check(pool.Length > 0, "empty Gu pool");
            var control = new Rng(rng.ToSerializable());
            var expected = pool[control.NextInt(pool.Length)];
            var start = history.Entries.Count();
            await action();
            var events = history.Entries.Skip(start).ToArray();
            var generated = events.OfType<CardGeneratedEntry>().ToArray();
            Check(source.Pile == state.ExhaustPile && events.OfType<CardExhaustedEntry>().Single().Card == source &&
                generated.Length == 1 && generated[0].Creator == player, $"{source.Id} generated {generated.Length}");
            var card = generated[0].Card;
            Check(card.Owner == player && card.Id == expected.Id && card != source && !card.IsUpgraded &&
                (destination == null || card.Pile?.Type == destination) && state.AllCards.Contains(card) &&
                (card.EnergyCost.CostsX || card.EnergyCost.GetWithModifiers(CostModifiers.Local) == expected.EnergyCost.Canonical) &&
                new Rng(rng.ToSerializable()).NextFloat() == control.NextFloat() && player.Deck.Cards.SequenceEqual(deck),
                $"{source.Id} yielded {card.Id} in {card.Pile?.Type}, expected {expected.Id} at full cost, one RNG roll");
            return card;
        }

        await CardPileCmd.RemoveFromCombat(state.AllCards.ToArray(), skipVisuals: true);
        var initial = history.Entries.Count();
        for (var i = 0; i < 2; i++)
        {
            state.ResetEnergy();
            var move = await Put<XinJinHuoChuan>();
            Check(move.Type == CardType.Power && move.Tags.Contains(GuZhenRenTags.YanDao) && move.EnergyCost.Canonical == 3 &&
                !move.IsUpgradable && move.MaxUpgradeLevel == 0 && !move.CanBeGeneratedInCombat && !move.CanBeGeneratedByModifiers,
                "wrong Fire move, cost or upgrade rules");
            await Play(move, 3);
            Check(player.Creature.GetPower<XinJinHuoChuanPower>()?.Amount == 1, "missing or stacked power");
        }
        await CardCmd.Discard(ctx, await Put<StartStoneSkin>());
        Check(!history.Entries.Skip(initial).OfType<CardGeneratedEntry>().Any(), "ordinary play or discard generated Gu");

        var token = await Put<YuYiToken>();
        var replacement = await Burn(token, () => Play(token, 0));
        await Burn(replacement, () => CardCmd.Exhaust(ctx, replacement, skipVisuals: true));
        var basic = await Put<StartStoneSkin>();
        await Burn(basic, () => CardCmd.Exhaust(ctx, basic, skipVisuals: true));

        // Exhaust outside the hand so that the native overflow rule, not a freed slot, applies.
        while (state.Hand.Cards.Count < CardPile.MaxCardsInHand) await Put<StartStoneSkin>();
        var spare = await Put<StartStoneSkin>(PileType.Draw);
        await Burn(spare, () => CardCmd.Exhaust(ctx, spare, skipVisuals: true), PileType.Discard);

        await CardPileCmd.RemoveFromCombat(state.AllCards.ToArray(), skipVisuals: true);
        for (var i = 0; i < 5; i++) await Put<StartStoneSkin>(PileType.Draw);
        var ethereal = await Put<ShunXiToken>();
        var last = await Burn(ethereal, () => CombatSmokeCheck.NextPlayerTurn(player, combat), destination: null);
        await CombatSmokeCheck.EnterEncounter<MockMonsterEncounter>(run);
        Check(!player.Creature.HasPower<XinJinHuoChuanPower>() && !player.PlayerCombatState!.AllCards.Contains(last) &&
            player.Deck.Cards.SequenceEqual(deck), "power or generated Gu survived combat");
        GD.Print("[CombatCheck] Ember: 3 Energy, no upgrade/stack, self, generated, hand, overflow, Ethereal and combat reset passed");
    }
}
#endif
