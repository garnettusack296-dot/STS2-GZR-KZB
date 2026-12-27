#if COMBAT_CHECK
using Godot;
using GZR_KZB.Cards;
using GZR_KZB.Powers;
using GZR_KZB.Recipes;
using GZR_KZB.Shazhao;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Combat.History.Entries;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Encounters.Mocks;
using MegaCrit.Sts2.Core.Runs;

namespace GZR_KZB.Core;

internal static class LightMovesCheck
{
    private static void Recipes(Player player)
    {
        var registered = ExtensionRecipeRegistry.ResolveAll();
        var pool = player.Character.CardPool.AllCards.ToArray();
        static CardModel Plus(CardModel printed)
        {
            var card = printed.ToMutable();
            card.UpgradeInternal(silent: true);
            card.FinalizeUpgradeInternal();
            return card;
        }
        void Verify(ExtensionRecipeRelicBase recipe, CardModel move, CardModel first, CardModel second)
        {
            bool Matches(params CardModel[] cards) => ExtensionRecipeCraftSystem.CanMatchIngredients(recipe.Ingredients, [.. cards], 0);
            var aux = Plus(ModelDb.Card<LvYaoGu>());
            if (registered.Count(r => r.Id == recipe.Id) != 1 || recipe.RewardCard.Id != move.Id ||
                !pool.Contains(move) || !move.Tags.Contains(GuZhenRenTags.GuangDao) || MainDaoResonanceSystem.IsStandardDroppableCard(move) ||
                move.CanBeGeneratedInCombat || move.CanBeGeneratedByModifiers || recipe.Ingredients.Count != 2 ||
                !Matches(first, aux) || !Matches(aux, second) || Matches(Plus(first)) || Matches(first, second) ||
                Matches(ModelDb.Card<HuiGuang>(), aux) || Matches(first, Plus(ModelDb.Card<StartBeam>())) ||
                Matches(first, Plus(ModelDb.Card<TieShouGu>())) || Matches(first, Plus(move)))
                throw new InvalidOperationException($"Light moves: {recipe.Id} registration, pool or ingredients");
        }
        Verify(ModelDb.Relic<RecipeBaiHongLueYing>(), ModelDb.Card<BaiHongLueYing>(), ModelDb.Card<DaoGuangGu>(), ModelDb.Card<GuangHongGu>());
        Verify(ModelDb.Relic<RecipeWanXiangLiuGuang>(), ModelDb.Card<WanXiangLiuGuang>(), ModelDb.Card<Gu.GuangGu>(), ModelDb.Card<BaoYueGuangWangGu>());
    }

    internal static async Task Run(Player player, CombatState combat, RunState run)
    {
        Recipes(player);
        var ctx = new ThrowingPlayerChoiceContext();
        var deck = player.Deck.Cards.ToArray();
        var body = player.Creature;
        var state = player.PlayerCombatState!;
        var enemy = combat.Enemies.Single();
        int Stacks<T>() where T : PowerModel => body.GetPower<T>()?.Amount ?? 0;
        void Check(bool ok, string reason)
        {
            if (!ok) throw new InvalidOperationException($"Light moves: {reason}; round={combat.RoundNumber}, hand={state.Hand.Cards.Count}, " +
                $"energy={state.Energy}, shine={Stacks<ShanYaoPower>()}, sun={Stacks<RiGuangPower>()}, marks={Stacks<GuangDaoDaoHenPower>()}");
        }
        async Task<T> Put<T>(PileType pile = PileType.Hand, bool plus = false) where T : CardModel
        {
            var card = combat.CreateCard<T>(player);
            if (plus) { card.UpgradeInternal(silent: true); card.FinalizeUpgradeInternal(); }
            await CardPileCmd.Add(card, pile, CardPilePosition.Bottom, skipVisuals: true);
            Check(card.Pile?.Type == pile && card.IsUpgraded == plus, "place " + card.Id);
            return card;
        }
        async Task Deal(int draws, bool first = false)
        {
            if (!first)
            {
                combat = await CombatSmokeCheck.EnterEncounter<MockMonsterEncounter>(run);
                body = player.Creature;
                state = player.PlayerCombatState!;
                enemy = combat.Enemies.Single();
            }
            Check(combat.Encounter is MockMonsterEncounter && state.Energy == 3 && body.Block == 0 && player.Deck.Cards.SequenceEqual(deck) &&
                Stacks<RainbowReturnPower>() == 0 && Stacks<PrismaticPower>() == 0 && Stacks<ShanYaoPower>() == 0 &&
                Stacks<GuangDaoDaoHenPower>() == 0 && Stacks<RiGuangPower>() == 0 && Stacks<TaiChuGuangPower>() == 0, "carryover");
            await CardPileCmd.RemoveFromCombat(state.AllCards.ToArray(), skipVisuals: true);
            for (var i = 0; i < draws; i++) await Put<StartStoneSkin>(PileType.Draw);
        }
        void Preview(CardModel card, int hit)
        {
            card.UpdateDynamicVarPreview(CardPreviewMode.Normal, null, card.DynamicVars);
            var hand = card.DynamicVars.Damage.PreviewValue;
            card.UpdateDynamicVarPreview(CardPreviewMode.Normal, enemy, card.DynamicVars);
            var targeted = card.DynamicVars.Damage.PreviewValue;
            Check(hand == hit && targeted == hit, $"{card.Id} preview {hand}/{targeted}, expected {hit}");
        }
        async Task Use(CardModel card, int? cost, int draws = 0, params int[] hits)
        {
            if (card.Pile == null) await CardPileCmd.Add(card, PileType.Hand, skipVisuals: true);
            var target = card.TargetType == TargetType.AnyEnemy ? enemy : null;
            Check(card.Pile == state.Hand && card.CanPlayTargeting(target), "unplayable " + card.Id);
            if (hits.Length > 0) Preview(card, hits[0]);
            ResourceInfo paid = default;
            if (cost != null)
            {
                var before = state.Energy;
                var (energy, stars) = await card.SpendResources();
                Check(energy == cost && state.Energy == before - cost, $"{card.Id} spent {energy}, expected {cost}");
                paid = new ResourceInfo { EnergySpent = energy, EnergyValue = energy, StarsSpent = stars, StarValue = stars };
            }
            var history = CombatManager.Instance.History;
            var start = history.Entries.Count();
            await card.OnPlayWrapper(ctx, target, cost == null, paid, true).WaitAsync(TimeSpan.FromSeconds(4));
            var events = history.Entries.Skip(start).ToArray();
            var actual = events.OfType<DamageReceivedEntry>().Where(e => e.Receiver == enemy).Select(e => e.Result.TotalDamage).ToArray();
            var drawn = events.OfType<CardDrawnEntry>().Count();
            Check(state.PlayPile.IsEmpty && !events.OfType<CardGeneratedEntry>().Any() && drawn == draws && actual.SequenceEqual(hits),
                $"{card.Id}: expected {draws} draws [{string.Join(',', hits)}], got {drawn} [{string.Join(',', actual)}], generation or stalled play");
        }

        // Without White Rainbow a normal skill does nothing. Returning Light skips a newer skill
        // and takes the last attack even off-path, not the earlier Light attack.
        await Deal(0, first: true);
        var older = await Put<DaoGuangGu>();
        await Use(older, 1, 0, 6, 6);
        await Use(await Put<StartStoneSkin>(), 1);
        Check(older.Pile == state.DiscardPile && state.Hand.IsEmpty, "recovered without White Rainbow");
        var recent = await Put<StartFlurry>(PileType.Discard, plus: true);
        await Put<StartStoneSkin>(PileType.Discard);
        await Use(await Put<HuiGuang>(), 1);
        Check(body.Block == 15 && Stacks<ShanYaoPower>() == 1 && older.Pile == state.DiscardPile &&
            state.Hand.Cards.Single() == recent && recent.IsUpgraded && recent.EnergyCost.GetResolved() == 1, "last attack, 8 Block or Shine");

        await Deal(16);
        await PlayerCmd.GainEnergy(16, player);
        await Use(await Put<BaiHongLueYing>(), 1);
        await Use(await Put<BaiHongLueYing>(plus: true), 0);
        Check(Stacks<RainbowReturnPower>() == 1, "White Rainbow stacked");
        var blade = await Put<DaoGuangGu>();
        var guard = await Put<StartStoneSkin>();
        await Use(blade, 1, 0, 6, 6);
        await Use(await Put<StartStoneSkin>(), null);
        await Use(guard.CreateClone(), 1);
        Check(blade.Pile == state.DiscardPile, "auto or copied skill returned the attack");
        await Use(await Put<StartCharge>(), null, 0, 7);
        guard.BaseReplayCount = 1;
        await Use(guard, 1);
        Check(state.Hand.Cards.SequenceEqual([blade]) && blade.EnergyCost.GetResolved() == 1, "interrupted pair, duplicate or discounted return");
        await Use(blade.CreateClone(), 1, 0, 6, 6);
        await Use(await Put<DaoGuangGu>(), null, 0, 6, 6);
        var decoy = await Put<StartCharge>();
        await Use(decoy, null, 0, 7);
        blade.BaseReplayCount = 1;
        await Use(blade, 1, 1, 6, 6, 6, 6);
        blade.BaseReplayCount = 0;
        await Use(await Put<StartStoneSkin>(), 1);
        Check(state.Hand.Cards.Where(c => c.Type == CardType.Attack).SequenceEqual([blade]) && blade.EnergyCost.GetResolved() == 1,
            "second pair in the same turn or replay lost the original attack");
        await Use(blade, 1, 1, 6, 6);
        var block = body.Block;
        await Use(await Put<HuiGuang>(), 1);
        Check(body.Block == block + 8 && Stacks<ShanYaoPower>() == 1 && decoy.Pile == state.DiscardPile &&
            state.Hand.Cards.Where(c => c.Type == CardType.Attack).SequenceEqual([blade]) && blade.EnergyCost.GetResolved() == 1,
            "Returning Light and White Rainbow recovered twice or fell back to an older attack");
        await Use(blade, 1, 1, 9, 9);
        var breaker = await Put<StartCharge>();
        await Use(breaker, 1, 0, 7);
        await Use(await Put<StartStoneSkin>(), 1);
        Check(blade.Pile == state.DiscardPile && breaker.Pile == state.DiscardPile, "ignored an intervening manual attack");
        var gone = await Put<YueMangGu>();
        await Use(gone, 1, 0, 14);
        await CardPileCmd.Add(gone, PileType.Exhaust, skipVisuals: true);
        await Use(await Put<StartStoneSkin>(), 1);
        Check(gone.Pile == state.ExhaustPile && state.Hand.Cards.All(c => c.Type != CardType.Attack), "retrieved outside discard or substituted another card");
        GD.Print("[CombatCheck] Light moves: both recipes, original-cost return, manual adjacency, replay draw and shared recovery passed");

        var late = await Put<YueMangGu>();
        await Use(late, 1, 0, 14);
        await CombatSmokeCheck.NextPlayerTurn(player, combat);
        await Use(state.Hand.Cards.OfType<StartStoneSkin>().First(), 1);
        Check(late.Pile == state.DiscardPile, "cross-turn return");
        var full = await Put<YueMangGu>(plus: true);
        await Use(full, 1, 0, 18);
        for (var i = state.Hand.Cards.Count; i < CardPile.MaxCardsInHand - 1; i++) await Put<StartStoneSkin>();
        var discard = state.DiscardPile.Cards.ToArray();
        await Use(await Put<StartBud>(), 0, 1); // The skill's draw fills its own slot before the recovery.
        Check(state.Hand.Cards.Count == CardPile.MaxCardsInHand && state.DiscardPile.Cards.SequenceEqual(discard), "full hand disturbed discard");
        await Use(state.Hand.Cards.OfType<StartStoneSkin>().First(), 1);
        Check(full.Pile == state.DiscardPile, "deferred a missed return to the next skill");
        GD.Print("[CombatCheck] Light moves: no cross-turn pair, overflow or delayed return passed");

        // Hold one printed 4x2 off-path attack through the changes to catch stale previews.
        await Deal(0);
        await PlayerCmd.GainEnergy(10, player);
        var flurry = await Put<StartFlurry>(plus: true);
        var tags = flurry.Tags.ToArray();
        await ShanYaoPower.Apply(ctx, body, 1, body, null);
        await Use(await Put<StartFlurry>(plus: true), 1, 0, 4, 4);
        Check(Stacks<ShanYaoPower>() == 1, "off-path attack consumed Shine without Prismatic");
        await Use(await Put<DaoGuangGu>(), 1, 0, 9, 9);
        Check(Stacks<ShanYaoPower>() == 0, "native attack did not consume Shine");
        Preview(flurry, 4);
        await Use(await Put<WanXiangLiuGuang>(), 2);
        Check(Stacks<PrismaticPower>() == 1 && Stacks<ShanYaoPower>() == 1, "installation");
        Preview(flurry, 6);
        await PowerCmd.Apply<GuangDaoDaoHenPower>(ctx, body, 2, body, null);
        Preview(flurry, 6);
        Check(flurry.Tags.SequenceEqual(tags) && !GuZhenRenTagRules.HasEffectiveTag(flurry, GuZhenRenTags.GuangDao) &&
            Stacks<ShanYaoPower>() == 1, "preview converted the card or spent Shine");
        await Use(flurry, 1, 0, 6, 6);
        Check(Stacks<ShanYaoPower>() == 0 && flurry.Tags.SequenceEqual(tags), "off-path multi-hit did not consume exactly once");
        await Use(await Put<StartFlurry>(plus: true), 1, 0, 4, 4);
        await Use(await Put<WanXiangLiuGuang>(plus: true), 1);
        Check(Stacks<PrismaticPower>() == 1 && Stacks<ShanYaoPower>() == 1, "duplicate passive or missing immediate Shine");
        await ShanYaoPower.Apply(ctx, body, 1, body, null);
        await PowerCmd.Apply<RiGuangPower>(ctx, body, 2, body, null);
        await Use(await Put<StartFlurry>(plus: true), 1, 0, 8, 8);
        Check(Stacks<RiGuangPower>() == 1 && Stacks<ShanYaoPower>() == 2, "Sun spent per hit or failed to protect both stacks");
        await Use(await Put<DaoGuangGu>(), 1, 0, 15, 15); // 6 x (1 + 100% Shine + 50% Light marks), native only.
        Check(Stacks<RiGuangPower>() == 0 && Stacks<ShanYaoPower>() == 2, "native Sun consumed twice");
        await Use(await Put<StartFlurry>(plus: true), 1, 0, 8, 8);
        Check(Stacks<ShanYaoPower>() == 0 && Stacks<GuangDaoDaoHenPower>() == 2, "spent Shine one layer at a time or consumed marks");
        GD.Print("[CombatCheck] Prismatic: preview 4 -> 6, cross-path 8x2 vs native 15x2, Sun 2 -> 1 -> 0 passed");

        await Deal(0);
        await Use(await Put<WanXiangLiuGuang>(plus: true), 1);
        Check(Stacks<PrismaticPower>() == 1 && Stacks<ShanYaoPower>() == 1, "upgraded installation");
        await PowerCmd.Apply<RiGuangPower>(ctx, body, 1, body, null);
        await PowerCmd.Apply<TaiChuGuangPower>(ctx, body, 1, body, null);
        await Use(await Put<StartFlurry>(plus: true), 1, 0, 6, 6);
        await Use(await Put<DaoGuangGu>(), 1, 0, 9, 9);
        Check(Stacks<RiGuangPower>() == 1 && Stacks<ShanYaoPower>() == 1 && player.Deck.Cards.SequenceEqual(deck),
            "Primordial Light must precede Sun on both paths; deck changed");
        GD.Print("[CombatCheck] Prismatic: upgraded cost, Primordial Light over Sun and permanent deck passed");
    }
}
#endif
