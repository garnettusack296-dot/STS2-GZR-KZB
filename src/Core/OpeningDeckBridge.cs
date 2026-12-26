using System.Reflection;
using GZR_KZB.Cards;
using HarmonyLib;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;

namespace GZR_KZB.Core;

// There is one local run. Only a fresh single-player setup arms a draft; never infer
// eligibility from a save that happens to have nine basics and no Vital Gu.
internal static class OpeningDeckBridge
{
    private sealed record Draft(Player Player, CardModel[] Originals);
    private static Draft? _draft;

    internal static void Initialize(Type coordinator)
    {
        var add = coordinator.GetMethod("AddToDeck", BindingFlags.NonPublic | BindingFlags.Static,
            [typeof(PlayerChoiceContext), typeof(Player), typeof(CardModel)]);
        if (add?.ReturnType != typeof(Task))
        {
            Entry.Logger.Warn("[Opening] No compatible Vital Gu commit. Keeping the original deck.");
            return;
        }
        var harmony = new Harmony(Entry.ModId + ".OpeningDeck");
        try
        {
            harmony.Patch(AccessTools.Method(typeof(RunManager), nameof(RunManager.CleanUp)),
                prefix: new HarmonyMethod(typeof(OpeningDeckBridge), nameof(Clear)));
            harmony.Patch(add, postfix: new HarmonyMethod(typeof(OpeningDeckBridge), nameof(AfterSelection)));
            harmony.Patch(AccessTools.Method(typeof(RunManager), nameof(RunManager.SetUpNewSingleplayer)),
                postfix: new HarmonyMethod(typeof(OpeningDeckBridge), nameof(Begin)));
            harmony.Patch(AccessTools.PropertyGetter(typeof(CardModel), nameof(CardModel.HoverTips)),
                postfix: new HarmonyMethod(typeof(OpeningDeckBridge), nameof(Preview)));
        }
        catch (Exception ex) { Entry.Logger.Warn($"[Opening] Optional opening hooks unavailable: {ex.Message}"); }
    }

    private static void Clear() => _draft = null;

    private static bool Eligible(Player p) => p.Character is FangYuanCharacter &&
        p.RunState is { GameMode: GameMode.Standard, IsCustomGame: false, TotalFloor: <= 1, ActFloor: <= 1, CurrentActIndex: 0 } run &&
        run.Players.Count == 1 && run.Players[0] == p;

    private static bool Pristine(CardModel c) => c.Rarity == CardRarity.Basic && !c.IsUpgraded &&
        c.Enchantment == null && c.Affliction == null && c.IsRemovable && !c.IsDupe && !c.IsClone;

    private static void Begin(RunState __0)
    {
        Clear();
        if (__0.Players is not [var player] || !Eligible(player) ||
            player.Deck.Cards.Any(c => c is AbstractBenMingGuCard)) return;
        // Match the exact starter identities, not every removable card or the first nine.
        // Keep curses, modifiers and unrelated cards in their original slots.
        var cards = player.Deck.Cards.Where(c => c.Rarity == CardRarity.Basic).ToArray();
        if (cards.Length != 9 || cards.Count(c => c is Gu.YueGuangGu) != 4 ||
            cards.Count(c => c is Gu.YuPiGu) != 4 || cards.Count(c => c is Gu.XiaoGuangGu) != 1 ||
            !cards.All(Pristine)) return;
        _draft = new Draft(player, cards);
    }

    private static bool StillValid(Draft draft) => Eligible(draft.Player) && draft.Originals.All(c =>
        draft.Player.Deck.Cards.Contains(c) && Pristine(c));

    private static void Preview(CardModel __instance, ref IEnumerable<IHoverTip> __result)
    {
        if (_draft is not { } draft || __instance is not AbstractBenMingGuCard || !StillValid(draft) ||
            draft.Player.Deck.Cards.Any(c => c is AbstractBenMingGuCard) || OpeningDecks.For(__instance) is not { } deck) return;
        var body = string.Join("\n", deck.GroupBy(c => c.Id).Select(g => $"{g.First().Title} ×{g.Count()}"));
        __result = __result.Prepend(new HoverTip(new LocString("card_keywords", "GZR_KZB_OPENING.title"), body));
    }

    private static void AfterSelection(Player __1, CardModel __2, ref Task __result)
    {
        if (_draft is { } draft && draft.Player == __1)
            __result = Finish(__result, draft, __2);
    }

    private static async Task Finish(Task original, Draft draft, CardModel selection)
    {
        // Keep the parent's health cost, choice validation, discovery and net action intact.
        await original;
        if (!ReferenceEquals(_draft, draft)) return;
        var p = draft.Player;
        if (!p.Deck.Cards.Any(c => c is AbstractBenMingGuCard && c.Id == selection.Id)) return;
        Clear();
        try
        {
            if (!StillValid(draft) || p.Deck.Cards.Count(c => c is AbstractBenMingGuCard) != 1 ||
                OpeningDecks.For(selection) is not { Length: 9 } chosen) return;
            Replace(draft, chosen);
            Entry.Logger.Info($"[Opening] {selection.Id.Entry} → 9 starters ({ParentMod.Id}).");
        }
        catch (Exception ex) { Entry.Logger.Warn($"[Opening] Could not finish starter selection: {ex}"); }
    }

    private static void Replace(Draft draft, CardModel[] chosen)
    {
        var player = draft.Player;
        var deck = player.Deck;
        var run = player.RunState;
        var before = deck.Cards.ToArray();
        var slots = draft.Originals.OrderBy(c => c is Gu.YueGuangGu ? 0 : c is Gu.YuPiGu ? 1 : 2).ToArray();
        var swaps = new List<(int Index, CardModel Original, CardModel New)>();
        try
        {
            for (var i = 0; i < slots.Length; i++)
            {
                if (slots[i].Id == chosen[i].Id) continue;
                if (chosen[i] is not OpeningCard || chosen[i].Rarity != CardRarity.Basic)
                    throw new InvalidOperationException($"Unexpected starter {chosen[i].Id}");
                var card = run.CreateCard(chosen[i], player);
                swaps.Add((Array.IndexOf(before, slots[i]), slots[i], card));
                card.FloorAddedToDeck = slots[i].FloorAddedToDeck;
            }
            // Initial inventory, not nine rewards / nine merchant removals. All cards have
            // owners and valid slots before the first mutation, no async gaps during commit.
            foreach (var s in swaps)
            {
                deck.RemoveInternal(s.Original, silent: true);
                deck.AddInternal(s.New, s.Index, silent: true);
            }
        }
        catch
        {
            foreach (var s in swaps)
                if (deck.Cards.Contains(s.New)) deck.RemoveInternal(s.New, silent: true);
            foreach (var s in swaps.OrderBy(x => x.Index))
                if (!deck.Cards.Contains(s.Original)) deck.AddInternal(s.Original, s.Index, silent: true);
            foreach (var s in swaps) run.RemoveCard(s.New);
            throw;
        }
        foreach (var s in swaps) run.RemoveCard(s.Original);
        deck.InvokeContentsChanged();
        deck.InvokeCardAddFinished();
        foreach (var item in swaps.DistinctBy(s => s.New.Id))
        {
            if (!player.DiscoveredCards.Contains(item.New.Id)) player.DiscoveredCards.Add(item.New.Id);
            if (LocalContext.IsMe(player)) SaveManager.Instance.MarkCardAsSeen(item.New);
        }
    }
}
