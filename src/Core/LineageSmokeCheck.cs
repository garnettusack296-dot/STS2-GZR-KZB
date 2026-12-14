using System.Reflection;
using GuZhenRen.Cards;
using GuZhenRen.Tags;
using GZR_KZB.Assets;
using GZR_KZB.Cards;
using GZR_KZB.Powers;
using GZR_KZB.Recipes;
using GZR_KZB.Relics;
using GZR_KZB.Shazhao;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Random;

namespace GZR_KZB.Core;

// Runs only in the opt-in smoke session. All upgrades use detached copies, never a live deck.
internal static class LineageSmokeCheck
{
    private static void Require(bool condition, string detail)
    {
        if (!condition) throw new InvalidOperationException(detail);
    }

    private static CardModel Upgrade(CardModel card)
    {
        var copy = card.ToMutable();
        copy.UpgradeInternal(silent: true);
        copy.FinalizeUpgradeInternal();
        return copy;
    }

    private static void CheckCard(CardModel model, int width, int height, int upgrades)
    {
        var name = model.GetType().Name;
        var portrait = model.Portrait;
        Require(model.PortraitPath == ModAssetPaths.CardArt(name) && portrait != null &&
            portrait.GetWidth() == width && portrait.GetHeight() == height, name + " portrait");
        var card = model.ToMutable();
        Require(card.MaxUpgradeLevel == upgrades, name + " upgrade limit");
        for (int i = 0; i <= upgrades; i++)
        {
            if (i > 0)
            {
                card.UpgradeInternal(silent: true);
                card.FinalizeUpgradeInternal();
            }
            var text = card.GetDescriptionForPile(PileType.None);
            Require(!string.IsNullOrWhiteSpace(card.Title) && !string.IsNullOrWhiteSpace(text) && !text.Contains('{'), name + " description");
            if (card is PathVitalGu vital)
                Require(vital.Rank == i + 1 && vital.Keywords.Contains(CardKeyword.Innate) == (i >= 7), name + " rank " + (i+1));
        }
    }

    internal static void Check()
    {
        var cards = ModelDb.AllCards.ToArray();
        var vitals = cards.OfType<PathVitalGu>().ToArray();
        var heirlooms = ModelDb.AllRelics.OfType<PathHeirloom>().ToArray();
        Require(vitals.Length == 11 && heirlooms.Select(r => r.PathTag).Distinct().Count() == 12, "missing lineages");
        CheckCard(ModelDb.Card<ChiTieSheLiGu>(),500,380,1);
        foreach (var vital in vitals) CheckCard(vital,500,380,8);
        var assembly = typeof(AbstractBenMingGuCard).Assembly;
        var initial = assembly.GetType("GuZhenRen.Systems.BenMingGuSelectionCoordinator")!
            .GetMethod("IsInitialChoice", BindingFlags.Static | BindingFlags.NonPublic)!;
        var tags = new[] { GuZhenRenTags.ShaDao, GuZhenRenTags.BianHuaDao, GuZhenRenTags.LiDao,
            GuZhenRenTags.YanDao, GuZhenRenTags.JianDao, GuZhenRenTags.XueDao, GuZhenRenTags.ZhiDao, GuZhenRenTags.ZhouDao }
            .Concat(vitals.Select(v => v.Tags.Single())).ToArray();
        Require(tags.Distinct().Count() == 19, "missing draft path");
        foreach (var tag in tags)
        {
            for (uint seed = 1; seed <= 16; seed++)
            {
                var draft = BenMingGuBridge.Draft(new Rng(seed, "check"), tag);
                Require(draft.Count == 3 && draft.Distinct().Count() == 3 && draft.Any(c => c.Tags.Contains(tag)) &&
                    draft.All(c => (bool)initial.Invoke(null,[c])!), "draft " + tag);
            }
        }
        Entry.Logger.Info("[Lineage] 11 vital cards x 9 ranks and 304 drafts passed.");
        var registered = (IReadOnlyList<RelicModel>)assembly.GetType("GuZhenRen.Systems.ShaZhaoRecipeDropSystem")!
            .GetMethod("GetAllRecipes", BindingFlags.Static | BindingFlags.NonPublic)!.Invoke(null,null)!;
        var recipes = registered.OfType<ExtensionRecipeRelicBase>().ToArray();
        Require(recipes.Length == 28 && recipes.Select(r => r.RewardCard.Id).Distinct().Count() == 28, "drop bridge count " + recipes.Length);
        var added = recipes.Where(r => r.GetType().BaseType?.IsGenericType == true &&
            r.GetType().BaseType!.GetGenericTypeDefinition() == typeof(PathRecipe<,,>)).ToArray();
        Require(added.Length == 12, "new recipe count");
        foreach (var recipe in added)
        {
            var reward = recipe.RewardCard;
            Require(cards.Contains(reward) && reward is ExtensionShaZhaoCardBase && reward.Rarity == CardRarity.Ancient &&
                !reward.CanBeGeneratedInCombat && !reward.CanBeGeneratedByModifiers, recipe.Id.Entry);
            CheckCard(reward,600,844,1);
            var ingredients = recipe.Ingredients;
            Require(ingredients.Count == 2 && ingredients.All(i => !string.IsNullOrEmpty(i.Prompt.GetFormattedText())), "ingredient text");
            var cores = cards.Where(ingredients[0].Matches).ToArray();
            Require(cores.Length == 2, "core count " + recipe.Id.Entry);
            var upgraded = Upgrade(cores[0]);
            var other = cores[1].ToMutable();
            List<CardModel> pair = [upgraded,other];
            Require(ExtensionRecipeCraftSystem.CanSelect(ingredients,pair,0,other) &&
                !ExtensionRecipeCraftSystem.CanSelect(ingredients,pair,0,upgraded) &&
                !ExtensionRecipeCraftSystem.CanMatchIngredients(ingredients,[upgraded],0) &&
                !ExtensionRecipeCraftSystem.CanMatchIngredients(ingredients,[cores[0],other],0) &&
                ExtensionRecipeCraftSystem.CanMatchIngredients(ingredients,[cores[0],Upgrade(cores[1])],0) &&
                ExtensionRecipeCraftSystem.CanMatchIngredients(ingredients,[other,Upgrade(ModelDb.Card<FangWeiGu>())],0) &&
                !ingredients[1].Matches(Upgrade(reward)) && !vitals.Any(v => ingredients[1].Matches(Upgrade(v))),
                "recipe constraints " + recipe.Id.Entry);
        }
        Entry.Logger.Info("[Lineage] 12 recipes and moves passed; 28 extension recipes in workshop pool.");
        foreach (var relic in heirlooms.Cast<RelicModel>().Concat(added))
        {
            var text = relic.DynamicDescription.GetFormattedText();
            Require(!string.IsNullOrEmpty(relic.Title.GetFormattedText()) && !string.IsNullOrEmpty(text) && !text.Contains('{') &&
                relic.Icon.GetWidth()==128 && relic.IconOutline.GetWidth()==128, "relic " + relic.Id.Entry);
        }
        Require(ModelDb.Power<LinkedLuckPower>().Icon != null, "Linked Luck icon");
        var powers = System.Environment.GetEnvironmentVariable("GZR_KZB_CHECK_POWERS");
        if (!string.IsNullOrWhiteSpace(powers))
        {
            var known = ModelDb.AllPowers.Select(p => p.GetType().Name).ToHashSet();
            var missing = powers.Split(',').Where(n => !known.Contains(n)).ToArray();
            Require(missing.Length == 0, "Unregistered power targets: " + string.Join(",", missing));
            Entry.Logger.Info($"[Lineage] {powers.Split(',').Length} concrete power targets passed.");
        }
        Entry.Logger.Info("[Lineage] 24 relics and linked luck passed.");
        foreach (var tag in tags)
        {
            var eligible = MainDaoResonanceSystem.WithHeirlooms(_ => true, [tag]);
            var blocked = MainDaoResonanceSystem.WithHeirlooms(_ => false, [tag]);
            Require(heirlooms.All(r => eligible(r) == (r.PathTag == tag) && !blocked(r)) &&
                eligible(recipes[0]) && !blocked(recipes[0]), "heirloom filter " + tag);
        }
        var immortal = ModelDb.Card<DaDaoXianGu>();
        Require(!MainDaoResonanceSystem.CanTakeSlot(immortal, false, [immortal.Id]) &&
            !MainDaoResonanceSystem.CanTakeSlot(immortal, true, [immortal.Id]) &&
            MainDaoResonanceSystem.CanTakeSlot(immortal, false, []) &&
            !vitals.Any(MainDaoResonanceSystem.IsStandardDroppableCard) &&
            !recipes.Any(r => MainDaoResonanceSystem.IsStandardDroppableCard(r.RewardCard)), "reward exclusions");
        Entry.Logger.Info("[Lineage] 19 heirloom filters and reward exclusions passed.");
    }
}
