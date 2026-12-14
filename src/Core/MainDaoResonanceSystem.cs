using System.Reflection;
using GuZhenRen.Cards;
using GuZhenRen.Tags;
using GZR_KZB.Recipes;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Runs;

namespace GZR_KZB.Core;

/// <summary>
/// 主修道“道痕共鸣”系统（可在游戏内 Mod 设置页独立开关）：
/// 根据玩家牌组中的本命蛊自动锁定主修流派。
/// 1. 战斗掉牌保底：每次战斗奖励至少包含 1 张主修流派的牌（尽量保持原槽位稀有度）。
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

        var gzrAssembly = typeof(GuZhenRen.Entry).Assembly;
        var abstractRecipeRelicType = gzrAssembly.GetType("GuZhenRen.Relics.AbstractRecipeRelic");
        _baseRecipeRewardCardProp = abstractRecipeRelicType?.GetProperty(
            "RewardCard",
            BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

        var dropSystemType = gzrAssembly.GetType("GuZhenRen.Systems.ShaZhaoRecipeDropSystem");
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

    private static HashSet<CardTag>? GetPlayerMainDaoTags(Player? player)
    {
        if (player?.Deck?.Cards == null)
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

        // Never apply a local preference to other characters or to multiplayer runs.
        if (mainTags is not { Count: > 0 }) return null;
        if (player.RunState.Players.Count == 1 && ModSettingsPage.PreferredTag() is { } preferred)
            return [preferred];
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

    private static void GetUnownedRecipesPostfix(Player player, ref List<RelicModel> __result)
    {
        if (!ModSettingsPage.EnableMainDaoRecipePriority || __result.Count <= 1)
        {
            return;
        }

        var mainDaoTags = GetPlayerMainDaoTags(player);
        if (mainDaoTags == null)
        {
            return;
        }

        var preferred = new List<RelicModel>();
        foreach (var relic in __result)
        {
            var rewardCard = GetRecipeRewardCard(relic);
            if (rewardCard != null && MatchesMainDao(rewardCard, mainDaoTags))
            {
                preferred.Add(relic);
            }
        }

        if (preferred.Count > 0)
        {
            __result = preferred;
        }
    }

    private static bool IsStandardDroppableCard(CardModel card)
    {
        if (card.Rarity is not (CardRarity.Common or CardRarity.Uncommon or CardRarity.Rare))
        {
            return false;
        }

        if (card is AbstractBenMingGuCard or AbstractShaZhaoCard)
        {
            return false;
        }

        return true;
    }

    private static bool IsUniqueImmortalGu(CardModel card)
    {
        return card is GuZhenRenCardTemplate template
            && template.Rank >= 6
            && card is not AbstractShaZhaoCard
            && (card is AbstractBenMingGuCard || card.Rarity != CardRarity.Token);
    }

    private static bool IsOwnedUniqueImmortalGu(Player player, CardModel card)
    {
        if (!IsUniqueImmortalGu(card))
        {
            return false;
        }

        return player.Deck.Cards.Any(owned => owned.Id == card.Id && IsUniqueImmortalGu(owned));
    }

    private static CardModel CreateReplacementCard(Player player, CardModel canonicalCard, bool shouldUpgrade)
    {
        var newCard = player.RunState.CreateCard(canonicalCard, player);
        if (shouldUpgrade && newCard.IsUpgradable)
        {
            newCard.UpgradeInternal();
            newCard.FinalizeUpgradeInternal();
            if (IsOwnedUniqueImmortalGu(player, newCard))
            {
                return player.RunState.CreateCard(canonicalCard, player);
            }
        }

        return newCard;
    }

    private static void CreateForRewardPostfix(
        Player player,
        int cardCount,
        CardCreationOptions options,
        ref IEnumerable<CardCreationResult> __result)
    {
        if (!ModSettingsPage.EnableMainDaoCardResonance)
        {
            return;
        }

        if (options.Source != CardCreationSource.Encounter || cardCount < 2)
        {
            return;
        }

        var mainDaoTags = GetPlayerMainDaoTags(player);
        if (mainDaoTags == null)
        {
            return;
        }

        var results = __result as List<CardCreationResult> ?? __result.ToList();
        if (results.Count < 2)
        {
            return;
        }

        if (results.Any(r => MatchesMainDao(r.Card, mainDaoTags)))
        {
            return;
        }

        var existingIds = results.Select(r => r.Card.Id).ToHashSet();
        var candidates = options.GetPossibleCards(player)
            .Where(c => c.IsAllowedInRun(player.RunState))
            .Where(IsStandardDroppableCard)
            .Where(c => !IsOwnedUniqueImmortalGu(player, c))
            .Where(c => !existingIds.Contains(c.Id))
            .Where(c => MatchesMainDao(c, mainDaoTags))
            .ToList();

        if (candidates.Count == 0)
        {
            return;
        }

        var replaceIndex = -1;
        List<CardModel>? pool = null;

        // 优先从最后一个槽位往前找，尽量替换同稀有度槽位，避免降级稀有卡
        for (var i = results.Count - 1; i >= 0; i--)
        {
            var slotRarity = results[i].Card.Rarity;
            if (slotRarity is not (CardRarity.Common or CardRarity.Uncommon or CardRarity.Rare))
            {
                continue;
            }

            var sameRarityCandidates = candidates.Where(c => c.Rarity == slotRarity).ToList();
            if (sameRarityCandidates.Count > 0)
            {
                replaceIndex = i;
                pool = sameRarityCandidates;
                break;
            }
        }

        if (pool == null)
        {
            // Boss 战或单一稀有度奖励池下，若主修流派没有对应稀有度牌，则保留原奖励不降级
            if (options.RarityOdds == CardRarityOddsType.BossEncounter ||
                options.TryGetSingleRarityInPool() != null)
            {
                return;
            }

            for (var i = results.Count - 1; i >= 0; i--)
            {
                var slotRarity = results[i].Card.Rarity;
                if (slotRarity is CardRarity.Common or CardRarity.Uncommon)
                {
                    replaceIndex = i;
                    pool = candidates;
                    break;
                }
            }

            if (pool == null)
            {
                return;
            }
        }

        var originalCard = results[replaceIndex].Card;
        var rng = options.RngOverride ?? player.PlayerRng.Rewards;
        var chosenCanonical = rng.NextItem(pool);
        if (chosenCanonical == null)
        {
            return;
        }

        var newCard = CreateReplacementCard(player, chosenCanonical, originalCard.IsUpgraded);
        results[replaceIndex].ModifyCard(newCard);
        __result = results;
    }

    private static void CreateForMerchantByTypePostfix(
        Player player,
        IEnumerable<CardModel> options,
        IEnumerable<CardModel> blacklist,
        CardType type,
        ref CardCreationResult __result)
    {
        TryResonateMerchantCard(player, options, blacklist, type, null, ref __result);
    }

    private static void CreateForMerchantByRarityPostfix(
        Player player,
        IEnumerable<CardModel> options,
        IEnumerable<CardModel> blacklist,
        CardRarity rarity,
        ref CardCreationResult __result)
    {
        TryResonateMerchantCard(player, options, blacklist, null, rarity, ref __result);
    }

    private static void TryResonateMerchantCard(
        Player player,
        IEnumerable<CardModel> options,
        IEnumerable<CardModel> blacklist,
        CardType? requiredType,
        CardRarity? requiredRarity,
        ref CardCreationResult __result)
    {
        if (!ModSettingsPage.EnableMainDaoCardResonance)
        {
            return;
        }

        var mainDaoTags = GetPlayerMainDaoTags(player);
        if (mainDaoTags == null)
        {
            return;
        }

        var originalCard = __result.Card;
        if (MatchesMainDao(originalCard, mainDaoTags))
        {
            return;
        }

        var targetRarity = requiredRarity ?? originalCard.Rarity;
        if (targetRarity is not (CardRarity.Common or CardRarity.Uncommon or CardRarity.Rare))
        {
            return;
        }

        var blacklistIds = blacklist.Select(c => c.Id).ToHashSet();

        var candidates = options
            .Where(IsStandardDroppableCard)
            .Where(c => c.IsAllowedInRun(player.RunState))
            .Where(c => !IsOwnedUniqueImmortalGu(player, c))
            .Where(c => !blacklistIds.Contains(c.Id))
            .Where(c => !requiredType.HasValue || c.Type == requiredType.Value)
            .Where(c => c.Rarity == targetRarity)
            .Where(c => MatchesMainDao(c, mainDaoTags))
            .ToList();

        if (candidates.Count == 0)
        {
            return;
        }

        if (player.PlayerRng.Shops.NextFloat() >= ShopResonanceChance)
        {
            return;
        }

        var chosenCanonical = player.PlayerRng.Shops.NextItem(candidates);
        if (chosenCanonical == null)
        {
            return;
        }

        var newCard = CreateReplacementCard(player, chosenCanonical, originalCard.IsUpgraded);
        __result.ModifyCard(newCard);
    }
}
