using System.Reflection;
using GZR_KZB.Recipes;
using GZR_KZB.Relics;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Runs;

namespace GZR_KZB.Core;

/// <summary>
/// 主修道“道痕共鸣”系统（可在游戏内 Mod 设置页独立开关）：
/// 默认根据本命蛊锁定主修流派，单人可指定共鸣流派。
/// 1. 战斗奖励尽量包含 1 张主修流派牌，不覆盖受保护的结果。
/// 2. 商店刷牌共鸣：商店生成非主修流派的角色牌时，有 40% 概率共鸣替换为同类型/同稀有度的主修流派牌。
/// 3. 杀招遗物优先：掉落杀招蛊方遗物时，优先出现主修流派对应的杀招遗物。
/// </summary>
public static class MainDaoResonanceSystem
{
    private const float ShopResonanceChance = 0.40f;

    private static bool _initialized;
    private static PropertyInfo? _baseRecipeRewardCardProp;

    public static void Initialize()
    {
        if (_initialized)
        {
            return;
        }

        _initialized = true;
        var harmony = new Harmony($"{Entry.ModId}.MainDaoResonance");

        // Both parents use this predicate in GetPossibleCards and both merchant
        // overloads. Filter the ordinary pools, not direct furnace/event grants.
        var excluded = ParentMod.FindType("Patches.ShaZhaoRewardPoolPatch")?.GetMethod(
            "IsExcludedFromOrdinaryPools", BindingFlags.Static | BindingFlags.NonPublic, [typeof(CardModel)]);
        if (excluded?.ReturnType == typeof(bool))
            harmony.Patch(excluded, postfix: new HarmonyMethod(typeof(MainDaoResonanceSystem), nameof(ExcludeRefiningProducts)));
        else Entry.Logger.Warn("Refinement: workshop ordinary-pool filter unavailable.");

        foreach (var method in new[] { nameof(RelicFactory.PullNextRelicFromFront), nameof(RelicFactory.PullNextRelicFromBack) })
        {
            var pull = typeof(RelicFactory).GetMethod(method, [typeof(Player), typeof(RelicRarity), typeof(Func<RelicModel, bool>)]);
            if (pull != null)
                harmony.Patch(pull, prefix: new HarmonyMethod(typeof(MainDaoResonanceSystem), nameof(FilterHeirlooms)));
            else Entry.Logger.Warn($"Heirloom filter unavailable for {method}.");
        }

        var createForReward = typeof(CardFactory).GetMethod(
            nameof(CardFactory.CreateForReward),
            BindingFlags.Static | BindingFlags.Public,
            null,
            new[] { typeof(Player), typeof(int), typeof(CardCreationOptions) },
            null);

        if (createForReward != null)
        {
            harmony.Patch(
                createForReward,
                prefix: new HarmonyMethod(typeof(MainDaoResonanceSystem), nameof(GuardVitalRewards)),
                postfix: new HarmonyMethod(typeof(MainDaoResonanceSystem), nameof(CreateForRewardPostfix)));
        }
        else
        {
            Entry.Logger.Warn("MainDaoResonanceSystem: CardFactory.CreateForReward not found.");
        }

        var createForMerchantByType = typeof(CardFactory).GetMethod(
            nameof(CardFactory.CreateForMerchant),
            BindingFlags.Static | BindingFlags.Public,
            null,
            new[] { typeof(Player), typeof(IEnumerable<CardModel>), typeof(IEnumerable<CardModel>), typeof(CardType) },
            null);

        if (createForMerchantByType != null)
        {
            harmony.Patch(
                createForMerchantByType,
                postfix: new HarmonyMethod(typeof(MainDaoResonanceSystem), nameof(CreateForMerchantByTypePostfix)));
        }
        else
        {
            Entry.Logger.Warn("MainDaoResonanceSystem: CardFactory.CreateForMerchant(CardType) not found.");
        }

        var createForMerchantByRarity = typeof(CardFactory).GetMethod(
            nameof(CardFactory.CreateForMerchant),
            BindingFlags.Static | BindingFlags.Public,
            null,
            new[] { typeof(Player), typeof(IEnumerable<CardModel>), typeof(IEnumerable<CardModel>), typeof(CardRarity) },
            null);

        if (createForMerchantByRarity != null)
        {
            harmony.Patch(
                createForMerchantByRarity,
                postfix: new HarmonyMethod(typeof(MainDaoResonanceSystem), nameof(CreateForMerchantByRarityPostfix)));
        }
        else
        {
            Entry.Logger.Warn("MainDaoResonanceSystem: CardFactory.CreateForMerchant(CardRarity) not found.");
        }

        var abstractRecipeRelicType = ParentMod.FindType("Relics.AbstractRecipeRelic");
        _baseRecipeRewardCardProp = abstractRecipeRelicType?.GetProperty(
            "RewardCard",
            BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

        var dropSystemType = ParentMod.FindType("Systems.ShaZhaoRecipeDropSystem");
        var getUnownedRecipes = dropSystemType?.GetMethod(
            "GetUnownedRecipes",
            BindingFlags.Static | BindingFlags.NonPublic);

        if (getUnownedRecipes != null)
        {
            harmony.Patch(
                getUnownedRecipes,
                postfix: new HarmonyMethod(typeof(MainDaoResonanceSystem), nameof(GetUnownedRecipesPostfix)));
        }
        else
        {
            Entry.Logger.Warn("MainDaoResonanceSystem: ShaZhaoRecipeDropSystem.GetUnownedRecipes not found.");
        }
    }

    // Filtering a single draw leaves an off-path relic available if the player branches
    // out later. IsAllowedInternal would permanently remove it from the game's grab bag.
    private static void FilterHeirlooms(Player player, ref Func<RelicModel, bool> filter)
    {
        if (player.RunState.Players.Count != 1 || !ModSettingsPage.FilterHeirlooms) return;
        var paths = GetPlayerMainDaoTags(player);
        if (paths == null) return;
        if (Ascension.Secondary(player) is { } secondary) paths.Add(secondary);
        foreach (var card in player.Deck.Cards)
            if (card is GuZhenRenCardTemplate && card.Rarity != CardRarity.Basic)
                paths.UnionWith(card.Tags);
        filter = WithHeirlooms(filter, paths);
    }

    internal static Func<RelicModel, bool> WithHeirlooms(Func<RelicModel, bool> prior, HashSet<CardTag> paths) =>
        relic => prior(relic) && (relic is not PathHeirloom heirloom || paths.Contains(heirloom.PathTag));

    internal static HashSet<CardTag>? GetPlayerMainDaoTags(Player? player)
    {
        if (player?.Character is not FangYuanCharacter || player.Deck?.Cards == null)
        {
            return null;
        }

        HashSet<CardTag>? mainTags = null;
        foreach (var card in player.Deck.Cards)
        {
            if (card is not AbstractBenMingGuCard)
            {
                continue;
            }

            foreach (var tag in GuZhenRenTagRules.GetEffectiveDaoTags(card))
            {
                mainTags ??= new HashSet<CardTag>();
                mainTags.Add(tag);
            }
        }

        // Killing is a draft choice only. An empty set leaves cards and recipes
        // untouched, while FilterHeirlooms can still follow real non-Basic picks.
        if (mainTags is not { Count: > 0 }) return null;
        if (player.RunState.Players.Count == 1 && ModSettingsPage.PreferredTag() is { } preferred && preferred != GuZhenRenTags.ShaDao)
            mainTags = [preferred];
        mainTags.Remove(GuZhenRenTags.ShaDao);
        return mainTags;
    }

    private static bool MatchesMainDao(CardModel card, HashSet<CardTag> mainDaoTags)
    {
        foreach (var tag in GuZhenRenTagRules.GetEffectiveDaoTags(card))
        {
            if (mainDaoTags.Contains(tag))
            {
                return true;
            }
        }

        return false;
    }

    private static CardModel? GetRecipeRewardCard(RelicModel recipeRelic)
    {
        if (recipeRelic is ExtensionRecipeRelicBase extRecipe)
        {
            return extRecipe.RewardCard;
        }

        if (_baseRecipeRewardCardProp != null && _baseRecipeRewardCardProp.DeclaringType?.IsInstanceOfType(recipeRelic) == true)
        {
            return _baseRecipeRewardCardProp.GetValue(recipeRelic) as CardModel;
        }

        return null;
    }

    internal static void GetUnownedRecipesPostfix(Player player, ref List<RelicModel> __result)
    {
        // Multiplayer peers must consume the same RNG regardless of local preferences.
        if (__result.Count <= 1 || (player.RunState.Players.Count == 1 && !ModSettingsPage.EnableMainDaoRecipePriority))
        {
            return;
        }

        var mainDaoTags = GetPlayerMainDaoTags(player);
        if (mainDaoTags != null && Ascension.Secondary(player) is { } secondary) mainDaoTags.Add(secondary);
        if (mainDaoTags is not { Count: > 0 })
        {
            return;
        }

        var preferred = new List<RelicModel>();
        foreach (var relic in __result)
        {
            // Only a real core earns priority. With no other matching formula the
            // original pool survives, including this drop and its wildcard route.
            if (relic is RecipeTunShiTianDi feast && !player.Deck.Cards.Any(feast.Ingredients[0].Matches)) continue;
            var rewardCard = GetRecipeRewardCard(relic);
            if (rewardCard != null && MatchesMainDao(rewardCard, mainDaoTags))
            {
                // A missing domain or an already owned Qi move rules out priority,
                // not a natural drop. Keep the original pool if no formula qualifies.
                if (relic is ExtensionRecipeRelicBase formula && rewardCard.Tags.Contains(Cards.ExpansionDaoTags.QiDao) &&
                    !formula.CanAssemble(player)) continue;
                preferred.Add(relic);
            }
        }

        if (preferred.Count > 0 && (mainDaoTags.Contains(Cards.ExpansionDaoTags.HunDao) ||
            mainDaoTags.Contains(Cards.ExpansionDaoTags.RenDao)))
        {
            // Prefer a formula the player can actually use now, then one with
            // an available core. Never manufacture a new drop or spend an extra roll.
            var ready = preferred.OfType<ExtensionRecipeRelicBase>().Where(r =>
                ExtensionRecipeCraftSystem.CanMatchIngredients(r.Ingredients, player.Deck.Cards.ToList(), 0)).ToList();
            if (ready.Count == 0)
                ready = preferred.OfType<ExtensionRecipeRelicBase>().Where(r => player.Deck.Cards.Any(r.Ingredients[0].Matches)).ToList();
            if (ready.Count > 0) preferred = [.. ready];
        }
        if (preferred.Count > 0)
        {
            __result = preferred;
        }
    }

    internal static bool IsStandardDroppableCard(CardModel card)
    {
        if (card.Rarity is not (CardRarity.Common or CardRarity.Uncommon or CardRarity.Rare))
        {
            return false;
        }

        // 工坊 0.8.2 ShaZhaoRewardPoolPatch.IsExcludedFromOrdinaryPools 另排除成功蛊、意乱。
        return card is not (AbstractBenMingGuCard or AbstractShaZhaoCard or ChengGongGu or YiLuan);
    }

    internal static bool IsUniqueImmortalGu(CardModel card)
    {
        return card is GuZhenRenCardTemplate template
            && template.Rank >= 6
            && card is not AbstractShaZhaoCard
            && (card is AbstractBenMingGuCard || card.Rarity != CardRarity.Token);
    }

    // Natural drops only, in either direction. ChiJi also matches Luck; ChiLi
    // belongs to the parent. Do not remove them from the actual draw pools.
    internal static bool IsPermanentMeal(CardModel card) =>
        card is Cards.ChiKu or Cards.ChiKui or Cards.ChiJi or Gu.ChiLi;

    internal static bool CanReplace(CardCreationResult result)
    {
        var card = result.Card;
        if (card.CurrentUpgradeLevel > 1 || !IsStandardDroppableCard(card) || IsPermanentMeal(card)) return false;
        if (!result.HasBeenModified) return true;

        // Silver upgrades every choice, irrespective of type. Only carry over that
        // one upgrade. ModifyCard can retain old relic provenance after a swap.
        return card.CurrentUpgradeLevel == 1 && !result.originalCard.IsUpgraded && card.Id == result.originalCard.Id &&
            card.Enchantment == null && card.Affliction == null &&
            result.ModifyingRelics.ToArray() is [MegaCrit.Sts2.Core.Models.Relics.SilverCrucible];
    }

    internal static HashSet<ModelId> OwnedImmortals(Player player) =>
        player.Deck.Cards.Where(IsUniqueImmortalGu).Select(c => c.Id).ToHashSet();

    internal static List<CardModel> GetCandidates(Player player, IEnumerable<CardModel> options,
        HashSet<CardTag> mainDaoTags, HashSet<ModelId> excluded,
        CardType? requiredType = null, CardRarity? requiredRarity = null)
    {
        // 使用工坊和游戏已筛选的卡池，不能自行按空窍转数截断（空窍影响战斗费用）。
        // 保留来源顺序与权重，不在筛选时消耗随机数。
        var refining = RefiningFocus.Enabled(mainDaoTags);
        var candidates = new List<CardModel>();
        foreach (var card in options)
        {
            if (!card.IsCanonical || (requiredRarity.HasValue && card.Rarity != requiredRarity.Value) ||
                (requiredType.HasValue && card.Type != requiredType.Value) ||
                !IsStandardDroppableCard(card) || IsPermanentMeal(card) || excluded.Contains(card.Id) ||
                !card.IsAllowedInRun(player.RunState) || !MatchesMainDao(card, mainDaoTags)) continue;
            // Don't force a second copy. A naturally rolled duplicate stays untouched.
            if (refining && (card is not Cards.RefiningCard || player.Deck.Cards.Any(c => c.Id == card.Id))) continue;
            candidates.Add(card);
        }
        // Kai currently has only one dual-tagged wolf card. Never force that
        // same pick at every reward. Count distinct legal IDs, not their weights.
        if (mainDaoTags.Count == 1 && ModSettingsPage.ResolvePath("enslavement") is { } path &&
            mainDaoTags.Contains(path) && candidates.Select(c => c.Id).Distinct().Take(3).Count() < 3)
            candidates.Clear();
        return candidates;
    }

    internal static bool CanTakeSlot(CardModel card, bool upgraded, HashSet<ModelId> ownedImmortals)
    {
        if (upgraded && !card.IsUpgradable) return false;
        if (!ownedImmortals.Contains(card.Id)) return true;
        if (IsUniqueImmortalGu(card)) return false;
        if (!upgraded) return true;

        // 只在同名仙蛊已经存在时预览凡升仙；不要将预览卡添加到 RunState。
        var preview = card.ToMutable();
        preview.UpgradeInternal(silent: true);
        preview.FinalizeUpgradeInternal();
        return !IsUniqueImmortalGu(preview);
    }

    internal static void ReplaceCard(Player player, CardCreationResult result, CardModel canonicalCard)
    {
        var newCard = player.RunState.CreateCard(canonicalCard, player);
        if (result.Card.IsUpgraded)
        {
            newCard.UpgradeInternal();
            newCard.FinalizeUpgradeInternal();
        }
        result.ModifyCard(newCard);
    }

    private static bool IsRefiningProduct(CardModel card) =>
        card is Cards.RefinedGu or Cards.RefinementToken;

    private static bool IsCombatToken(CardModel card) =>
        card is Cards.StolenMove or Cards.BoneVolley or Cards.ArmorBladeToken or Cards.YanDiHaoLing or
            Cards.PilgrimageChoice or Cards.SpentGuMaterial;

    private static void ExcludeRefiningProducts(CardModel card, ref bool __result) =>
        __result |= IsRefiningProduct(card) || IsCombatToken(card) || card is Cards.ShengLianGu or Cards.OpeningCard or Cards.RetiredKillCard;

    // Uniform rolls allow both Token and Event. Guard even if the workshop's
    // shared pool predicate changes; this also bounds user-filtered narrow rolls.
    private static void GuardVitalRewards(Player player, ref int cardCount, ref CardCreationOptions options)
    {
        var uniform = options.RarityOdds == CardRarityOddsType.Uniform;
        var filter = options.CardPoolFilter;
        if (cardCount <= 0 || (!uniform && (filter == null || options.Source != CardCreationSource.Encounter)) ||
            !options.CardPools.Any(pool => pool is GuZhenRenCardPool)) return;

        // WithFilter mutates its receiver. Keep caller-owned options intact, even on a reroll.
        options = (options with { }).WithFilter(c => c is not (AbstractBenMingGuCard or Cards.SoulDestiny or Cards.SoulOrder or Cards.OpeningCard or Cards.RetiredKillCard)
            && !IsRefiningProduct(c) && !IsCombatToken(c) && (filter == null || filter(c)));
        if (filter == null) return;

        // A restricted pool may now be smaller than the requested number of distinct picks.
        // Respect the caller's filter; do not draw off-path or retry until full.
        cardCount = options.GetPossibleCards(player)
            .Where(c => c.IsAllowedInRun(player.RunState) && (uniform
                ? c.Rarity is not (CardRarity.Basic or CardRarity.Ancient)
                : IsStandardDroppableCard(c)))
            .DistinctBy(c => c.Id).Take(cardCount).Count();
    }

    internal static void CreateForRewardPostfix(
        Player player,
        int cardCount,
        CardCreationOptions options,
        ref IEnumerable<CardCreationResult> __result)
    {
        // A paid lead is independent of the setting. Never immediately
        // replace its target with a different resonance pick.
        if (MarketRumors.FulfillCardOffer(player, options, ref __result)) return;
        if (player.RunState.Players.Count == 1 && !ModSettingsPage.EnableMainDaoCardResonance)
        {
            return;
        }

        if (options.Source != CardCreationSource.Encounter || cardCount < 2 ||
            (options.Flags & (CardCreationFlags.NoModifyHooks | CardCreationFlags.NoCardModelModifications)) != 0)
        {
            return;
        }

        var mainDaoTags = GetPlayerMainDaoTags(player);
        if (mainDaoTags == null) return;
        var results = __result as List<CardCreationResult> ?? __result.ToList();
        __result = results;
        if (results.Count < 2)
        {
            return;
        }

        // Always give the primary path first refusal. Only a roll that already
        // has a main-path offer (or Killing, which has none) can seek a second.
        var seekSecond = mainDaoTags.Count == 0 || results.Any(r => MatchesMainDao(r.Card, mainDaoTags));
        if (seekSecond)
        {
            if (Ascension.Secondary(player) is not { } branch ||
                results.Any(r => GuZhenRenTagRules.HasEffectiveTag(r.Card, branch))) return;
            mainDaoTags = [branch];
        }
        if (!results.Exists(CanReplace)) return;

        var existingIds = results.Select(r => r.Card.Id).ToHashSet();
        var candidates = GetCandidates(player, options.GetPossibleCards(player), mainDaoTags, existingIds);

        if (candidates.Count == 0)
        {
            return;
        }

        var ownedImmortals = OwnedImmortals(player);
        var pool = new List<CardModel>(candidates.Count);
        var time = TimeMaterialFocus.Enabled(player, mainDaoTags);
        var refining = RefiningFocus.Enabled(mainDaoTags);
        var food = mainDaoTags.Contains(GuZhenRenTags.ShiDao);
        // Prefer an already rolled rare slot; never promote a white/blue slot
        // or overwrite a naturally offered wildcard to manufacture a material.
        IEnumerable<CardCreationResult> slots = Enumerable.Reverse(results);
        if (seekSecond)
        {
            var protectedTags = Pilgrimage.Primary(player);
            slots = slots.Where(s => s.Card is not FangWeiGu && !MatchesMainDao(s.Card, protectedTags));
        }
        if (time || refining || food) slots = slots.Where(s => s.Card is not FangWeiGu);
        if (time) slots = slots.OrderByDescending(s => s.Card.Rarity == CardRarity.Rare);

        // 先同稀有度；普通战斗的普通/罕见槽才允许按原规则回退。空池不掷骰。
        for (var pass = 0; pass < 2; pass++)
        {
            bool fallback = pass == 1;
            if (fallback && (seekSecond || time || refining || food || options.RarityOdds == CardRarityOddsType.BossEncounter ||
                options.Flags.HasFlag(CardCreationFlags.NoRarityModification) ||
                options.TryGetSingleRarityInPool() != null)) return;

            foreach (var slot in slots)
            {
                if (!CanReplace(slot) || (fallback && slot.Card.Rarity == CardRarity.Rare)) continue;
                foreach (var candidate in candidates)
                {
                    if (!fallback && candidate.Rarity != slot.Card.Rarity) continue;
                    if (CanTakeSlot(candidate, slot.Card.IsUpgraded, ownedImmortals)) pool.Add(candidate);
                }
                if (pool.Count == 0) continue;
                if (time && pool.Count > 1) new TimeMaterialFocus(player).WeightPool(pool);
                if (refining && pool.Count > 1) new RefiningFocus(player).WeightPool(pool);
                // In the small Soul pool, favor variety without replacing natural
                // offers, changing rarity, or preventing a second copy of a common.
                if (pool.Count > 1 && mainDaoTags.SetEquals([Cards.ExpansionDaoTags.HunDao]))
                {
                    var fresh = pool.Where(c => c.Rarity == CardRarity.Common &&
                        !player.Deck.Cards.Any(owned => owned.Id == c.Id)).ToList();
                    if (fresh.Count > 0 && fresh.Count < pool.Count) pool.AddRange(fresh);
                    // Protect the cultivation entry points as the path grows.
                    // Keep original rarity, existing choices and immortal uniqueness.
                    if (!player.Deck.Cards.Any(c => c is Cards.LingChiGu or Cards.JingHunGu))
                    {
                        var training = pool.Where(c => c is Cards.LingChiGu or Cards.JingHunGu).ToArray();
                        // Five tickets until a training card is owned. No guarantee or new RNG stream.
                        if (training.Length > 0)
                            for (var extra = 1; extra < 5; extra++) pool.AddRange(training);
                    }
                }
                var rng = options.RngOverride ?? player.PlayerRng.Rewards;
                if (rng.NextItem(pool) is { } chosen) ReplaceCard(player, slot, chosen);
                return;
            }
        }
    }

    private static void CreateForMerchantByTypePostfix(
        Player player,
        IEnumerable<CardModel> options,
        IEnumerable<CardModel> blacklist,
        CardType type,
        ref CardCreationResult __result)
    {
        TryResonateMerchantCard(player, options, blacklist, type, __result);
    }

    private static void CreateForMerchantByRarityPostfix(
        Player player,
        IEnumerable<CardModel> options,
        IEnumerable<CardModel> blacklist,
        ref CardCreationResult __result)
    {
        TryResonateMerchantCard(player, options, blacklist, null, __result);
    }

    private static void TryResonateMerchantCard(
        Player player,
        IEnumerable<CardModel> options,
        IEnumerable<CardModel> blacklist,
        CardType? requiredType,
        CardCreationResult result)
    {
        if (!CanReplace(result) || (player.RunState.Players.Count == 1 && !ModSettingsPage.EnableMainDaoCardResonance))
        {
            return;
        }

        var mainDaoTags = GetPlayerMainDaoTags(player);
        if (mainDaoTags != null && Ascension.Secondary(player) is { } branch) mainDaoTags.Add(branch);
        if (mainDaoTags is not { Count: > 0 })
        {
            return;
        }

        var originalCard = result.Card;
        var time = TimeMaterialFocus.Enabled(player, mainDaoTags);
        var refining = RefiningFocus.Enabled(mainDaoTags);
        if ((time || refining || mainDaoTags.Contains(GuZhenRenTags.ShiDao)) && originalCard is FangWeiGu) return;
        if (MatchesMainDao(originalCard, mainDaoTags))
        {
            return;
        }

        // 两个商店重载均经 Hook.ModifyMerchantCardRarity，入参可能并非最终稀有度。
        var blacklistIds = blacklist.Select(c => c.Id).ToHashSet();
        var candidates = GetCandidates(player, options, mainDaoTags, blacklistIds, requiredType, originalCard.Rarity);
        if (candidates.Count == 0) return;
        var ownedImmortals = OwnedImmortals(player);
        candidates.RemoveAll(card => !CanTakeSlot(card, originalCard.IsUpgraded, ownedImmortals));
        if (candidates.Count == 0 || player.PlayerRng.Shops.NextFloat() >= ShopResonanceChance) return;
        if (time && candidates.Count > 1) new TimeMaterialFocus(player).WeightPool(candidates);
        if (refining && candidates.Count > 1) new RefiningFocus(player).WeightPool(candidates);
        if (player.PlayerRng.Shops.NextItem(candidates) is { } chosen) ReplaceCard(player, result, chosen);
    }
}
