using System.Reflection;
using GZR_KZB.Assets;
using GZR_KZB.Cards;
using GZR_KZB.Powers;
using GZR_KZB.Recipes;
using GZR_KZB.Relics;
using GZR_KZB.Shazhao;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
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

    private static void CheckBreakthroughs(ExtensionRecipeRelicBase[] recipes)
    {
        var fire = recipes.OfType<RecipeXinJinHuoChuan>().Single();
        var time = recipes.OfType<RecipeTouDeGuangYin>().Single();
        var rule = recipes.OfType<RecipeYiRuoShengQiang>().Single();
        var unravel = recipes.OfType<RecipeQianJie>().Single();
        foreach (var recipe in new ExtensionRecipeRelicBase[] { fire, time, rule, unravel })
        {
            var move = recipe.RewardCard;
            CheckCard(move, 600, 844, 0);
            Require(move.Rarity == CardRarity.Ancient && move.EnergyCost.Canonical == (recipe == rule ? 2 : 3) &&
                !move.CanBeGeneratedInCombat && !move.CanBeGeneratedByModifiers && recipe.Ingredients.Count == 2 &&
                recipe.Icon.GetWidth() == 128 && recipe.IconOutline.GetWidth() == 128 &&
                !recipe.DynamicDescription.GetFormattedText().Contains('{'), "unupgradable move: " + move.Id);
        }
        CheckCard(ModelDb.Card<ShanBengDiLie>(), 500, 380, 1);
        Require(ModelDb.Power<ShanBengDiLiePower>().Icon.GetWidth() == 88 &&
            ModelDb.Power<XinJinHuoChuanPower>().Icon.GetWidth() == 88, "new power icons");
        static bool Match(ExtensionRecipeRelicBase recipe, params CardModel[] material) =>
            ExtensionRecipeCraftSystem.CanMatchIngredients(recipe.Ingredients, [.. material], 0);
        var strong = ModelDb.Card<QiangGu>();
        var weak = ModelDb.Card<RuoGu>();
        var core = ModelDb.Card<JieXianGu>();
        Require(core.Rank == 6 && unravel.RewardCard is QianJie && Match(unravel, core, Upgrade(weak)) &&
            Match(unravel, Upgrade(strong), Upgrade(core)) && !Match(unravel, core, weak) &&
            !Match(unravel, core) && !Match(unravel, core, Upgrade(ModelDb.Card<GongPingGu>())), "Thousand Disintegrations materials");
        Require(rule.RewardCard is YiRuoShengQiang { Type: CardType.Power } && Match(rule, strong, weak) &&
            Match(rule, Upgrade(weak), Upgrade(strong)) && !Match(rule, strong, strong) && !Match(rule, weak) &&
            !Match(rule, ModelDb.Card<QiangXianGu>(), weak) && !Match(rule, strong, ModelDb.Card<RuoXianGu>()) &&
            Match(rule, strong, Upgrade(ModelDb.Card<FangWeiGu>())),
            "Underdog materials");
        var swallow = Upgrade(ModelDb.Card<Gu.TunHuoGu>());
        var flames = ModelDb.Card<Gu.LiaoYuanHuo>();
        var wild = Upgrade(ModelDb.Card<FangWeiGu>());
        Require(fire.RewardCard is XinJinHuoChuan && Match(fire, swallow, ModelDb.Card<Gu.YuHuo>()) &&
            Match(fire, swallow, Upgrade(flames)) && Match(fire, Upgrade(ModelDb.Card<Gu.XingHuoLiaoYuanGu>()), swallow) &&
            !Match(fire, swallow, flames) && !Match(fire, ModelDb.Card<Gu.TunHuoGu>(), ModelDb.Card<Gu.YuHuo>()) &&
            !Match(fire, swallow, ModelDb.Card<YiHouXianGu>()) && !Match(fire, swallow, fire.RewardCard) &&
            !Match(fire, wild) && Match(fire, wild, swallow), "The Flame Endures materials");
        var watch = ModelDb.Card<SanGengGu>();
        var moment = ModelDb.Card<ShunBuZhuan>();
        Require(time.RewardCard is TouDeGuangYin && Match(time, Upgrade(moment), watch) &&
            Match(time, Upgrade(watch), Upgrade(ModelDb.Card<ZhouMaoXianGu>())) && !Match(time, moment, watch) &&
            !Match(time, Upgrade(ModelDb.Card<YiHouXianGu>()), watch) && !Match(time, Upgrade(moment), ModelDb.Card<KeGu>()) &&
            Match(time, wild, watch) && !Match(time, wild), "Stolen Time materials");
    }

    internal static void Check()
    {
        var cards = ModelDb.AllCards.ToArray();
        var expansion = cards.Where(c => c.GetType().Assembly == typeof(Entry).Assembly).ToArray();
#if MY_GUZHENREN
        const int count = 437, vitalCount = 14;
#else
        const int count = 441, vitalCount = 15;
#endif
        Require(expansion.Length == count, "extension cards: " + expansion.Length);
        foreach (var model in expansion)
        {
            var copy = model.ToMutable();
            var description = copy.GetDescriptionForPile(PileType.None);
            Require(!string.IsNullOrWhiteSpace(copy.Title) && !string.IsNullOrWhiteSpace(description) &&
                !description.Contains('{') && model.Portrait is { } image && image.GetWidth() > 0, "base " + model.Id);
            if (!copy.IsUpgradable) continue;
            var upgraded = Upgrade(model).GetDescriptionForPile(PileType.None);
            Require(!string.IsNullOrWhiteSpace(upgraded) && !upgraded.Contains('{'), "upgrade " + model.Id);
        }
        Entry.Logger.Info($"[Lineage] {expansion.Length} extension cards loaded with portraits and formatted text.");
        var prompts = expansion.Where(c => c is PilgrimageChoice or SpentGuMaterial).ToList();
        Require(prompts.Count == 9 && prompts.All(c => !c.CanBeGeneratedInCombat && !c.CanBeGeneratedByModifiers &&
            !MainDaoResonanceSystem.IsStandardDroppableCard(c) && c is not GuZhenRenCardTemplate &&
            c.Rarity == (c is SpentGuMaterial ? CardRarity.Curse : CardRarity.Token)), "inquiry or curse in ordinary pool");
        foreach (var item in new RelicModel[] { ModelDb.Relic<AscensionSeal>(), ModelDb.Relic<MarketLetter>(), ModelDb.Relic<TribulationLedger>() })
            Require(!item.IsAllowedInShops && item.Icon.GetWidth() == 128 && item.IconOutline.GetWidth() == 128 &&
                !item.DynamicDescription.GetFormattedText().Contains('{'), "pilgrimage relic " + item.Id);
        var rules = expansion.OfType<RulePathCard>().ToArray();
        Require(rules.Length == 21 && rules.All(c => MainDaoResonanceSystem.IsStandardDroppableCard(c) &&
            GuZhenRenTagRules.HasEffectiveTag(c, GuZhenRenTags.LuDao)), "wrong Rule Path pool");
        foreach (var rule in rules) CheckCard(rule, 500, 380, 1);
        var stolen = expansion.OfType<StolenMove>().ToArray();
        Require(stolen.Length == 3 && stolen.All(c => c.Rarity == CardRarity.Token && !c.CanBeGeneratedInCombat &&
            !c.CanBeGeneratedByModifiers && !MainDaoResonanceSystem.IsStandardDroppableCard(c)), "stolen move leaked");
        foreach (var move in stolen) CheckCard(move, 500, 380, 0);
        CheckCard(ModelDb.Card<BoneVolley>(), 500, 380, 0);
        CheckCard(ModelDb.Card<ArmorBladeToken>(), 500, 380, 1);
        var starters = expansion.OfType<OpeningCard>().ToArray();
        Require(starters.Length == 84 && starters.All(c => c.Rarity == CardRarity.Basic &&
            !c.CanBeGeneratedInCombat && !c.CanBeGeneratedByModifiers && !MainDaoResonanceSystem.IsStandardDroppableCard(c)),
            "opening card registration or reward leak");
        foreach (var card in starters) CheckCard(card, 500, 380, 1);
        var vitals = cards.OfType<PathVitalGu>().ToArray();
        var heirlooms = ModelDb.AllRelics.OfType<PathHeirloom>().ToArray();
        Require(vitals.Length == vitalCount && heirlooms.Length == 22 && heirlooms.Select(r => r.PathTag).Distinct().Count() == 14, "missing lineages");
        Require(heirlooms.OfType<QiHeirloom>().Count() == 6 && !ModelDb.Relic<QiGongGuo>().IsAllowedInShops,
            "Qi heirlooms or fruit rarity");
        CheckCard(ModelDb.Card<ChiTieSheLiGu>(),500,380,1);
        foreach (var vital in vitals) CheckCard(vital,500,380,8);
        var scales = ModelDb.Card<LongLinGu>();
        Require(Upgrade(scales).DynamicVars.Block.BaseValue == scales.DynamicVars.Block.BaseValue + 1,
            "LongLinGu must gain exactly one Block");
        var initial = ParentMod.FindType("Systems.BenMingGuSelectionCoordinator")!
            .GetMethod("IsInitialChoice", BindingFlags.Static | BindingFlags.NonPublic)!;
        var tags = new[] { GuZhenRenTags.ShaDao, GuZhenRenTags.BianHuaDao, GuZhenRenTags.LiDao,
            GuZhenRenTags.YanDao, GuZhenRenTags.JianDao, GuZhenRenTags.XueDao, GuZhenRenTags.ZhiDao, GuZhenRenTags.ZhouDao }
            .Concat(vitals.Select(v => v.Tags.First())).ToArray();
        var slaveType = ParentMod.FindType("Cards.NuLiGu");
        var slave = slaveType == null ? null : cards.OfType<AbstractBenMingGuCard>().Single(c => c.GetType() == slaveType);
        var enslavement = ModSettingsPage.ResolvePath("enslavement");
#if MY_GUZHENREN
        Require(enslavement == slave?.Tags.Single(), "Enslavement setting does not match the active parent");
        if (enslavement is { } slaveTag) tags = [.. tags, slaveTag];
#else
        Require(enslavement == ExpansionDaoTags.NuDao && slave == null, "Original requires Wolf Enslavement Gu");
#endif
        var qi = ExpansionDaoTags.QiDao;
        Require(ModSettingsPage.ResolvePath("qi") == qi && Pilgrimage.Paths().Single(p => p.Id == "qi").Tag == qi &&
            !string.IsNullOrWhiteSpace(Pilgrimage.PathName("qi")), "Qi preference or secondary path missing");
        Require(new LocString("card_keywords", ParentMod.Keyword + "GZR_KZB_PATH_QI.title").GetFormattedText() is "气道" or "Qi Path",
            "Qi header missing for active parent");
        var qiCards = expansion.Where(c => c.Tags.Contains(qi)).ToArray();
        Require(qiCards.Length == 37 && qiCards.OfType<OpeningCard>().Count() == 4 &&
            qiCards.OfType<PathVitalGu>().Single() is XiaoJiaZiQiGu &&
            qiCards.All(c => GuZhenRenTagRules.GetEffectiveDaoTags(c).Contains(qi)), "Qi tag registration");
        var qiRewards = qiCards.Where(MainDaoResonanceSystem.IsStandardDroppableCard).ToArray();
        Require(qiRewards.Length == 20 && qiRewards.All(c => c is QiCard) &&
            qiRewards.Count(c => c is QiCard { Rank:0 }) == 5 &&
            qiCards.OfType<ExtensionShaZhaoCardBase>().Count() == 9, "Qi reward split");
        var forms = qiCards.OfType<ThreeQiForm>().ToArray();
        Require(forms.Length == 3 && forms.All(c => c.Rarity == CardRarity.Token && !c.CanBeGeneratedInCombat &&
            !c.CanBeGeneratedByModifiers && !c.IsAllowedInBlitz && c.EnergyCost.Canonical == 0 &&
            c.Keywords.Contains(CardKeyword.Exhaust) && c.Keywords.Contains(CardKeyword.Ethereal)), "Three Qi forms");
        foreach (var form in forms) CheckCard(form, 500, 380, 0);
        Require(ModelDb.Card<SanQiGuiLai>() is { Rank: 8, Type: CardType.Skill, EnergyCost.Canonical: 3 } &&
            ModelDb.Relic<RecipeSanQiGuiLai>().Ingredients.Count == 4 &&
            ModelDb.Power<TianQiShiHengPower>().Icon.GetWidth() == 88 && ModelDb.Power<DiQiShiHengPower>().Icon.GetWidth() == 88 &&
            ModelDb.Power<RenQiShiHengPower>().Icon.GetWidth() == 88, "Triple Qi Retraction");
        foreach (var card in qiRewards) CheckCard(card, 500, 380, 1);
        Require(ModelDb.Power<QiDaoDaoHenPower>().Icon.GetWidth() == 88, "Qi Dao Mark icon");
        Require(ModSettingsPage.ResolvePath("soul") == ExpansionDaoTags.HunDao, "Soul preference missing");
        var soulCards = expansion.Where(c => c.Tags.Contains(ExpansionDaoTags.HunDao)).ToArray();
        Require(soulCards.Length == 39 && soulCards.OfType<OpeningCard>().Count() == 4 &&
            soulCards.All(c => GuZhenRenTagRules.HasEffectiveTag(c, ExpansionDaoTags.HunDao)), "Soul tag registration");
        Require(soulCards.Count(MainDaoResonanceSystem.IsStandardDroppableCard) == 16 &&
            soulCards.OfType<ExtensionShaZhaoCardBase>().Count() == 7, "Soul reward split");
        foreach (var c in soulCards.OfType<SoulCard>()) CheckCard(c,500,380,1);
        var choices = soulCards.Where(c => c is SoulDestiny or SoulOrder or YanDiHaoLing).ToArray();
        Require(choices.Length == 9 && choices.OfType<YanDiHaoLing>().Count() == 1 && choices.All(c => c.Rarity == CardRarity.Token &&
            !c.CanBeGeneratedInCombat && !c.CanBeGeneratedByModifiers && !c.IsUpgradable), "choice cards leaked");
        foreach (var c in choices) CheckCard(c,500,380,c.MaxUpgradeLevel);
        var wolf = ModelDb.Card<LangHunGu>();
        var wolfText = wolf.ToMutable().GetDescriptionForPile(PileType.None);
        Require(enslavement == null || GuZhenRenTagRules.HasEffectiveTag(wolf, enslavement.Value), "Missing dual tag");
        Require((wolfText.Contains("狼群") || wolfText.Contains("Wolf Pack")) == (ParentMod.Id == "GuZhenRen"), "Wolf Soul wrong parent text: " + wolfText);
        // The original has its own Bind mark. Only Kai can use Slavery Gu.
        Require((wolfText.Contains("[gold]奴役[/gold]") || wolfText.Contains("[gold]Enslavement[/gold]")) == (slave != null) &&
            (wolfText.Contains("奴隶蛊") || wolfText.Contains("Slavery Gu")) == (slave != null), "Wolf Soul lost its native text: " + wolfText);
        foreach (var model in soulCards.Where(c => c is not SoulDestiny))
            Require(model.ToMutable().HoverTips.OfType<HoverTip>().Any(h => h.Id.Contains("GZR_KZB_CANON_SOUL.title")),
                "Missing Soul rules on " + model.Id);
#if !MY_GUZHENREN
        Require((wolfText.Contains("奴印") || wolfText.Contains("Bind Mark")) &&
            ModelDb.Power<BindMarkPower>().Icon.GetWidth() == 88 && ModelDb.Power<RetainerPower>().Icon.GetWidth() == 88,
            "Original retinue text or icons");
        foreach (var model in new CardModel[] { ModelDb.Card<LangHaoGu>(), ModelDb.Card<LangYanGu>(), ModelDb.Card<LangGuGu>() })
            CheckCard(model, 500, 380, 1);
#endif
        var ledger = ModelDb.Relic<SoulLedger>();
        Require(!ledger.IsAllowedInShops && ledger.Icon.GetWidth() == 128 && ledger.IconOutline.GetWidth() == 128 &&
            !ledger.DynamicDescription.GetFormattedText().Contains('{'), "Soul Foundation assets or description");
        foreach (var p in ModelDb.AllPowers.Where(p => p is SoulBuff or CourtWardPower or FateClockPower or RefinementBuff ||
                     p.GetType().Name == "WolfPackPower" && p.GetType().Assembly == typeof(Entry).Assembly))
            Require(p.Icon != null && p.Icon.GetWidth() == 88, "Soul, Wolf or Court icon " + p.Id);
        var human = expansion.Where(c => c.Tags.Contains(ExpansionDaoTags.RenDao)).ToArray();
        var refinement = cards.Where(c => c.Tags.Contains(ExpansionDaoTags.LianDao)).ToArray();
        Require(human.Length == 19 && human.Count(MainDaoResonanceSystem.IsStandardDroppableCard) == 9 &&
            human.OfType<OpeningCard>().Count() == 4 && human.OfType<ExtensionShaZhaoCardBase>().Count() == 4 &&
            human.OfType<BranchGu>().Single() is CaiJianGu && human.OfType<PathVitalGu>().Single() is XiWangGu &&
            human.All(c => !c.Tags.Contains(GuZhenRenTags.GuChongDao)) && expansion.OfType<WormPathCard>().Count() == 5,
            "Human and miscellaneous Gu split");
        Require(heirlooms.Single(r => r is LianGuDing).PathTag == ExpansionDaoTags.RenDao &&
            ModelDb.Power<PassTorchPower>().Icon.GetWidth() == 88 && ModelDb.Power<HeroesPower>().Icon.GetWidth() == 88,
            "Human powers or heirloom");
        Require(ModSettingsPage.ResolvePath("refine") == ExpansionDaoTags.LianDao &&
            refinement.Count(c => c is ShengLianGu) == 1 && refinement.Count(c => c is RefinementToken) == 2 &&
            refinement.Count(c => c is ExtensionShaZhaoCardBase) == 7 && refinement.Count(c => c is BranchGu) == 21 &&
            refinement.Count(MainDaoResonanceSystem.IsStandardDroppableCard) == 21, "refinement reward split");
        Require(expansion.OfType<RefinedGu>().Count() == 31 && expansion.OfType<BranchGu>().Select(c => c.SourcePath).Distinct().Count() == 20 &&
            expansion.OfType<BranchGu>().Where(c => c.SourcePath == "wisdom").Select(c => c.GetType()).ToHashSet()
                .SetEquals([typeof(DuanNianRenGu), typeof(MingJingGu)]),
            "refined products or distinct lineages");
        foreach (var card in expansion.Where(c => c is RefiningCard or RefinedGu or RefinementToken))
        {
            CheckCard(card, 500, 380, card is RefinementToken ? 0 : 1);
            if (card is RefinedGu or RefinementToken)
                Require(!card.CanBeGeneratedInCombat && !card.CanBeGeneratedByModifiers &&
                    !MainDaoResonanceSystem.IsStandardDroppableCard(card), "exclusive reward leak: " + card.Id);
            if (card is BranchGu or RefiningCard)
                Require(GuZhenRenTagRules.HasEffectiveTag(card, ExpansionDaoTags.LianDao) &&
                    card.ToMutable().HoverTips.OfType<HoverTip>().Any(t => t.Id.Contains("GZR_KZB_CANON_HEAT.title")),
                    "missing Heat tag or tip " + card.Id);
        }
        foreach (var card in human)
        {
            var effective = GuZhenRenTagRules.GetEffectiveDaoTags(card).ToArray();
            Require(effective.SequenceEqual(card is CaiJianGu or TianGuangLunZhuan
                ? new[] { ExpansionDaoTags.RenDao, ExpansionDaoTags.LianDao } : [ExpansionDaoTags.RenDao]), "effective tags " + card.Id);
            var tips = card.ToMutable().HoverTips.OfType<HoverTip>().ToList();
            Require(tips.Count(t => t.Id.Contains("GZR_KZB_CANON_HUMAN.title")) == 1 &&
                (card is not TianGuangLunZhuan || tips.Any(t => t.Id.Contains("GZR_KZB_CANON_REFINEMENT.title"))), "missing path tip " + card.Id);
        }
        foreach (var stem in "BIAN_HUA FENG GUANG GU GU_CHONG JIAN JIN LI LU MU SHA SHI TU TOU XUE YAN ZHI YUN ZHOU".Split(' '))
        {
            var text = new LocString("card_keywords", $"{ParentMod.Keyword}{stem}_DAO.description").GetFormattedText();
            Require(!string.IsNullOrWhiteSpace(text) && !text.EndsWith("流派。") && !text.EndsWith(" Path."), stem + ": " + text);
        }
        Entry.Logger.Info("[Lineage] 19 Human Path cards and 7 Refinement Path moves passed.");
        Require(tags.Distinct().Count() == (enslavement == null ? 22 : 23), "missing draft path");
        foreach (var tag in tags)
        {
            for (uint seed = 1; seed <= 16; seed++)
            {
                var draft = BenMingGuBridge.Draft(new Rng(seed, "check"), tag);
                Require(draft.Count == 3 && draft.DistinctBy(c => c.Id).Count() == 3 && draft.Any(c => c.Tags.Contains(tag)) &&
                    draft.All(c => (bool)initial.Invoke(null,[c])!), "draft " + tag);
            }
        }
        Entry.Logger.Info($"[Lineage] {vitalCount} vital cards x 9 ranks and {tags.Length * 16} drafts passed.");
        var registered = (IReadOnlyList<RelicModel>)ParentMod.FindType("Systems.ShaZhaoRecipeDropSystem")!
            .GetMethod("GetAllRecipes", BindingFlags.Static | BindingFlags.NonPublic)!.Invoke(null,null)!;
        var recipes = registered.OfType<ExtensionRecipeRelicBase>().ToArray();
        var qiRecipes = recipes.Where(r => GuZhenRenTagRules.HasEffectiveTag(r.RewardCard, qi)).ToArray();
        Require(recipes.Length == 59 && recipes.Select(r => r.RewardCard.Id).Distinct().Count() == 59 &&
            qiRecipes.Length == 9, "drop bridge count " + recipes.Length);
        foreach (var recipe in qiRecipes)
        {
            var move = recipe.RewardCard;
            CheckCard(move, 600, 844, 0);
            Require(move is ExtensionShaZhaoCardBase && move.Rarity == CardRarity.Ancient &&
                !move.CanBeGeneratedInCombat && !move.CanBeGeneratedByModifiers &&
                recipe.Icon.GetWidth() == 128 && recipe.IconOutline.GetWidth() == 128 &&
                !recipe.DynamicDescription.GetFormattedText().Contains('{'), "Qi recipe: " + recipe.Id);
        }
        CheckBreakthroughs(recipes);
        foreach (var recipe in recipes)
        {
            Require(cards.Contains(recipe.RewardCard) && recipe.Ingredients.Count > 0 &&
                recipe.Ingredients.All(i => !string.IsNullOrWhiteSpace(i.Prompt.GetFormattedText())), "recipe " + recipe.Id);
        }
        var added = recipes.Where(r => r.GetType().BaseType?.IsGenericType == true &&
            r.GetType().BaseType!.GetGenericTypeDefinition() == typeof(PathRecipe<,,>)).ToArray();
        Require(added.Length == 30, "new recipe count");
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
        Entry.Logger.Info($"[Lineage] {added.Length} recipes and moves passed; {recipes.Length} extension recipes in workshop pool.");
        var foundation = ModelDb.Relic<ShiDaoDiYun>();
        Require(foundation.Rarity == MegaCrit.Sts2.Core.Entities.Relics.RelicRarity.Event && !foundation.IsAllowedInShops,
            "Food Path Foundation must not be a normal drop");
        var wonders = ModelDb.AllRelics.Where(r => r is FieldRelic or RealmRelic).ToArray();
        Require(wonders.Length == 78 && wonders.OfType<FieldRelic>().Count() == 66 &&
            wonders.OfType<RealmRelic>().All(r => !r.IsAllowedInShops && r.Rarity == RelicRarity.Event) &&
            wonders.OfType<FieldRelic>().All(r => r.Rarity is RelicRarity.Common or RelicRarity.Uncommon or RelicRarity.Rare or RelicRarity.Shop),
            "wrong number of field/realm relics or event pool leak");
        var pictures = wonders.Cast<ExtensionRelicBase>().Select(r => r.AssetProfile.IconPath).ToHashSet();
        Require(pictures.SetEquals(Enumerable.Range(1, 78).Select(i => ModAssetPaths.RelicIcon($"Wonder{i:00}"))),
            "missing, duplicated or fallback wonder art");
        foreach (var relic in heirlooms.Cast<RelicModel>().Concat(added).Append(foundation).Concat(wonders))
        {
            var text = relic.DynamicDescription.GetFormattedText();
            Require(!string.IsNullOrEmpty(relic.Title.GetFormattedText()) && !string.IsNullOrEmpty(text) && !text.Contains('{') &&
                relic.Icon.GetWidth()==128 && relic.IconOutline.GetWidth()==128, "relic " + relic.Id.Entry);
        }
        Require(ModelDb.Power<LinkedLuckPower>().Icon != null, "Linked Luck icon");
        Require(ModelDb.Power<HuiChunPower>().Icon != null, "Renewal icon");
        Require(ModelDb.Power<AftertastePower>().Icon != null && ModelDb.Card<PinChang>().Rarity == CardRarity.Common &&
            expansion.Where(c => c is ChiKu or ChiKui or ChiJi).All(c => c.Rarity == CardRarity.Rare &&
            !c.CanBeGeneratedInCombat && !c.CanBeGeneratedByModifiers), "Food rarity and Aftertaste");
        Require(ModelDb.Power<RootNetworkPower>().Icon != null && ModelDb.Power<WoodSpiritPower>().Icon != null &&
            ModelDb.Card<MuMeiGu>().Rank == 3 && MainDaoResonanceSystem.IsStandardDroppableCard(ModelDb.Card<MuMeiGu>()), "Wood Spirit and roots");
        Require(ModelDb.Power<MutationBitePower>().Icon != null && ModelDb.Power<ThunderMinePower>().Icon != null,
            "Mutation and Thunder Mine icons");
        var spring = new LocString("powers", ModelDb.Power<HuiChunPower>().Id.Entry + ".title").GetFormattedText();
        var feast = new LocString("card_keywords", "GZR_KZB_CANON_NOURISH.title").GetFormattedText();
        foreach (var card in expansion.Where(c => c is ChiKu or ChiKui or ChiJi or TunShiTianDi or MuBenGu
                     or SanBuFangCaoGu or QingTengGu or TianYuanBaoHuangLian or GuMuQiuLong))
        {
            var expected = card is ChiKu or ChiKui or ChiJi or TunShiTianDi ? feast : spring;
            var tips = card.ToMutable().HoverTips.OfType<HoverTip>();
            Require(tips.Any(t => t.Title == expected && !string.IsNullOrWhiteSpace(t.Description) && !t.Description.Contains('{')),
                $"missing {expected} tooltip on {card.Id}");
        }
        foreach (var card in new CardModel[] { ModelDb.Card<ChiKu>(), ModelDb.Card<SanBuFangCaoGu>(), ModelDb.Card<MuBenGu>() })
        {
            var recipe = card is ChiKu ? ModelDb.Relic<RecipeTunShiTianDi>().Ingredients : ModelDb.Relic<RecipeGuMuQiuLong>().Ingredients;
            Require(MainDaoResonanceSystem.IsStandardDroppableCard(card) && !recipe[1].Matches(card) &&
                recipe[1].Matches(Upgrade(card)), "reward and refinement " + card.Id);
        }
        var powers = System.Environment.GetEnvironmentVariable("GZR_KZB_CHECK_POWERS");
        if (!string.IsNullOrWhiteSpace(powers))
        {
            var known = ModelDb.AllPowers.Select(p => p.GetType().Name).ToHashSet();
            var missing = powers.Split(',').Where(n => !known.Contains(n)).ToArray();
            Require(missing.Length == 0, "Unregistered power targets: " + string.Join(",", missing));
            Entry.Logger.Info($"[Lineage] {powers.Split(',').Length} concrete power targets passed.");
        }
        Entry.Logger.Info("[Lineage] 53 legacy + 66 field + 12 realm relics, linked luck and renewal passed.");
        foreach (var tag in tags)
        {
            var eligible = MainDaoResonanceSystem.WithHeirlooms(_ => true, [tag]);
            var blocked = MainDaoResonanceSystem.WithHeirlooms(_ => false, [tag]);
            Require(heirlooms.All(r => eligible(r) == (r.PathTag == tag) && !blocked(r)) &&
                wonders.OfType<FieldRelic>().All(r => eligible(r) && !blocked(r)) &&
                eligible(recipes[0]) && !blocked(recipes[0]), "heirloom filter " + tag);
        }
        var immortal = ModelDb.Card<DaDaoXianGu>();
        Require(!MainDaoResonanceSystem.CanTakeSlot(immortal, false, [immortal.Id]) &&
            !MainDaoResonanceSystem.CanTakeSlot(immortal, true, [immortal.Id]) &&
            MainDaoResonanceSystem.CanTakeSlot(immortal, false, []) &&
            !cards.OfType<AbstractBenMingGuCard>().Any(MainDaoResonanceSystem.IsStandardDroppableCard) &&
            !recipes.Any(r => MainDaoResonanceSystem.IsStandardDroppableCard(r.RewardCard)), "reward exclusions");
        Entry.Logger.Info($"[Lineage] {tags.Length} heirloom filters and reward exclusions passed.");
    }
}
