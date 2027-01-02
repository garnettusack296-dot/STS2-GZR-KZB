using System.Collections;
using System.Reflection;
using GZR_KZB.Recipes;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.RelicPools;
using MegaCrit.Sts2.Core.Random;

namespace GZR_KZB.Core;

internal static partial class YellowMarket
{
    internal sealed record Goods(int Slot, CardModel? Card, RelicModel? Relic, int Price, bool Sold);

    private static Func<IReadOnlyList<RelicModel>> AllRecipes = null!;
    private static Func<CardModel, bool> Excluded = null!;
    // Sorting, pricing and the scales all use the same canonical, unweighted
    // catalogue. Resolve it after model registration, not during Entry.Init.
    private static readonly Lazy<Dictionary<ModelId, RelicModel>> Recipes = new(() =>
        (AllRecipes?.Invoke() ?? ModelDb.AllRelics.ToArray()).Where(IsRecipe)
            .DistinctBy(r => r.Id).ToDictionary(r => r.Id));
    private const BindingFlags Members = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private static readonly PropertyInfo? NativeSlots = typeof(Parent.Relics.AbstractRecipeRelic).GetProperty("Ingredients", Members);
    private static readonly MethodInfo? NativeMatch = ParentMod.FindType("Systems.RecipeIngredient")?
        .GetMethod("Matches", Members, [typeof(CardModel)]);

    private static IEnumerable<Func<CardModel, bool>> Materials(RelicModel recipe)
    {
        if (recipe is ExtensionRecipeRelicBase ext) return ext.Ingredients.Select(i => i.Matches);
        if (recipe is Parent.Relics.AbstractRecipeRelic && NativeMatch != null &&
            NativeSlots?.GetValue(recipe) is IEnumerable slots)
            return slots.Cast<object>().Select(s => NativeMatch.CreateDelegate<Func<CardModel, bool>>(s));
        return [];
    }

    // Both parents print rank zero on most finished moves. Grade a recipe by
    // its printed requirements, NEVER by the buyer's cards or translated title.
    // Explicit cases include alternative cores and upgraded-only requirements.
    private static readonly Lazy<HashSet<ModelId>> ImmortalRecipes = new(() =>
    {
        var gu = ModelDb.AllCards.OfType<GuZhenRenCardTemplate>()
            .Where(c => c is not (AbstractGuWuCard or AbstractXuYingCard or AbstractShaZhaoCard)).ToArray();
        var immortal = gu.Where(c => c.Rank >= 6).Cast<CardModel>().ToArray();
        var mortal = gu.Where(c => c.Rank < 6).Cast<CardModel>().ToArray();
        return Recipes.Value.Values.Where(r => r is RecipeSanQiGuiLai or RecipeGuiHaiQiZong or RecipeQianJie or
            RecipeImmortalGhostHand or RecipeSanXiHouXian or RecipeHouHuanWuQiong or RecipeXueYunJinDao ||
            Materials(r).Any(matches => immortal.Any(matches) && !mortal.Any(matches))).Select(r => r.Id).ToHashSet();
    });

    internal static bool IsImmortalRecipe(RelicModel relic) => IsRecipe(relic) && ImmortalRecipes.Value.Contains(relic.Id);
    private static bool IsRecipe(RelicModel relic) => relic is ExtensionRecipeRelicBase or Parent.Relics.AbstractRecipeRelic;

    private static string ShopKey(Player p)
    {
        var run = p.RunState;
        // The coordinate is serialized; ActFloor is reconstructed later on load.
        return run.CurrentMapCoord is { } coord
            ? FormattableString.Invariant($"GZR_KZB.yellow.{run.CurrentActIndex}.{coord.col}.{coord.row}")
            : FormattableString.Invariant($"GZR_KZB.yellow.{run.CurrentActIndex}.floor.{run.ActFloor}");
    }

    // The rug and remote flash sales share an unweighted, stable catalogue.
    // GetPossibleCards would remove owned immortals before the roll; check
    // uniqueness at checkout instead so deck changes can't reroll a listing.
    internal static CardModel[] Catalogue(Player p) => !Ready ? [] :
        p.Character.CardPool.GetUnlockedCards(p.UnlockState, p.RunState.CardMultiplayerConstraint)
            .Where(c => c is GuZhenRenCardTemplate { Rank: > 0 } and not (AbstractGuWuCard or AbstractXuYingCard or FangWeiGu) &&
                c.IsCanonical && MainDaoResonanceSystem.IsStandardDroppableCard(c) &&
                !MainDaoResonanceSystem.IsPermanentMeal(c) && !Excluded(c))
            .DistinctBy(c => c.Id).OrderBy(c => c.Id.Entry, StringComparer.Ordinal).ToArray();

    internal static IReadOnlyList<Goods> Stock(Player p)
    {
        if (!AtShop(p)) return [];
        var session = For(p);
        var key = ShopKey(p);
        if (session.Shop == key) return session.Shelf;
        if (ReadAccount(p) is not { } account) return [];

        // GetUnownedRecipes applies resonance; RelicFactory pulls from the actual bag.
        var cards = Catalogue(p);
        var relics = ModelDb.RelicPool<SharedRelicPool>().GetUnlockedRelics(p.UnlockState)
            .Concat(p.Character.RelicPool.GetUnlockedRelics(p.UnlockState))
            .Where(r => !IsRecipe(r) && r.IsAllowedInShops &&
                r.Rarity is RelicRarity.Common or RelicRarity.Uncommon or RelicRarity.Rare)
            // Xi Xi / Hu Ang are domain lessons, not tradeable general recipes.
            .Concat(Recipes.Value.Values.Where(r => r is not (RecipeXiXi or RecipeHuAng))).DistinctBy(r => r.Id)
            .OrderBy(r => r.Id.Entry, StringComparer.Ordinal).ToArray();

        // Browsing is read-only. Until the first transaction, the deterministic
        // pool order and independent seed are enough to reconstruct this shop.
        session.Shelf = account.Shop == key ? Restore(account.Shelf, cards, relics) :
            Roll(new Rng(p.RunState.Rng.Seed, key), cards, relics);
        session.Shop = key;
        return session.Shelf;
    }

    private static IReadOnlyList<Goods> Restore(Listing[] listings, CardModel[] cards, RelicModel[] relics)
    {
        var shelf = new List<Goods>(10);
        for (int i = 0; i < listings.Length; i++)
        {
            var row = listings[i];
            if (row.Slot != i || row.Slot >= 10 || row.Price <= 0 || row.Card != null && row.Relic != null) return [];
            var card = row.Card == null ? null : Array.Find(cards, c => c.Id.Entry == row.Card);
            var relic = row.Relic == null ? null : Array.Find(relics, r => r.Id.Entry == row.Relic);
            // A removed mod/model must never turn into a buyable map or cause a reroll.
            if (row.Card != null && card == null || row.Relic != null && relic == null) continue;
            shelf.Add(new Goods(row.Slot, card, relic, row.Price, row.Sold));
        }
        return shelf.AsReadOnly();
    }

    private static IReadOnlyList<Goods> Roll(Rng rng, CardModel[] cards, RelicModel[] relics)
    {
        var recipes = relics.Where(IsRecipe).ToArray();
        var mortal = cards.Where(c => !MainDaoResonanceSystem.IsUniqueImmortalGu(c)).ToList();
        var immortal = cards.Where(MainDaoResonanceSystem.IsUniqueImmortalGu).ToList();
        var scrolls = recipes.Where(r => !IsImmortalRecipe(r)).ToList();
        var highScrolls = recipes.Where(IsImmortalRecipe).ToList();
        var common = relics.Where(r => r.Rarity == RelicRarity.Common).ToList();
        var uncommon = relics.Where(r => r.Rarity == RelicRarity.Uncommon).ToList();
        var rare = relics.Where(r => r.Rarity == RelicRarity.Rare).ToList();
        var shelf = new Goods[10];
        for (int i = 0; i < shelf.Length; i++)
        {
            // A single category roll per slot; no path quotas, pity or rerolls.
            // A depleted small pool can repeat a design, but never bypass uniqueness.
            Goods Draw<T>(List<T> pool, int min, int max) where T : AbstractModel
            {
                if (pool.Count == 0) return new Goods(i, null, null, 60, false);
                var index = rng.NextInt(pool.Count);
                var model = pool[index];
                if (pool.Count > 1) pool.RemoveAt(index);
                return new Goods(i, model as CardModel, model as RelicModel, rng.NextInt(min, max + 1), false);
            }
            shelf[i] = rng.NextInt(100) switch
            {
                < 30 => Draw(mortal, 35, 80),
                < 45 => Draw(immortal, 100, 220),
                < 60 => Draw(scrolls, 70, 110),
                < 70 => Draw(highScrolls, 120, 200),
                < 82 => Draw(common, 110, 160),
                < 90 => Draw(uncommon, 160, 220),
                < 95 => Draw(rare, 230, 320),
                _ => new Goods(i, null, null, 60, false)
            };
        }
        return Array.AsReadOnly(shelf);
    }

    private static Account WithShop(Player p, Account account)
    {
        if (account.Shop == ShopKey(p)) return account;
        var items = Stock(p);
        return account with
        {
            Shop = ShopKey(p),
            Shelf = items.Select(g => new Listing(g.Slot, g.Card?.Id.Entry, g.Relic?.Id.Entry, g.Price, g.Sold)).ToArray()
        };
    }
}
