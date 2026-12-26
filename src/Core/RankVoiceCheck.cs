#if COMBAT_CHECK
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.RestSite;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Encounters.Mocks;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.TestSupport;
using STS2RitsuLib.Data;

namespace GZR_KZB.Core;

internal static class RankVoiceCheck
{
    internal static async Task Run(Player player, CombatState combat, RunState run)
    {
        await CheckFeiJian(player, combat, run);
        CheckVoice(player);
    }

    private static bool _reachedPlayback;

    // Run last: a muted call must never reach here. Never play or load audio in tests.
    private static bool StopPlayback()
    {
        _reachedPlayback = true;
        return false;
    }

    private static void CheckVoice(Player player)
    {
        if (!new GzrKzbSettings().EnableRankNineVoice) throw new InvalidOperationException("Rank-nine voice default off");
        var settings = ModDataStore.For(Entry.ModId).Get<GzrKzbSettings>("settings");
        var previous = settings.EnableRankNineVoice;
        var play = ParentMod.FindType("Systems.ApertureVoiceSystem")?.GetMethod("PlayForRank", [typeof(Player), typeof(int)])
            ?? throw new InvalidOperationException("No aperture voice entry");
        var probe = new Harmony(Entry.ModId + ".Test.RankVoice");
        probe.Patch(play, prefix: new HarmonyMethod(typeof(RankVoiceCheck), nameof(StopPlayback)) { priority = Priority.Last });
        try
        {
            foreach (var (enabled, rank, expected) in new[] { (true, 9, true), (false, 9, false), (false, 10, true), (true, 9, true) })
            {
                settings.EnableRankNineVoice = enabled;
                _reachedPlayback = false;
                play.Invoke(null, [player, rank]);
                if (_reachedPlayback != expected) throw new InvalidOperationException($"Voice enabled={enabled}, rank={rank}, reached={_reachedPlayback}");
            }
        }
        finally
        {
            settings.EnableRankNineVoice = previous;
            probe.Unpatch(play, HarmonyPatchType.Prefix, probe.Id);
        }
        GD.Print("[CombatCheck] Rank 9 voice on/off/on, rank 10 unaffected");
    }

    private static async Task CheckFeiJian(Player player, CombatState combat, RunState run)
    {
        var selector = new TestCardSelector();
        using var tests = CardSelectorStack.SetTestSelector(selector);
        var first = run.CreateCard<FeiJian>(player);
        var other = run.CreateCard<HuiJian>(player);
        await CardPileCmd.Add(first, PileType.Deck, skipVisuals: true);
        await CardPileCmd.Add(other, PileType.Deck, skipVisuals: true);
        await RelicCmd.Obtain<Parent.Relics.RecipeJianHenSuoMing>(player);
        selector.PrepareToSelect(new CardModel[] { first });
        if (!await new SmithRestSiteOption(player).OnSelect() || !first.IsUpgraded)
            throw new InvalidOperationException("FeiJian: smith failed");
        var upgradedTitle = first.Title;
        var craft = new Parent.RestSite.AssembleShaZhaoRestSiteOption(player);
        if (!craft.IsEnabled) throw new InvalidOperationException("FeiJian: recipe unavailable");
        for (var i = 0; i < 3; i++) selector.PrepareToSelect(new[] { 0 });
        await craft.OnSelect(); // The parent returns false even on success, so inspect the deck.
        if (player.Deck.Cards.Any(c => c is FeiJian or HuiJian) || !player.Deck.Cards.OfType<JianHenSuoMing>().Any())
            throw new InvalidOperationException("FeiJian: ingredients not consumed or move missing");

        await RelicCmd.Obtain<MoltenEgg>(player);
        // Direct mock encounters have no map history; taking a reward records a pick there.
        if (run.CurrentMapPointHistoryEntry == null)
            run.AppendToMapPointHistory(MapPointType.Monster, RoomType.Monster, combat.Encounter?.Id);
        var options = CardCreationOptions.ForRoom(player, RoomType.Monster).WithFilter(c => c is FeiJian)
            .WithFlags(CardCreationFlags.NoUpgradeRoll); // Only the egg can upgrade this offer.
        var reward = new CardReward(options, 1, player);
        reward.Populate();
        var offer = reward.Cards.OfType<FeiJian>().Single();
        var shown = Display(offer, PileType.None);
        selector.PrepareToSelectCardRewardAtIndex(0);
        if (!await reward.SelectUnsynchronized()) throw new InvalidOperationException("FeiJian: reward not taken");
        var deck = player.Deck.Cards.OfType<FeiJian>().Single();
        var deckShown = Display(deck, PileType.Deck);
        await CombatSmokeCheck.EnterEncounter<MockMonsterEncounter>(run);
        var battle = player.PlayerCombatState!.AllCards.OfType<FeiJian>().Single();
        GD.Print($"[CombatCheck] FeiJian: reward={shown}, deck={deckShown}, battle={battle.Title}/{battle.CurrentUpgradeLevel}/{battle.DynamicVars.Damage.BaseValue}");
        if (deck.CurrentUpgradeLevel != 1 || deck.DynamicVars.Damage.BaseValue != 8m ||
            battle.CurrentUpgradeLevel != 1 || battle.DynamicVars.Damage.BaseValue != 8m)
            throw new InvalidOperationException("FeiJian: egg did not upgrade exactly once");
        if (shown.Title != upgradedTitle || deckShown.Title != upgradedTitle || !shown.Text.Contains('8') || !deckShown.Text.Contains('8'))
            throw new InvalidOperationException("FeiJian: stale reward/deck visuals");
    }

    // Use the same live NCard and normal preview as the reward grid, not the upgrade inspector.
    private static (string Title, string Text) Display(CardModel card, PileType pile)
    {
        var previous = TestMode.IsOn;
        NCard? node = null;
        try
        {
            TestMode.IsOn = false;
            node = NCard.Create(card)!;
            ((SceneTree)Engine.GetMainLoop()).Root.AddChild(node);
            node.UpdateVisuals(pile, CardPreviewMode.Normal);
            return (node.GetNode<Label>("%TitleLabel").Text, node.GetNode<RichTextLabel>("%DescriptionLabel").GetParsedText());
        }
        finally
        {
            TestMode.IsOn = previous;
            node?.QueueFree();
        }
    }
}
#endif
