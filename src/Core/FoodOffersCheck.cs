#if COMBAT_CHECK
using Godot;
using GZR_KZB.Cards;
using GZR_KZB.Recipes;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Acts;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Unlocks;

namespace GZR_KZB.Core;

// Measure opportunities, not kills, player choices or win rate. Restricted pools
// and pre-rolled edge cases below are separate from the 64 unrestricted trials.
internal static class FoodOffersCheck
{
    private const int Seeds = 64;
    private const int Rooms = 6;

    private static void Check(bool ok, string detail)
    {
        if (!ok) throw new InvalidOperationException("FoodOffers: " + detail);
    }

    private static bool Meal(CardModel c) => c is ChiKu or ChiKui or ChiJi or Gu.ChiLi;
    private static bool Food(CardModel c) => GuZhenRenTagRules.HasEffectiveTag(c, GuZhenRenTags.ShiDao);

    private static (Player, RunState) Trial(string seed, bool luck = false)
    {
        var p = Player.CreateForNewRun<FangYuanCharacter>(UnlockState.all, 1);
        var run = RunState.CreateForTest([p], [ModelDb.Act<Overgrowth>()], seed: seed);
        CardModel vital = luck ? ModelDb.Card<HongYunGu>() : ModelDb.Card<QiXiangJiuChong>();
        p.Deck.AddInternal(run.CreateCard(vital, p), silent: true);
        Check(MainDaoResonanceSystem.GetPlayerMainDaoTags(p)?.SetEquals(vital.Tags) == true, "unexpected path " + seed);
        return (p, run);
    }

    private static void Pools()
    {
        var (food, _) = Trial("FOOD-POOLS");
        var (luck, _) = Trial("FOOD-LUCK", luck: true);
        var room = CardCreationOptions.ForRoom(food, RoomType.Monster).GetPossibleCards(food).ToArray();
        var meals = room.Where(Meal).DistinctBy(c => c.Id).ToArray();
        Check(meals.Length == 4 && meals.All(c => c.Rarity == CardRarity.Rare) && !room.Any(c => c is Gu.ChiXin),
            "expected four natural Rare finishers and no killer move");
        var natural = CardFactory.CreateForReward(food, 4, CardCreationOptions.ForRoom(food, RoomType.Monster).WithFilter(Meal)).ToArray();
        Check(natural.Length == 4 && natural.All(r => !r.HasBeenModified) &&
            meals.Select(c => c.Id).ToHashSet().SetEquals(natural.Select(r => r.Card.Id)), "missing natural Rare");
        Check(!CardFactory.CreateForReward(food, 3, CardCreationOptions.ForRoom(food, RoomType.Monster)
            .WithFilter(c => c is AbstractBenMingGuCard or Gu.ChiXin)).Any(), "padded empty pool");

        var taste = ModelDb.Card<PinChang>();
        Check(room.Contains(taste) && taste.Rarity == CardRarity.Common && taste.Type == CardType.Skill &&
            MainDaoResonanceSystem.GetCandidates(food, [.. meals, taste], [GuZhenRenTags.ShiDao], []) is [PinChang],
            "Food candidates must keep Tasting, not permanent growth");
        Check(MainDaoResonanceSystem.GetCandidates(luck, [.. meals, ModelDb.Card<MingYunGu>()], [GuZhenRenTags.YunDao], []) is [MingYunGu],
            "Luck must keep its own rare without forcing ChiJi");

        // Pre-roll the exact adversarial slots; do not depend on drawing a rare in six fights.
        static void Unchanged(Player p, CardModel first, CardModel second, CardModel alternative)
        {
            var options = CardCreationOptions.ForRoom(p, RoomType.Monster)
                .WithFilter(c => c.Id == first.Id || c.Id == second.Id || c.Id == alternative.Id);
            IEnumerable<CardCreationResult> roll = [new(p.RunState.CreateCard(first, p)), new(p.RunState.CreateCard(second, p))];
            MainDaoResonanceSystem.CreateForRewardPostfix(p, 2, options, ref roll);
            Check(roll.All(r => !r.HasBeenModified), $"bad replacement {first.Id}/{second.Id} with {alternative.Id}");
        }
        Unchanged(food, ModelDb.Card<ChaYunGu>(), ModelDb.Card<YinYunGu>(), ModelDb.Card<SiWeiJiuChong>());
        Unchanged(luck, ModelDb.Card<ChiKu>(), ModelDb.Card<Gu.ChiLi>(), ModelDb.Card<MingYunGu>());
        Unchanged(luck, ModelDb.Card<MuMeiGu>(), ModelDb.Card<CaoMuJieBingGu>(), ModelDb.Card<ChiJi>());

        foreach (var p in new[] { food, luck })
        {
            var tags = MainDaoResonanceSystem.GetPlayerMainDaoTags(p)!;
            Check(MainDaoResonanceSystem.GetCandidates(p, meals, tags, [], CardType.Attack, CardRarity.Rare).Count == 0 &&
                MainDaoResonanceSystem.GetCandidates(p, meals, tags, [], null, CardRarity.Rare).Count == 0, "merchant candidates");
            CardModel[] stock = [.. meals, ModelDb.Card<CaoMuJieBingGu>()];
            var attack = CardFactory.CreateForMerchant(p, stock, [], CardType.Attack);
            var rare = CardFactory.CreateForMerchant(p, stock, [attack.Card.CanonicalInstance], CardRarity.Rare);
            Check(!attack.HasBeenModified && !rare.HasBeenModified && attack.Card.Id != rare.Card.Id, "merchant swap or duplicate");
        }
    }

    private static void Recipes()
    {
        var (p, run) = Trial("FOOD-RECIPES");
        var feast = ModelDb.Relic<RecipeTunShiTianDi>();
        var heart = ModelDb.Relic<Parent.Relics.RecipeChiXin>();
        var wood = ModelDb.Relic<RecipeGuMuQiuLong>();
        List<RelicModel> Prioritize(params RelicModel[] source)
        {
            var options = source.ToList();
            MainDaoResonanceSystem.GetUnownedRecipesPostfix(p, ref options);
            return options;
        }
        Check(Prioritize(wood, feast).SequenceEqual([wood, feast]) && Prioritize(wood, feast, heart).SequenceEqual([heart]),
            "no core: keep natural drops or prioritize another Food recipe");
        foreach (var card in new CardModel[] { run.CreateCard<FangWeiGu>(p), run.CreateCard<FanDaiCaoGu>(p) })
        {
            card.UpgradeInternal(silent: true);
            card.FinalizeUpgradeInternal();
            p.Deck.AddInternal(card, silent: true);
        }
        Check(ExtensionRecipeCraftSystem.CanMatchIngredients(feast.Ingredients, [.. p.Deck.Cards], 0) &&
            Prioritize(wood, feast).SequenceEqual([wood, feast]), "wildcard allows crafting, not priority");
        foreach (var core in new CardModel[] { run.CreateCard<ChiKu>(p), run.CreateCard<ChiKui>(p) })
        {
            p.Deck.AddInternal(core, silent: true);
            Check(Prioritize(wood, feast, heart).SequenceEqual([feast, heart]), "missing core priority " + core.Id);
            p.Deck.RemoveInternal(core, silent: true);
        }
    }

    internal static void Run()
    {
        Check(ModSettingsPage.EnableMainDaoCardResonance && ModSettingsPage.EnableMainDaoRecipePriority &&
            ModSettingsPage.PreferredTag() == null, "need auto path, card resonance and recipe priority");
        Pools();
        Recipes();
        int mealRuns = 0, naturalMeals = 0, mealSwaps = 0, swaps = 0;
        int common = 0, uncommon = 0, supply = 0, suppliedRuns = 0, tasteRuns = 0;
        for (int seed = 0; seed < Seeds; seed++)
        {
            var (p, run) = Trial($"FOOD-{seed:D3}");
            bool sawMeal = false, supplied = false, tasted = false;
            for (int n = 1; n <= Rooms; n++)
            {
                run.ActFloor = n;
                var roll = CardFactory.CreateForReward(p, 3, CardCreationOptions.ForRoom(p, RoomType.Monster)).ToArray();
                Check(roll.Length == 3 && roll.DistinctBy(r => r.Card.Id).Count() == 3 &&
                    !roll.Any(r => r.Card is AbstractBenMingGuCard or AbstractShaZhaoCard), $"invalid offer {seed}:{n}");
                var edits = roll.Where(r => r.HasBeenModified).ToArray();
                mealSwaps += edits.Count(r => Meal(r.Card) || Meal(r.originalCard));
                Check(edits.Length <= 1 && edits.All(r => !roll.Any(x => Food(x.originalCard)) && Food(r.Card) &&
                    r.originalCard is not FangWeiGu &&
                    r.Card.Rarity == r.originalCard.Rarity && r.Card.IsUpgraded == r.originalCard.IsUpgraded), $"invalid swap {seed}:{n}");
                swaps += edits.Length;
                naturalMeals += roll.Count(r => Meal(r.originalCard));
                sawMeal |= roll.Any(r => Meal(r.Card));
                tasted |= roll.Any(r => r.Card is PinChang);
                var choices = roll.Select(r => r.Card).Where(Food).ToArray();
                bool white = choices.Any(c => c.Rarity == CardRarity.Common);
                bool blue = choices.Any(c => c.Rarity == CardRarity.Uncommon);
                if (white) common++;
                if (blue) uncommon++;
                if (white || blue) { supply++; supplied = true; }
                // Take a finisher if offered, else the first Food card. No reroll or shop.
                var pick = choices.FirstOrDefault(Meal) ?? choices.FirstOrDefault();
                if (pick != null) p.Deck.AddInternal(pick, silent: true);
            }
            if (sawMeal) mealRuns++;
            if (supplied) suppliedRuns++;
            if (tasted) tasteRuns++;
        }
        GD.Print($"[CombatCheck] FoodOffers: {ParentMod.Id} FOOD-000..063 rooms=MMMMMM groups={Seeds * Rooms} " +
            $"mealRuns={mealRuns}/{Seeds} naturalMeals={naturalMeals} mealSwaps={mealSwaps} swaps={swaps} commonGroups={common} " +
            $"uncommonGroups={uncommon} supplyGroups={supply} supplyRuns={suppliedRuns}/{Seeds} tasteRuns={tasteRuns}/{Seeds}");
        Check(mealSwaps == 0, "permanent finisher added or removed by resonance");
        Check(swaps > 0 && common > 0 && uncommon > 0, "missing regular Food supply or resonance");
        CrucibleCheck.Run();
    }
}
#endif
