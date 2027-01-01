using System.Reflection;
using Godot;
using GZR_KZB.Core;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Saves;
using STS2RitsuLib;
using STS2RitsuLib.Patching.Core;
using STS2RitsuLib.Patching.Models;
using STS2RitsuLib.Scaffolding.Content;

namespace GZR_KZB.Recipes;

/// <summary>
/// Registry + Harmony drop bridge for GZR_KZB ShaZhao recipes.
/// Appends all registered extension recipes into GuZhenRen's ShaZhaoRecipeDropSystem.GetAllRecipes().
/// </summary>
public static class ExtensionRecipeRegistry
{
    private static readonly List<Func<RelicModel>> RecipeFactories = [];
    private static bool _initialized;

    public static void Initialize()
    {
        if (_initialized)
        {
            return;
        }

        _initialized = true;
        var patcher = RitsuLibFramework.CreatePatcher(Entry.ModId, "extension-shazhao-recipes");
        patcher.RegisterPatch<ShaZhaoRecipeDropSystemBridgePatch>();
        patcher.PatchAll();
        RecipeRowBridge.Initialize();
#if MY_GUZHENREN
        KaiCampfireBridge.Initialize();
#endif
        Entry.Logger.Info("ExtensionRecipeRegistry initialized.");
    }

    public static void Register<TRecipe>() where TRecipe : ExtensionRecipeRelicBase
    {
        RecipeFactories.Add(static () => ModelDb.Relic<TRecipe>());
    }

    internal static IReadOnlyList<RelicModel> ResolveAll()
    {
        var result = new List<RelicModel>(RecipeFactories.Count);
        foreach (var factory in RecipeFactories)
        {
            try
            {
                result.Add(factory());
            }
            catch (Exception ex)
            {
                Entry.Logger.Warn($"Failed to resolve extension recipe: {ex.Message}");
            }
        }

        return result;
    }
}

internal sealed class ShaZhaoRecipeDropSystemBridgePatch : IPatchMethod
{
    public static string PatchId => "gzr_kzb_shazhao_recipe_drop_bridge";
    public static string Description => "Append GZR_KZB ShaZhao recipes to GuZhenRen's combat recipe drop pool";
    public static bool IsCritical => false;

    public static ModPatchTarget[] GetTargets()
    {
        var dropSystemType = ParentMod.FindType("Systems.ShaZhaoRecipeDropSystem");
        if (dropSystemType is null)
        {
            Entry.Logger.Warn($"Could not find {ParentMod.Id}.Systems.ShaZhaoRecipeDropSystem for recipe drop bridge.");
            return [];
        }

        return [new(dropSystemType, "GetAllRecipes", Type.EmptyTypes)];
    }

    public static void Postfix(ref IReadOnlyList<RelicModel> __result)
    {
        var extra = ExtensionRecipeRegistry.ResolveAll();
        if (extra.Count == 0)
        {
            return;
        }

        var merged = new List<RelicModel>(__result.Count + extra.Count);
        merged.AddRange(__result);
        merged.AddRange(extra);
        __result = merged;
    }
}

public static class ExtensionRecipeCraftSystem
{
    // The parent mod distinguishes synthesis from ordinary Vital Gu removal (an HP penalty).
    private static readonly Func<IDisposable>? EnterSynthesis = typeof(AbstractBenMingGuCard)
        .GetMethod("EnterSynthesisScope", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public, Type.EmptyTypes)
        ?.CreateDelegate<Func<IDisposable>>();

    public static IEnumerable<ExtensionRecipeRelicBase> GetAvailableRecipes(Player player) =>
        player.Relics
            .OfType<ExtensionRecipeRelicBase>()
            .Where(r => !r.IsCrafted && !r.IsMelted && r.CanAssemble(player));

    public static IEnumerable<ExtensionRecipeRelicBase> GetCraftableRecipes(Player player) =>
        GetAvailableRecipes(player).Where(r => CanCraft(player, r));

    public static async Task<bool> TryCraft(Player player)
    {
        ExtensionRecipeRelicBase? recipe = null;
        var selectedIngredients = new List<CardModel>();
        while (true)
        {
            if (recipe == null)
            {
                var recipes = GetCraftableRecipes(player).ToList();
                if (recipes.Count == 0 || player.Creature.IsDead) return false;
                recipe = await SelectRecipe(player, recipes);
                if (recipe == null) return false;
            }
            int index = selectedIngredients.Count;
            if (index == recipe.Ingredients.Count) break;
            var ingredient = recipe.Ingredients[index];
            // Do not offer a wildcard or an upgraded core needed by a later slot.
            var remaining = player.Deck.Cards.Except(selectedIngredients).ToList();
            var allowed = remaining.Where(card => CanSelect(recipe.Ingredients, remaining, index, card)).ToHashSet();
            if (allowed.Count == 0) return false;
            var selection = await CardSelectCmd.FromDeckGeneric(player, CampSelection.Prefs(ingredient.Prompt), allowed.Contains);

            var selected = selection.FirstOrDefault();
            if (selected is null)
            {
                if (index == 0) recipe = null;
                else selectedIngredients.RemoveAt(index - 1);
                continue;
            }
            if (!allowed.Contains(selected)) return false;
            selectedIngredients.Add(selected);
        }

        // The owner, domain or deck may have changed while the picker was open.
        if (!GetAvailableRecipes(player).Contains(recipe) ||
            selectedIngredients.Where((card, i) => !player.Deck.Cards.Contains(card) ||
                !MatchesIngredient(recipe.Ingredients[i], card)).Any())
        {
            return false;
        }

        var reward = player.RunState.CreateCard(recipe.RewardCard, player);
        reward.FloorAddedToDeck = player.RunState.TotalFloor;

        var result = await CardPileCmd.Add(
            reward,
            PileType.Deck,
            CardPilePosition.Bottom,
            recipe,
            false);

        if (!result.success)
        {
            Entry.Logger.Error($"Failed to add crafted ShaZhao {reward.Id.Entry} to deck.");
            return false;
        }

        // A rejected reward must not consume either material or mark the card seen.
        await ConsumeIngredients(selectedIngredients);
        if (LocalContext.IsMe(player)) SaveManager.Instance.MarkCardAsSeen(reward);
        if (!player.DiscoveredCards.Contains(reward.Id)) player.DiscoveredCards.Add(reward.Id);
        result.cardAdded.Pile?.InvokeCardAddFinished();
        recipe.IsCrafted = true;
        recipe.Flash();
        CardCmd.PreviewCardPileAdd([result], 2f);
        return true;
    }

    internal static async Task ConsumeIngredients(IReadOnlyList<CardModel> ingredients)
    {
        using var scope = EnterSynthesis?.Invoke();
        foreach (var ingredient in ingredients)
            await CardPileCmd.RemoveFromDeck(ingredient, showPreview: false);
    }

    private static async Task<ExtensionRecipeRelicBase?> SelectRecipe(
        Player player,
        IReadOnlyList<ExtensionRecipeRelicBase> recipes)
    {
        var rewards = recipes.Select(r => r.RewardCard).ToList();
        var selected = (await CardSelectCmd.FromSimpleGrid(
            new BlockingPlayerChoiceContext(),
            rewards,
            player,
            CampSelection.Prefs(new LocString("card_selection", "GZR_KZB_ASSEMBLE_CHOOSE_RECIPE")))).FirstOrDefault();

        return selected is null
            ? null
            : recipes.First(r => r.RewardCard.Id == selected.Id);
    }

    private static bool CanCraft(Player player, ExtensionRecipeRelicBase recipe) =>
        CanMatchIngredients(recipe.Ingredients, player.Deck.Cards.ToList(), 0);

    internal static bool CanSelect(IReadOnlyList<ExtensionRecipeIngredient> ingredients,
        List<CardModel> remaining, int index, CardModel candidate)
    {
        if (!MatchesIngredient(ingredients[index], candidate)) return false;
        if (index + 1 == ingredients.Count) return true;
        return CanMatchIngredients(ingredients, remaining.Where(c => c != candidate).ToList(), index + 1);
    }

    internal static bool CanMatchIngredients(
        IReadOnlyList<ExtensionRecipeIngredient> ingredients,
        List<CardModel> remainingCards,
        int index)
    {
        if (index >= ingredients.Count)
        {
            return true;
        }

        var ingredient = ingredients[index];
        for (var i = 0; i < remainingCards.Count; i++)
        {
            var card = remainingCards[i];
            if (!MatchesIngredient(ingredient, card))
            {
                continue;
            }

            remainingCards.RemoveAt(i);
            if (CanMatchIngredients(ingredients, remainingCards, index + 1))
            {
                return true;
            }

            remainingCards.Insert(i, card);
        }

        return false;
    }

    private static bool MatchesIngredient(ExtensionRecipeIngredient ingredient, CardModel card) =>
        card is not (Cards.OpeningCard or Cards.QiWallFragment or Cards.QiShearFragment) &&
        (card is not AbstractBenMingGuCard || EnterSynthesis != null) &&
        (ingredient.Matches(card) || card is FangWeiGu { IsUpgraded: true });
}

public sealed class AssembleExtensionShaZhaoRestSiteOption : ModRestSiteOptionTemplate
{
    private readonly Player _owner;

    public override string OptionId => "GZR_KZB_ASSEMBLE_SHA_ZHAO";

    public override bool IsEnabled => ExtensionRecipeCraftSystem.GetCraftableRecipes(_owner).Any();

    public override LocString? CustomTitle =>
        new("rest_site_ui", "GZR_KZB_ASSEMBLE_SHA_ZHAO.name");

    public override LocString Description =>
        new("rest_site_ui", IsEnabled
            ? "GZR_KZB_ASSEMBLE_SHA_ZHAO.description"
            : "GZR_KZB_ASSEMBLE_SHA_ZHAO.descriptionDisabled");

    public override RestSiteOptionAssetProfile AssetProfile =>
        new(ParentMod.Images + "ui/campfire_shazhao.png");

    public AssembleExtensionShaZhaoRestSiteOption(Player owner)
        : base(owner)
    {
        _owner = owner;
    }

    public override async Task<bool> OnSelect()
    {
        await ExtensionRecipeCraftSystem.TryCraft(_owner);
        var instance = NRestSiteRoom.Instance;
        if (instance is not null)
        {
            instance.CallDeferred(NRestSiteRoom.MethodName.UpdateRestSiteOptions, []);
        }

        return false;
    }
}
