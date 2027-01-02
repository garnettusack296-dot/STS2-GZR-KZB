#if COMBAT_CHECK
using Godot;
using GZR_KZB.Cards;
using GZR_KZB.Recipes;
using GZR_KZB.Shazhao;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.TestSupport;

namespace GZR_KZB.Core;

internal static class ThreeQiRecipeCheck
{
    private static void Check(bool ok, string reason)
    {
        if (!ok) throw new InvalidOperationException("Three Qi recipe: " + reason);
    }

    internal static async Task Run(Player player, RunState run)
    {
        var model = ExtensionRecipeRegistry.ResolveAll().OfType<RecipeSanQiGuiLai>().Single();
        var move = model.RewardCard;
        var slots = model.Ingredients;
        Check(move is SanQiGuiLai { Rank: 8 } && slots.Count == 4 && model.CanAssemble(player), "registration or duplicate gate");
        var tian = run.CreateCard<TianQiXianGu>(player);
        var di = run.CreateCard<DiQiXianGu>(player);
        var ren = run.CreateCard<RenQiXianGu>(player);
        var aux = run.CreateCard<QiJiaGu>(player);
        CardModel[] materials = [tian, di, ren, aux];
        var wild = run.CreateCard<FangWeiGu>(player);
        wild.UpgradeInternal(silent: true);
        wild.FinalizeUpgradeInternal();

        bool Match(params CardModel[] cards) => ExtensionRecipeCraftSystem.CanMatchIngredients(slots, [.. cards], 0);
        Check(Match(aux, ren, di, tian) && !Match(tian, di, ren, tian) &&
            Match(tian, di, ren, ModelDb.Card<TianQiXianGu>().ToMutable()), "physical copies or deck order");
        var joined = ModelDb.Card<GuiHaiQiZong>();
        for (var i = 0; i < slots.Count; ++i)
        {
            var missing = materials.Where((_, j) => j != i).ToArray();
            Check(slots[i].Matches(materials[i]) && !Match(missing) && !Match([.. missing, wild]) &&
                !Match([.. missing, joined]), "missing or substituted slot " + i);
        }
        Check(!Match(tian, di, ren, ModelDb.Card<StartQiFist>()) && !Match(tian, di, ren, ModelDb.Card<XiaoJiaZiQiGu>()) &&
            !Match(tian, di, ren, ModelDb.Card<LongQiFragment>()) && !Match(tian, di, ren, ModelDb.Card<JieXianGu>()) &&
            !Match(tian, di, ren, move), "non-Gu auxiliary");
        var old = ModelDb.Relic<RecipeGuiHaiQiZong>().Ingredients;
        Check(ExtensionRecipeCraftSystem.CanMatchIngredients(old, [tian, wild], 0), "old wildcard route lost");

        var recipe = (RecipeSanQiGuiLai)model.ToMutable();
        player.AddRelicInternal(recipe, silent: true);
        foreach (var card in materials.Take(3).Append(wild)) player.Deck.AddInternal(card, silent: true);
        bool Ready() => ExtensionRecipeCraftSystem.GetCraftableRecipes(player).Contains(recipe);
        Check(!Ready() && Pilgrimage.Missing(player).Any(m => m.Move is SanQiGuiLai &&
            m.Material is QiJiaGu { IsUpgraded: false }), "wildcard hid the missing Gu");
        player.Deck.AddInternal(aux, silent: true);
        Check(Ready() && !Pilgrimage.Missing(player).Any(m => m.Move is SanQiGuiLai), "unupgraded auxiliary not accepted");

        var before = player.Deck.Cards.ToArray();
        var selector = new TestCardSelector();
        using var choices = CardSelectorStack.SetTestSelector(selector);
        selector.PrepareToSelect(new[] { move });
        foreach (var card in materials.Take(3)) selector.PrepareToSelect(new[] { card });
        // Back out of all four slots, then close the recipe grid itself.
        for (var i = 0; i <= slots.Count; ++i) selector.PrepareToSelect(Array.Empty<CardModel>());
        Check(!await ExtensionRecipeCraftSystem.TryCraft(player) && !recipe.IsCrafted && Ready() &&
            player.Deck.Cards.SequenceEqual(before), "cancel consumed cards or the recipe");

        selector.PrepareToSelect(new[] { move });
        foreach (var card in materials) selector.PrepareToSelect(new[] { card });
        Check(await ExtensionRecipeCraftSystem.TryCraft(player) && recipe.IsCrafted && !model.CanAssemble(player) &&
            player.Deck.Cards.OfType<SanQiGuiLai>().Count() == 1 &&
            player.Deck.Cards.Where(c => c is not SanQiGuiLai).SequenceEqual(before.Except(materials)),
            "expected exactly four payments, one move and the wildcard untouched");
        GD.Print("[CombatCheck] Three Qi recipe: four distinct Gu, substitutes, missing hints, back and craft passed");
    }
}
#endif
