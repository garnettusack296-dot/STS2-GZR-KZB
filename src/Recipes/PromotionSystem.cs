using GZR_KZB.Cards;
using GZR_KZB.Core;
using GZR_KZB.Shazhao;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Saves;

namespace GZR_KZB.Recipes;

// This is a normal camp action, not a free killer-move recipe. A single physical
// card is exchanged. Catalysts are checked, never spent. Nothing is rolled.
internal static class PromotionSystem
{
    private static readonly Lazy<ILookup<ModelId, CardModel>> Ordinary = new(() =>
        PromotionRoutes.Steps().ToLookup(edge => edge.Source.Id, edge => edge.Result));
    private static readonly Lazy<BranchGu[]> Branches = new(() => ModelDb.AllCards.OfType<BranchGu>()
        .OrderBy(c => c.SourcePath, StringComparer.Ordinal).ToArray());

    internal static bool HasRoutes(Player player) => player.Character is FangYuanCharacter &&
        player.Deck.Cards.Any(card => Options(player, card).Any());

    private static bool IsSource(Player player, CardModel card) => player.Character is FangYuanCharacter &&
        card is GuZhenRenCardTemplate and not AbstractBenMingGuCard and not AbstractGuWuCard and not AbstractXuYingCard &&
        card.IsMutable && card.Owner == player && card.Pile == player.Deck && player.Deck.Cards.Contains(card) &&
        card.IsRemovable && card.Enchantment == null && !card.IsClone && !card.IsDupe;

    private static IEnumerable<CardModel> Products(Player player, CardModel card)
    {
        bool Has<T>() where T : CardModel => player.Deck.Cards.Any(c => c is T && c != card);
        switch (card)
        {
            // Recipes adapted for the actual starting deck: a single Small Light is
            // enough as a catalyst, and one can always take the Jade Skin branch.
            case Gu.YueGuangGu:
                if (Has<Gu.XiaoGuangGu>()) yield return ModelDb.Card<YueMangGu>();
                if (Has<Gu.YuPiGu>()) yield return ModelDb.Card<YueNiShang>();
                if (Has<XuanFengGu>()) yield return ModelDb.Card<YueXuanGu>();
                if (Has<PanShiGu>()) yield return ModelDb.Card<YueHenGu>();
                yield break;
            case Gu.YuPiGu:
                if (Has<Gu.YueGuangGu>()) yield return ModelDb.Card<YueNiShang>();
                yield break;
            case YueNiShang:
                yield return ModelDb.Card<BaoYueGuangWangGu>();
                break;
            case DouShuaiHua:
                yield return ModelDb.Card<DouShuaiDengGu>();
                break;
            case ShangGuJianJiaoBian:
                yield return ModelDb.Card<JianJiaoXianGu>();
                yield break;
            case BuGuaGuiBianHua:
                yield return ModelDb.Card<BuGuaGuiXianGu>();
                yield break;
            case BaiBaShiNu:
                yield return ModelDb.Card<BaiBaShiNuXianGu>();
                yield break;
            case Gu.WanWo:
                yield return ModelDb.Card<WanWoXianGu>();
                yield break;
            case WanWoXianGu when Has<JianJiaoXianGu>():
            case JianJiaoXianGu when Has<WanWoXianGu>():
                yield return ModelDb.Card<WanJiao>();
                yield break;
        }

        // Cards with no printed rank (techniques) can be adapted, not confused
        // with a high-rank immortal. A dual-path card opens both endpoints.
        if (card is not GuZhenRenCardTemplate { Rank: >= 0 and <= 5 } || card is BranchGu or WanJiao ||
            card is not RefinedGu && !MainDaoResonanceSystem.IsStandardDroppableCard(card)) yield break;
        foreach (var next in Ordinary.Value[card.Id]) yield return next;
        // The Human branch still accepts the old Gu materials. This does not
        // give those cards Human tags, resonance or any other Human branch.
        foreach (var branch in Branches.Value)
            if ((ModSettingsPage.ResolvePath(branch.SourcePath) is { } tag && card.Tags.Contains(tag)) ||
                (branch is CaiJianGu && card.Tags.Contains(GuZhenRenTags.GuChongDao)))
                yield return branch;
    }

    internal static IEnumerable<CardModel> Options(Player player, CardModel source)
    {
        if (!IsSource(player, source)) yield break;
        foreach (var target in Products(player, source).DistinctBy(c => c.Id))
        {
            if (target.Id == source.Id || !target.IsAllowedInRun(player.RunState) ||
                target is AbstractBenMingGuCard or AbstractShaZhaoCard or AbstractGuWuCard or AbstractXuYingCard ||
                target is not RefinedGu && !MainDaoResonanceSystem.IsStandardDroppableCard(target)) continue;
            // Unique endpoints cannot be farmed, even if an egg or a modifier would
            // change the printed rank after the card enters the deck.
            if (player.Deck.Cards.Any(c => c.Id == target.Id) &&
                (target is BranchGu or WanJiao or GuZhenRenCardTemplate { Rank: >= 6 } ||
                 target is not RefinedGu && target.IsUpgradable && CanBecomeImmortal(target))) continue;
            yield return target;
        }
    }

    private static bool CanBecomeImmortal(CardModel card)
    {
        var copy = card.ToMutable();
        copy.UpgradeInternal(silent: true);
        copy.FinalizeUpgradeInternal();
        return copy is GuZhenRenCardTemplate { Rank: >= 6 };
    }

    private static CardModel MakeProduct(Player player, CardModel model, CardModel source)
    {
        var result = player.RunState.CreateCard(model, player);
        if (source.IsUpgraded && result.IsUpgradable)
        {
            result.UpgradeInternal(silent: true);
            result.FinalizeUpgradeInternal();
        }
        return result;
    }

    // The native deck preview's Back action focuses the last selected card.
    // Keep Close available but never let an empty preview open in the first place.
    internal static CardSelectorPrefs SourcePrefs =>
        new(new LocString("card_selection", "GZR_KZB_REFINE_SOURCE"), 1)
            { Cancelable = true, RequireManualConfirmation = true };

    internal static async Task<bool> TryRefine(Player player)
    {
        while (HasRoutes(player))
        {
            var source = (await CardSelectCmd.FromDeckGeneric(player, SourcePrefs,
                c => Options(player, c).Any())).FirstOrDefault();
            if (source == null) return false;
            var targets = Options(player, source).ToList();
            if (targets.Count == 0) return false;
            var target = await ChooseProduct(player, source, targets);
            if (target != null) return await Commit(player, source, target);
            // Back from products reopens the deck, not the campfire.
        }
        return false;
    }

    private static async Task<CardModel?> ChooseProduct(Player player, CardModel source, IReadOnlyList<CardModel> targets)
    {
        var previews = new List<CardModel>();
        try
        {
            // The native grid needs owned, mutable models. It must never see a
            // canonical template or actually put a preview in the permanent deck.
            foreach (var target in targets) previews.Add(MakeProduct(player, target, source));
            var prompt = new LocString("card_selection", "GZR_KZB_REFINE_RESULT");
            prompt.Add("Source", source.Title);
            var choice = (await CardSelectCmd.FromSimpleGrid(new BlockingPlayerChoiceContext(), previews, player,
                CampSelection.Prefs(prompt))).FirstOrDefault();
            var index = choice is null ? -1 : previews.IndexOf(choice);
            return index >= 0 ? targets[index] : null;
        }
        finally
        {
            foreach (var preview in previews) player.RunState.RemoveCard(preview);
        }
    }

    internal static async Task<bool> Commit(Player player, CardModel source, CardModel target)
    {
        // Recompute after the UI closes. Never trust a stale pick or the same
        // title on a different physical card, and never spend before acceptance.
        if (!target.IsCanonical || !Options(player, source).Contains(target)) return false;
        var reward = MakeProduct(player, target, source);
        reward.FloorAddedToDeck = player.RunState.TotalFloor;
        var result = await CardPileCmd.Add(reward, PileType.Deck, CardPilePosition.Bottom, null, false);
        if (!result.success || result.cardAdded.Pile != player.Deck)
        {
            if (reward.Pile == null && player.RunState.ContainsCard(reward)) player.RunState.RemoveCard(reward);
            return false;
        }
        await ExtensionRecipeCraftSystem.ConsumeIngredients([source]);
        var added = result.cardAdded;
        if (LocalContext.IsMe(player)) SaveManager.Instance.MarkCardAsSeen(added);
        if (!player.DiscoveredCards.Contains(added.Id)) player.DiscoveredCards.Add(added.Id);
        added.Pile?.InvokeCardAddFinished();
        CardCmd.PreviewCardPileAdd([result], 2f);
        return true;
    }
}
