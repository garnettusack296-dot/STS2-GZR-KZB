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
using MegaCrit.Sts2.Core.Models.Monsters;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.ValueProps;
using Strike = MegaCrit.Sts2.Core.Models.Cards.StrikeIronclad;

namespace GZR_KZB.Core;

internal static class RefineMovesCheck
{
    private static void Check(bool ok, string detail)
    {
        if (!ok) throw new InvalidOperationException("Refine moves: " + detail);
    }

    private static void Recipes(Player player, RunState run)
    {
        ExtensionRecipeRelicBase[] recipes =
        [
            ModelDb.Relic<RecipeJingMianDianMang>(), ModelDb.Relic<RecipeLongXingBingXue>(),
            ModelDb.Relic<RecipeMenLeiShiGu>(), ModelDb.Relic<RecipeSiHaiJieZhun>(),
            ModelDb.Relic<RecipeYingXue>(), ModelDb.Relic<RecipeTuiYiBuHaiKuoTianKong>()
        ];
        var pool = player.Character.CardPool.AllCards.OfType<RefiningCard>().Where(MainDaoResonanceSystem.IsStandardDroppableCard).ToArray();
        var aux = run.CreateCard<DingHuoGu>(player);
        aux.UpgradeInternal(silent: true);
        aux.FinalizeUpgradeInternal();
        Check(recipes.Select(r => r.RewardCard.Id).Distinct().Count() == 6, "duplicate recipe output");
        foreach (var recipe in recipes)
        {
            var parts = recipe.Ingredients;
            Check(parts.Count == 2 && recipe.RewardCard.Tags.First() == ExpansionDaoTags.LianDao, "slots or path: " + recipe.Id);
            var cores = pool.Where(parts[0].Matches).DistinctBy(c => c.Id).ToArray();
            Check(cores.Length == 2 && cores.Any(c => c.Rarity == CardRarity.Common) &&
                parts[1].Matches(aux) && !parts[1].Matches(ModelDb.Card<DingHuoGu>()) && !parts[1].Matches(recipe.RewardCard),
                "expected two regular cores including a common, and an upgraded auxiliary: " + recipe.Id);
        }
    }

    internal static async Task Run(Player player, CombatState combat, RunState run)
    {
        var deck = player.Deck.Cards.ToArray();
        Recipes(player, run);
        var context = new ThrowingPlayerChoiceContext();
        var state = player.PlayerCombatState!;
        var body = player.Creature;
        var enemy = combat.Enemies.Single();
        var other = await CreatureCmd.Add<BigDummy>(combat);
        await CreatureCmd.SetCurrentHp(enemy, 200);
        await CreatureCmd.SetCurrentHp(other, 200);
        int Stacks<T>() where T : PowerModel => body.GetPower<T>()?.Amount ?? 0;
        static int Draws() => CombatManager.Instance.History.Entries.OfType<CardDrawnEntry>().Count();

        async Task<CardModel> Put<T>(PileType pile, bool plus = false) where T : CardModel
        {
            var card = combat.CreateCard<T>(player);
            if (plus) { card.UpgradeInternal(silent: true); card.FinalizeUpgradeInternal(); }
            await CardPileCmd.Add(card, pile, CardPilePosition.Top, skipVisuals: true);
            return card;
        }

        async Task<CardModel> Play<T>(int cost, bool plus = false, CardModel? held = null) where T : CardModel
        {
            var card = held ?? await Put<T>(PileType.Hand, plus);
            var target = card.TargetType == TargetType.AnyEnemy ? enemy : null;
            Check(card is T && card.Pile == state.Hand && card.CanPlayTargeting(target) && card.IsUpgraded == plus,
                $"cannot play {card.Id} at {state.Energy} energy, plus={plus}");
            var before = state.Energy;
            var (energy, stars) = await card.SpendResources();
            Check(energy == cost && state.Energy == before - cost, $"{card.Id} spent {energy} instead of {cost}");
            var paid = new ResourceInfo { EnergySpent = energy, EnergyValue = energy, StarsSpent = stars, StarValue = stars };
            await card.OnPlayWrapper(context, target, false, paid, skipCardPileVisuals: true).WaitAsync(TimeSpan.FromSeconds(4));
            var exhaust = card is YingXue or SiHaiJieZhun or TuiYiBuHaiKuoTianKong or RefinementToken;
            Check(card.Pile?.Type == (exhaust ? PileType.Exhaust : PileType.Discard), $"{card.Id} went to {card.Pile?.Type}");
            return card;
        }

        // Neutral draws keep reshuffles from making an incorrect recovery look successful.
        await CardPileCmd.RemoveFromCombat(state.AllCards.ToArray(), skipVisuals: true);
        for (var i = 0; i < 24; i++) await Put<Strike>(PileType.Draw);
        var draws = Draws();
        await Play<YingXue>(0);
        Check(Draws() == draws + 2 && state.Hand.Cards.Count == 2, "empty discard must still draw two");
        // Insert at the top in reverse so the last two entries are deliberately ineligible.
        var offPath = await Put<Strike>(PileType.Discard);
        var sameName = await Put<YingXue>(PileType.Discard);
        var recent = await Put<FengMo>(PileType.Discard);
        var older = await Put<CuiHuoGu>(PileType.Discard, plus: true);
        await Play<YingXue>(0, plus: true);
        Check(recent.Pile == state.Hand && recent.IsUpgraded && older.Pile?.Type == PileType.Discard &&
            sameName.Pile?.Type == PileType.Discard && offPath.Pile?.Type == PileType.Discard && Draws() == draws + 5,
            "recovery order, same-name exclusion, upgrade or three actual draws");
        await Play<YingXue>(0);
        Check(older.Pile == state.Hand && older.CurrentUpgradeLevel == 1 && sameName.Pile?.Type == PileType.Discard &&
            Draws() == draws + 7, "already upgraded recovery");
        GD.Print("[CombatCheck] Refine moves: six regular-core recipes; empty, mixed and upgraded recovery passed");

        foreach (var card in state.Hand.Cards.ToArray()) await CardPileCmd.Add(card, PileType.Draw, skipVisuals: true);
        state.ResetEnergy();
        var baseEnergy = state.Energy;
        await PlayerCmd.GainEnergy(7, player);
        Check(Refine.Heat(body) == 0 && Refine.Marks(body) == 0, "expected a cold furnace");
        // No fixture fire, marks, or products: both batches must come from the moves themselves.
        await Play<MenLeiShiGu>(2);
        Check(combat.Enemies.All(e => e.CurrentHp == 179) && Refine.Heat(body) == 1, "cold drum: 3 x 7 to each enemy");
        await Play<MenLeiShiGu>(2);
        Check(combat.Enemies.All(e => e.CurrentHp == 158) && Refine.Heat(body) == 2 && !state.Hand.Cards.Any(),
            "one Heat must not pay the fourth hit early");
        await Play<MenLeiShiGu>(2, plus: true);
        Check(combat.Enemies.All(e => e.CurrentHp == 126) && Refine.Heat(body) == 0 && state.Hand.Cards.Single() is ChiRenToken,
            "two Heat must pay 4 x 8 and forge exactly one Blade");
        await CreatureCmd.GainBlock(enemy, 20, ValueProp.Unpowered, null);
        await Play<JingMianDianMang>(1);
        Check(enemy.Block == 0 && enemy.CurrentHp == 119 && Refine.Heat(body) == 1, "grind 12 of 20, then 3 x 5");
        await Play<JingMianDianMang>(1, plus: true);
        Check(enemy.CurrentHp == 101 && other.CurrentHp == 126 && Refine.Heat(body) == 2, "unblocked 3 x 6 must stay single-target");
        var block = body.Block;
        await Play<LongXingBingXue>(1);
        Check(body.Block == block + 12 && Stacks<BlockNextTurnPower>() == 8 && Refine.Heat(body) == 0 &&
            state.Hand.Cards.Count == 2 && state.Hand.Cards.OfType<YuYiToken>().Count() == 1, "ice guard or skill batch");
        var retreat = await Play<TuiYiBuHaiKuoTianKong>(1);
        Check(retreat.CanonicalKeywords.Contains(CardKeyword.Retain) && Refine.Marks(body) == 2 &&
            Stacks<EnergyNextTurnPower>() == 2 && Stacks<DrawCardsNextTurnPower>() == 2, "retreat timing");
        await Play<ChiRenToken>(0, held: state.Hand.Cards.OfType<ChiRenToken>().Single());
        await Play<YuYiToken>(0, held: state.Hand.Cards.OfType<YuYiToken>().Single());
        Check(enemy.CurrentHp == 91 && body.Block == block + 21 && Refine.Heat(body) == 0 && !state.Hand.Cards.Any(),
            "held products must use the new marks (10 damage, 9 Block) without feeding the furnace");
        GD.Print("[CombatCheck] Refine moves: 0/1/2 Heat, multi-target drums, armor and both self-forged products passed");

        draws = Draws();
        await CombatSmokeCheck.NextPlayerTurn(player, combat);
        Check(body.Block == 8 && state.Energy == baseEnergy + 2 && Draws() == draws + 7 && Refine.Marks(body) == 2,
            $"turn two: Block={body.Block}, energy={state.Energy}, draws={Draws() - draws}");
        var guard = await Play<LongXingBingXue>(1, plus: true);
        Check(body.Block == 24 && Stacks<BlockNextTurnPower>() == 8 && Refine.Heat(body) == 1, "cold upgraded ice guard");
        // Add one mark at a time to check the exact 3/4 threshold without changing turns.
        await Refine.Mark(context, guard, 1);
        await Play<SiHaiJieZhun>(1);
        Check(Refine.Marks(body) == 3 && Stacks<StrengthPower>() == 0 && combat.Enemies.All(e =>
            e.GetPower<WeakPower>()?.Amount == 2 && e.GetPower<VulnerablePower>()?.Amount == 2), "three-mark suppression");
        await Refine.Mark(context, guard, 1);
        await Play<SiHaiJieZhun>(1, plus: true);
        Check(Refine.Marks(body) == 4 && Stacks<StrengthPower>() == 2 && combat.Enemies.All(e =>
            e.GetPower<WeakPower>()?.Amount == 5 && e.GetPower<VulnerablePower>()?.Amount == 5), "four-mark suppression");
        await Play<TuiYiBuHaiKuoTianKong>(1, plus: true);
        Check(Stacks<LianDaoHenPower>() == 5 && Stacks<EnergyNextTurnPower>() == 2 && Stacks<DrawCardsNextTurnPower>() == 3,
            "retreat failed to cap 4 + 2 at five or upgrade its draw");
        draws = Draws();
        await CombatSmokeCheck.NextPlayerTurn(player, combat);
        Check(body.Block == 8 && state.Energy == baseEnergy + 2 && Draws() == draws + 8 && player.Deck.Cards.SequenceEqual(deck),
            $"turn three or deck leak: Block={body.Block}, energy={state.Energy}, draws={Draws() - draws}");
        GD.Print("[CombatCheck] Refine moves: six paid base/upgraded moves, 3/4/5 marks, next-turn guard, energy and draws passed");
    }
}
#endif
