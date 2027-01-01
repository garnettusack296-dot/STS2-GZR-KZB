#if COMBAT_CHECK
using Godot;
using GZR_KZB.Cards;
using HarmonyLib;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.RestSite;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Encounters.Mocks;
using MegaCrit.Sts2.Core.Models.Relics;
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
        await VitalAscent(soul: false);
        await VitalAscent(soul: true);
    }

    private static bool _reachedPlayback;

    // Run last: mute and successful overrides skip the parent. Never play sound during tests.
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

    private static int _recitations;
    private static bool _available;
    private static bool? _soulSelected;
    private static bool InterceptClip(bool __0, ref bool __result)
    {
        _soulSelected = __0;
        if (_available) _recitations++;
        __result = _available;
        return false;
    }

    private static async Task VitalAscent(bool soul)
    {
        var manager = RunManager.Instance;
        if (!TestMode.IsOn || manager.ShouldSave) throw new InvalidOperationException("Needs isolated voice run");
        var settings = ModDataStore.For(Entry.ModId).Get<GzrKzbSettings>("settings");
        var old = (settings.EnableRankNineVoice, settings.ResonancePath, LocalContext.NetId);
        var play = ParentMod.FindType("Systems.ApertureVoiceSystem")!.GetMethod("PlayForRank", [typeof(Player), typeof(int)])!;
        var custom = AccessTools.DeclaredMethod(typeof(RankVoiceBridge), "PlayLocal");
        var probe = new Harmony(Entry.ModId + ".Test.Wuji");
        void Check(bool ok, string reason)
        {
            if (!ok) throw new InvalidOperationException($"Rank voice: {reason}, clip count={_recitations}, parent={_reachedPlayback}");
        }
        try
        {
            probe.Patch(play, prefix: new HarmonyMethod(typeof(RankVoiceCheck), nameof(StopPlayback)) { priority = Priority.Last });
            probe.Patch(custom, prefix: new HarmonyMethod(typeof(RankVoiceCheck), nameof(InterceptClip)));
            settings.EnableRankNineVoice = true;
            _recitations = 0;
            _available = true;
            _soulSelected = null;
            manager.CleanUp();
            var (owner, run) = OpeningDeckCheck.Fresh(seed: soul ? "YOUHUN" : "WUJI");
            manager.SetUpNewSingleplayer(run, false);
            var room = new CombatRoom(ModelDb.Encounter<MockMonsterEncounter>().ToMutable(), run);
            run.AppendToMapPointHistory(MapPointType.Monster, RoomType.Monster, room.CombatState.Encounter?.Id);
            var prior = owner.GetRelic<Parent.Relics.AbstractKongQiaoRelic>()!;
            await RelicCmd.Remove(prior);
            var eighth = await RelicCmd.Obtain<Parent.Relics.XianQiao8>(owner);
            eighth.Xp = 2;
            eighth.TribulationState = 1;
            PathVitalGu vital = soul ? run.CreateCard<HunGu>(owner) : run.CreateCard<GongPingGu>(owner);
            owner.Deck.AddInternal(vital, silent: true);
            settings.ResonancePath = "time";
            _reachedPlayback = false;
            await eighth.AfterCombatVictory(room);
            Check(owner.GetRelic<Parent.Relics.XianQiao9>() != null && vital.Rank == 9 && _recitations == 1 &&
                !_reachedPlayback && _soulSelected == soul && !owner.Deck.Cards.OfType<ShaGu>().Any(),
                "actual 8 -> 9, wrong path or double playback");
            play.Invoke(null, [owner, 9]);
            Check(_recitations == 1 && !_reachedPlayback, "duplicate rank callback");
            await RelicCmd.Remove(owner.GetRelic<Parent.Relics.XianQiao9>()!);
            var fetus = await RelicCmd.Obtain<Parent.Relics.XianTaiGu>(owner);
            fetus.CurrentRank = 9;
            await fetus.AfterCombatVictory(room);
            Check(_recitations == 1, "rank-nine save replayed the poem");
            void ExpectParent(bool reached, int rank = 9)
            {
                _reachedPlayback = false;
                play.Invoke(null, [owner, rank]);
                Check(_recitations == 1 && _reachedPlayback == reached, "wrong parent fallback or unexpected local playback");
            }
            settings.EnableRankNineVoice = false;
            ExpectParent(false);
            ExpectParent(true, 10);
            settings.EnableRankNineVoice = true;
            LocalContext.NetId = null;
            ExpectParent(true); // the original immediately ignores a nonlocal player
            LocalContext.NetId = owner.NetId;
            owner.Deck.RemoveInternal(vital, silent: true);
            settings.ResonancePath = soul ? "soul" : "rule";
            owner.Deck.AddInternal(run.CreateCard<DaGu>(owner), silent: true);
            ExpectParent(true);
            var killing = run.CreateCard<ShaGu>(owner);
            owner.Deck.AddInternal(killing, silent: true);
            ExpectParent(true); // leave the original Sha Gu branch to the parent
            owner.Deck.RemoveInternal(killing, silent: true);
            owner.Deck.AddInternal(vital, silent: true);
            _available = false;
            ExpectParent(true);
            _available = true;
            _soulSelected = null;
            fetus.CurrentRank = 8;
            fetus.Xp = 7;
            await fetus.AfterCombatVictory(room);
            await fetus.AfterCombatVictory(room);
            Check(fetus.Rank == 9 && _recitations == 2 && _soulSelected == soul, "Sovereign ascent or repetition");
            if (soul)
            {
                var poem = RankVoiceBridge.LoadSoulVoice();
                Check(poem != null && poem.GetLength() > 0, "missing parent Spectral Soul clip");
                GD.Print($"[CombatCheck] Soul voice: {ParentMod.Id} YouHunMoZun {poem!.GetLength():F2}s, no Sha Gu required");
            }
            else if (System.Environment.GetEnvironmentVariable("GZR_KZB_TEST_WUJI_OGG") is { Length: > 0 } file)
            {
                using var sample = RankVoiceBridge.LoadClip(file);
                Check(sample is { Loop: false } && sample.GetLength() > 0, "Ogg decode");
                GD.Print($"[CombatCheck] Rule voice: Vorbis fixture {sample!.GetLength():F2}s, no loop");
            }
            GD.Print($"[CombatCheck] {vital.Id} voice: real 8->9, Sovereign, no replay, no resonance override, local only, mute, fallback passed");
        }
        finally
        {
            probe.Unpatch(play, HarmonyPatchType.Prefix, probe.Id);
            probe.Unpatch(custom, HarmonyPatchType.Prefix, probe.Id);
            (settings.EnableRankNineVoice, settings.ResonancePath, LocalContext.NetId) = old;
            manager.CleanUp();
        }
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
        var shown = CombatSmokeCheck.DisplayCard(offer, PileType.None);
        selector.PrepareToSelectCardRewardAtIndex(0);
        if (!await reward.SelectUnsynchronized()) throw new InvalidOperationException("FeiJian: reward not taken");
        var deck = player.Deck.Cards.OfType<FeiJian>().Single();
        var deckShown = CombatSmokeCheck.DisplayCard(deck, PileType.Deck);
        await CombatSmokeCheck.EnterEncounter<MockMonsterEncounter>(run);
        var battle = player.PlayerCombatState!.AllCards.OfType<FeiJian>().Single();
        GD.Print($"[CombatCheck] FeiJian: reward={shown}, deck={deckShown}, battle={battle.Title}/{battle.CurrentUpgradeLevel}/{battle.DynamicVars.Damage.BaseValue}");
        if (deck.CurrentUpgradeLevel != 1 || deck.DynamicVars.Damage.BaseValue != 8m ||
            battle.CurrentUpgradeLevel != 1 || battle.DynamicVars.Damage.BaseValue != 8m)
            throw new InvalidOperationException("FeiJian: egg did not upgrade exactly once");
        if (shown.Title != upgradedTitle || deckShown.Title != upgradedTitle || !shown.Text.Contains('8') || !deckShown.Text.Contains('8'))
            throw new InvalidOperationException("FeiJian: stale reward/deck visuals");
    }
}
#endif
