using GZR_KZB.Cards;
using GZR_KZB.Recipes;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;

namespace GZR_KZB.Core;

// Only score legal replacements. A Vital Gu, a killer move or a furnace product
// should not make the deck look as though it already has regular attacks/Block.
internal sealed class RefiningFocus
{
    private readonly bool _hasAttack;
    private readonly bool _hasBlock;
    private readonly List<ExtensionRecipeIngredient> _missing = [];

    internal static bool Enabled(HashSet<CardTag> tags) =>
        tags.Count == 1 && tags.Contains(ExpansionDaoTags.LianDao);

    internal RefiningFocus(Player player)
    {
        var deck = player.Deck.Cards;
        foreach (var card in deck.OfType<RefiningCard>())
        {
            if (!MainDaoResonanceSystem.IsStandardDroppableCard(card)) continue;
            _hasAttack |= card.Type == CardType.Attack;
            _hasBlock |= card.GainsBlock;
        }

        foreach (var recipe in ExtensionRecipeCraftSystem.GetAvailableRecipes(player))
        {
            // Printed first tag = recipe family. Revolving Heavenly Light resonates
            // via its second tag, but its ingredients remain in the Gu Worm group.
            if (recipe.RewardCard.Tags.FirstOrDefault() != ExpansionDaoTags.LianDao) continue;
            // PathRecipe accepts either unupgraded core. Only the separate auxiliary
            // must be upgraded. A ready wildcard combination needs no more help.
            var core = recipe.Ingredients[0];
            if (deck.Any(core.Matches) ||
                ExtensionRecipeCraftSystem.CanMatchIngredients(recipe.Ingredients, deck.ToList(), 0)) continue;
            _missing.Add(core);
        }
    }

    internal int Weight(CardModel card)
    {
        if (card is not RefiningCard || !MainDaoResonanceSystem.IsStandardDroppableCard(card)) return 0;
        var starter = (!_hasAttack && card.Type == CardType.Attack) || (!_hasBlock && card.GainsBlock);
        // Each bonus applies once even when several formulas share a core.
        return 1 + (starter ? 4 : 0) + (_missing.Any(core => core.Matches(card)) ? 7 : 0);
    }

    internal void WeightPool(List<CardModel> pool)
    {
        var count = pool.Count;
        for (var i = 0; i < count; i++)
        {
            var card = pool[i];
            var weight = Weight(card);
            for (var ticket = 1; ticket < weight; ticket++) pool.Add(card);
        }
    }
}
