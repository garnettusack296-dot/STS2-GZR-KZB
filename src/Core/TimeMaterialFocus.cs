using GZR_KZB.Cards;
using GZR_KZB.Recipes;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;

namespace GZR_KZB.Core;

// Score only legal, same-rarity candidates supplied by the original picker. In
// particular a second formula for the same core does not double its weight.
internal sealed class TimeMaterialFocus
{
    private readonly HashSet<ModelId> _owned;
    private readonly HashSet<ModelId> _wanted = [];
    private readonly bool _hasAttack;
    private static readonly Lazy<Dictionary<ModelId, HashSet<ModelId>>> Cores = new(FindCores);

    private static Dictionary<ModelId, HashSet<ModelId>> FindCores()
    {
        var result = new Dictionary<ModelId, HashSet<ModelId>>();
        var formulas = ExtensionRecipeRegistry.ResolveAll().OfType<ZhouDaoRecipeRelicBase>().ToArray();
        // Resolve first-slot predicates once, without adding previews to any run.
        foreach (var card in ModelDb.AllCards.OfType<GuZhenRenCardTemplate>())
        {
            if (card.GetType().Assembly != typeof(Entry).Assembly || !MainDaoResonanceSystem.IsStandardDroppableCard(card) ||
                !GuZhenRenTagRules.HasEffectiveTag(card, GuZhenRenTags.ZhouDao)) continue;
            var preview = card.ToMutable();
            if (preview.IsUpgradable) { preview.UpgradeInternal(silent: true); preview.FinalizeUpgradeInternal(); }
            foreach (var recipe in formulas.Where(r => r.Ingredients[0].Matches(preview)))
            {
                if (!result.TryGetValue(recipe.Id, out var ids)) result.Add(recipe.Id, ids = []);
                ids.Add(card.Id);
            }
        }
        // Both installed parents require an upgraded Shi Zhen for Future Self.
        result[ModelDb.Relic<Parent.Relics.RecipeWeiLaiShen>().Id] = [ModelDb.Card<ShiZhen>().Id];
        return result;
    }

    internal TimeMaterialFocus(Player player)
    {
        var deck = player.Deck.Cards;
        _owned = deck.Select(c => c.Id).ToHashSet();
        _hasAttack = deck.Any(c => c.Type == CardType.Attack && c is not (AbstractBenMingGuCard or AbstractShaZhaoCard or OpeningCard) &&
            GuZhenRenTagRules.HasEffectiveTag(c, GuZhenRenTags.ZhouDao));
        foreach (var relic in player.Relics)
        {
            if (!Cores.Value.TryGetValue(relic.Id, out var ids) || relic.IsUsedUp || ids.Overlaps(_owned)) continue;
            if (relic is ZhouDaoRecipeRelicBase recipe &&
                ExtensionRecipeCraftSystem.CanMatchIngredients(recipe.Ingredients, deck.ToList(), 0)) continue;
            _wanted.UnionWith(ids);
        }
    }

    internal int Weight(CardModel card)
    {
        if (_owned.Contains(card.Id)) return 1;
        if (card is KeGu && !_hasAttack) return 18;
        if (_wanted.Contains(card.Id)) return 12;
        if (card.Rarity == CardRarity.Rare && Cores.Value.Values.Any(ids => ids.Contains(card.Id))) return 6;
        return 3;
    }

    internal void WeightPool(List<CardModel> pool)
    {
        // Preserve the base pool's multiplicity and use a single existing RNG draw.
        var count = pool.Count;
        for (int i = 0; i < count; i++)
        {
            var candidate = pool[i];
            var weight = Weight(candidate);
            for (var ticket = 1; ticket < weight; ticket++) pool.Add(candidate);
        }
    }

    internal static bool Enabled(Player player, HashSet<CardTag> tags) =>
        player.RunState.Players.Count == 1 && tags.SetEquals([GuZhenRenTags.ZhouDao]) && ModSettingsPage.EnableTimeMaterials;
}
