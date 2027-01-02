using System.Collections;
using System.Reflection;
using GZR_KZB.Cards;
using GZR_KZB.Recipes;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;

namespace GZR_KZB.Core;

// One source of truth for the shop, events, inquiry and furnace. These checks
// are also applied at commit time, not just when constructing the picker.
internal static class Pilgrimage
{
    internal static bool Solo(Player player) => player.Character is FangYuanCharacter &&
        player.RunState is RunState { GameMode: GameMode.Standard, IsCustomGame: false, Players.Count: 1 } &&
        RunManager.Instance.NetService?.Type == NetGameType.Singleplayer;

    internal static int Rank(Player player) => player.GetRelic<Parent.Relics.AbstractKongQiaoRelic>()?.Rank ?? 0;
    internal static HashSet<CardTag> Primary(Player player) => MainDaoResonanceSystem.GetPlayerMainDaoTags(player) ?? [];
    internal static string PathName(string id) => ModSettingsPage.PathName(id);
    internal static IEnumerable<(string Id,CardTag Tag)> Paths() => ModSettingsPage.PlayablePaths();
    internal static CardModel PathCard(CardTag tag) => ModelDb.AllCards.OfType<AbstractBenMingGuCard>()
        .First(card => card.Tags.Contains(tag) && OpeningDecks.For(card) != null);

    internal static IEnumerable<CardModel> Pool(Player player)
    {
        var owned = MainDaoResonanceSystem.OwnedImmortals(player);
        return CardCreationOptions.ForRoom(player, RoomType.Monster).GetPossibleCards(player)
            .Where(c => c.IsCanonical && c is GuZhenRenCardTemplate and not AbstractGuWuCard and not AbstractXuYingCard &&
                MainDaoResonanceSystem.IsStandardDroppableCard(c) && !MainDaoResonanceSystem.IsPermanentMeal(c) &&
                c is not FangWeiGu && c.IsAllowedInRun(player.RunState) && !owned.Contains(c.Id))
            .DistinctBy(c => c.Id).OrderBy(c => c.Id.Entry, StringComparer.Ordinal);
    }

    private static void ApplyLevel(CardModel source, CardModel target)
    {
        if (!source.IsUpgraded || !target.IsUpgradable) return;
        target.UpgradeInternal(silent:true);
        target.FinalizeUpgradeInternal();
    }

    internal static Task<CardModel?> Pick(PlayerChoiceContext context, Player player,
        IEnumerable<CardModel> choices, string prompt, bool cancel = true, Func<CardModel, bool>? canSelect = null) =>
        Pick(context, player, choices, new CardSelectorPrefs(new LocString("card_selection", prompt), cancel ? 0 : 1, 1)
            { Cancelable = cancel, RequireManualConfirmation = true }, canSelect);

    // canSelect sees the original option, not a preview. It must be deterministic
    // across peers. Disabled entries retain their indices but cannot be returned.
    internal static async Task<CardModel?> Pick(PlayerChoiceContext context, Player player,
        IEnumerable<CardModel> choices, CardSelectorPrefs prefs, Func<CardModel, bool>? canSelect = null)
    {
        var models = choices.ToArray();
        if (models.Length == 0) return null;
        var enabled = canSelect == null ? null : models.Select(canSelect).ToArray();
        if (enabled != null && !enabled.Any(value => value)) return null;
        var combat = CombatManager.Instance.IsInProgress && !CombatManager.Instance.IsOverOrEnding
            ? player.Creature.CombatState : null;
        var previews = new List<CardModel>(models.Length);
        try
        {
            for (int i = 0; i < models.Length; i++)
            {
                var model = models[i];
                var source = model.CanonicalInstance;
                var preview = combat != null ? combat.CreateCard(source, player) : player.RunState.CreateCard(source, player);
                previews.Add(preview);
                ApplyLevel(model, preview);
                if (enabled != null) GridExclusions.Register(preview, enabled[i]);
            }
            var pick = (await CardSelectCmd.FromSimpleGrid(context, previews, player, prefs)).FirstOrDefault();
            var index = pick == null ? -1 : previews.FindIndex(c => ReferenceEquals(c, pick));
            // A scripted or remote selection can bypass the local click handler.
            if (index < 0 || enabled?[index] == false || canSelect?.Invoke(models[index]) == false) return null;
            return models[index];
        }
        finally
        {
            if (enabled != null)
                foreach (var preview in previews) GridExclusions.Release(preview);
            foreach (var preview in previews)
                if (combat != null) combat.RemoveCard(preview);
                else player.RunState.RemoveCard(preview);
        }
    }

    internal static async Task<bool> Grant(Player player, CardModel model)
    {
        if (!Solo(player) || !player.Creature.IsAlive || !Pool(player).Any(c => c.Id == model.Id) ||
            !MainDaoResonanceSystem.CanTakeSlot(model.CanonicalInstance, model.IsUpgraded,
                MainDaoResonanceSystem.OwnedImmortals(player))) return false;
        var card = player.RunState.CreateCard(model.CanonicalInstance, player);
        ApplyLevel(model, card);
        card.FloorAddedToDeck = player.RunState.TotalFloor;
        var result = await CardPileCmd.Add(card, PileType.Deck, CardPilePosition.Bottom, null, false);
        // Entry modifiers such as a Toxic Egg can swap in a different physical
        // copy. Do not leave the requested card behind in the run's card table.
        if (card.Pile == null && player.RunState.ContainsCard(card)) player.RunState.RemoveCard(card);
        if (!result.success || result.cardAdded.Pile != player.Deck) return false;
        var added = result.cardAdded;
        if (LocalContext.IsMe(player)) SaveManager.Instance.MarkCardAsSeen(added);
        if (!player.DiscoveredCards.Contains(added.Id)) player.DiscoveredCards.Add(added.Id);
        added.Pile?.InvokeCardAddFinished();
        CardCmd.PreviewCardPileAdd([result], 1.5f);
        return true;
    }

    // Native ingredient classes are internal on both workshop builds. Bind only
    // the read-only recipe interface, never the crafting or removal callbacks.
    private const BindingFlags Members = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private static readonly PropertyInfo? NativeSlots = typeof(Parent.Relics.AbstractRecipeRelic).GetProperty("Ingredients", Members);
    private static readonly PropertyInfo? NativeMove = typeof(Parent.Relics.AbstractRecipeRelic).GetProperty("RewardCard", Members);
    private static readonly MethodInfo? NativeMatch = ParentMod.FindType("Systems.RecipeIngredient")?.GetMethod("Matches", Members, [typeof(CardModel)]);

    private static IEnumerable<(CardModel Move, Func<CardModel,bool>[] Slots)> Formulas(Player player)
    {
        foreach (var formula in ExtensionRecipeCraftSystem.GetAvailableRecipes(player).Where(r => !r.IsMelted))
            yield return (formula.RewardCard, formula.Ingredients.Select(i => (Func<CardModel,bool>)i.Accepts).ToArray());
        if (NativeMatch?.ReturnType != typeof(bool)) yield break;
        foreach (var recipe in player.Relics.OfType<Parent.Relics.AbstractRecipeRelic>().Where(r => !r.IsMelted && !r.IsCrafted))
        {
            if (NativeMove?.GetValue(recipe) is not CardModel move || NativeSlots?.GetValue(recipe) is not IEnumerable slots) continue;
            var matchers = slots.Cast<object>().Select(s =>
            {
                var matches = NativeMatch.CreateDelegate<Func<CardModel,bool>>(s);
                return (Func<CardModel,bool>)(card => card is FangWeiGu { IsUpgraded: true } || matches(card));
            }).ToArray();
            yield return (move, matchers);
        }
    }

    // Maximum bipartite matching: an upgraded core may fit an auxiliary slot
    // as well. A wildcard or the same physical card cannot pay two costs.
    private static int Filled(Func<CardModel,bool>[] slots, IReadOnlyList<CardModel> deck)
    {
        var assigned = new int[deck.Count];
        bool Place(int slot, bool[] seen)
        {
            for (int i = 0; i < deck.Count; ++i)
            {
                if (seen[i] || deck[i] is OpeningCard || !slots[slot](deck[i])) continue;
                seen[i] = true;
                if (assigned[i] != 0 && !Place(assigned[i]-1, seen)) continue;
                assigned[i] = slot+1;
                return true;
            }
            return false;
        }
        var count = 0;
        for (int s = 0; s < slots.Length; ++s) if (Place(s, new bool[deck.Count])) count++;
        return count;
    }

    internal static IEnumerable<(CardModel Move, CardModel Material)> Missing(Player player)
    {
        var pool = Pool(player).ToArray();
        var previews = new Dictionary<ModelId,CardModel>();
        var deck = player.Deck.Cards.ToList();
        foreach (var (move, slots) in Formulas(player))
        {
            var filled = Filled(slots, deck);
            if (filled == slots.Length) continue;
            bool Helps(CardModel c)
            {
                if (!slots.Any(matches => matches(c))) return false;
                deck.Add(c);
                var helps = Filled(slots, deck) > filled;
                deck.RemoveAt(deck.Count - 1);
                return helps;
            }
            foreach (var card in pool)
            {
                if (Helps(card)) { yield return (move, card); continue; }
                if (!card.IsUpgradable) continue;
                if (!previews.TryGetValue(card.Id, out var plus))
                {
                    plus = card.ToMutable();
                    plus.UpgradeInternal(silent:true);
                    plus.FinalizeUpgradeInternal();
                    previews.Add(card.Id, plus);
                }
                if (Helps(plus)) yield return (move, plus);
            }
        }
    }
}
