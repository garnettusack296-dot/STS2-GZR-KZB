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

// Every peer applies the parent's managed selection to the same owner. Only the
// local player's pending draft controls the tooltip, never another player's deck.
internal static class OpeningDeckBridge
{
    private sealed record Draft(RunState Run, Player Player, CardModel[] Originals, bool Multiplayer);
    private static readonly Dictionary<ulong, Draft> Drafts = new();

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
            OpeningDraftSave.Initialize();
            harmony.Patch(AccessTools.Method(typeof(Player), nameof(Player.SyncWithSerializedPlayer)),
                postfix: new HarmonyMethod(typeof(OpeningDeckBridge), nameof(AfterPlayerSync)));
            harmony.Patch(AccessTools.Method(typeof(RunManager), nameof(RunManager.SetUpSavedMultiplayer)),
                postfix: new HarmonyMethod(typeof(OpeningDeckBridge), nameof(AfterLoad)));
            harmony.Patch(AccessTools.Method(typeof(RunManager), nameof(RunManager.SetUpNewMultiplayer)),
                postfix: new HarmonyMethod(typeof(OpeningDeckBridge), nameof(BeginParty)));
        }
        catch (Exception ex) { Entry.Logger.Warn($"[Opening] Optional opening hooks unavailable: {ex.Message}"); }
    }

    private static void Clear() => Drafts.Clear();

    private static bool Eligible(Player p) => p.Character is FangYuanCharacter &&
        p.RunState is { GameMode: GameMode.Standard or GameMode.Dread, IsCustomGame: false,
            TotalFloor: <= 1, ActFloor: <= 1, CurrentActIndex: 0 } run &&
        run.Players.Contains(p);

    private static bool Pristine(CardModel c) => c.Rarity == CardRarity.Basic && !c.IsUpgraded &&
        c.Enchantment == null && c.Affliction == null && c.IsRemovable && !c.IsDupe && !c.IsClone;

    private static void Begin(RunState __0)
    {
        Clear();
        if (__0.Players is [var player]) Capture(__0, player, multiplayer: false);
    }

    private static void BeginParty(RunState __0)
    {
        Clear();
        foreach (var player in __0.Players)
            if (Capture(__0, player, multiplayer: true)) OpeningDraftSave.Set(__0, player.NetId, true);
    }

    private static void AfterLoad(RunState __0, ref Task __result) => __result = Restore(__result, __0);

    private static async Task Restore(Task setup, RunState run)
    {
        await setup;
        if (!ReferenceEquals(run, RunManager.Instance.DebugOnlyGetState())) return;
        Clear();
        // A host can save just before the first event. Never infer a pending
        // choice from an old save merely because it contains nine basic cards.
        foreach (var player in run.Players)
            if (OpeningDraftSave.Pending(run, player.NetId) && !Capture(run, player, multiplayer: true, rebind: true))
                OpeningDraftSave.Set(run, player.NetId, false);
    }

    private static void AfterPlayerSync(Player __instance)
    {
        // Before entering a room WaitForSync recreates every remote player's
        // cards. Rebind only an existing ticket, never a settled or unrelated one.
        if (!Drafts.TryGetValue(__instance.NetId, out var draft) || !draft.Multiplayer || draft.Player != __instance) return;
        if (!Capture(draft.Run, __instance, multiplayer: true, rebind: true)) Retire(draft);
    }

    private static bool Capture(RunState run, Player player, bool multiplayer, bool rebind = false)
    {
        if (!Eligible(player) || player.RunState != run || player.Deck.Cards.Any(c => c is AbstractBenMingGuCard)) return false;
        // Match the exact starter identities, not every removable card or the first nine.
        // A later sync can include unrelated additions, even extra basic cards.
        var cards = player.Deck.Cards.Where(c => rebind ? c is Gu.YueGuangGu or Gu.YuPiGu or Gu.XiaoGuangGu :
            c.Rarity == CardRarity.Basic).ToArray();
        if (cards.Length != 9 || cards.Count(c => c is Gu.YueGuangGu) != 4 ||
            cards.Count(c => c is Gu.YuPiGu) != 4 || cards.Count(c => c is Gu.XiaoGuangGu) != 1 ||
            !cards.All(Pristine)) return false;
        Drafts[player.NetId] = new Draft(run, player, cards, multiplayer);
        return true;
    }

    private static void Retire(Draft draft)
    {
        Drafts.Remove(draft.Player.NetId);
        if (draft.Multiplayer) OpeningDraftSave.Set(draft.Run, draft.Player.NetId, false);
    }

    private static bool StillValid(Draft draft) => draft.Run == draft.Player.RunState && Eligible(draft.Player) && draft.Originals.All(c =>
        draft.Player.Deck.Cards.Contains(c) && Pristine(c));

    private static void Preview(CardModel __instance, ref IEnumerable<IHoverTip> __result)
    {
        if (__instance is not AbstractBenMingGuCard || LocalContext.NetId is not { } local ||
            !Drafts.TryGetValue(local, out var draft) || !StillValid(draft) ||
            (__instance.IsMutable && __instance.Owner is { } owner && owner != draft.Player) ||
            draft.Player.Deck.Cards.Any(c => c is AbstractBenMingGuCard) || OpeningDecks.For(__instance) is not { } deck) return;
        var body = string.Join("\n", deck.GroupBy(c => c.Id).Select(g => $"{g.First().Title} ×{g.Count()}"));
        __result = __result.Prepend(new HoverTip(new LocString("card_keywords", "GZR_KZB_OPENING.title"), body));
    }

    private static void AfterSelection(Player __1, CardModel __2, ref Task __result)
    {
        if (Drafts.TryGetValue(__1.NetId, out var draft) && draft.Player == __1)
            __result = Finish(__result, draft, __2);
    }

    private static async Task Finish(Task original, Draft draft, CardModel selection)
    {
        // Keep the parent's health cost, choice validation, discovery and net action intact.
        await original;
        var p = draft.Player;
        if (!ReferenceEquals(Drafts.GetValueOrDefault(p.NetId), draft)) return;
        if (!p.Deck.Cards.Any(c => c is AbstractBenMingGuCard && c.Id == selection.Id)) return;
        Retire(draft);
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
