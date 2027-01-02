#if COMBAT_CHECK
using Godot;
using GZR_KZB.Cards;
using GZR_KZB.Events;
using GZR_KZB.Recipes;
using GZR_KZB.Relics;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Encounters.Mocks;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Multiplayer;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.TestSupport;
using MegaCrit.Sts2.Core.Unlocks;

namespace GZR_KZB.Core;

internal static class RealmJourneyCheck
{
    private static void Check(bool ok, string what)
    {
        if (!ok) throw new InvalidOperationException("RealmJourney: " + what);
    }
    private static EventOption Find(EventModel ev, string key) => ev.CurrentOptions.First(o =>
        o.TextKey.EndsWith("." + key, StringComparison.Ordinal));
    private static void VerifyPage(EventModel ev)
    {
        static bool Rendered(string s) => !string.IsNullOrWhiteSpace(s) && !s.Contains('{') && !s.Contains("GZR_KZB_EVENT_");
        Check(Rendered(ev.Title.GetFormattedText()) && Rendered(ev.Description!.GetFormattedText()), "text " + ev.Id);
        if (ev.IsFinished) { Check(ev.CurrentOptions.Count == 0, "exit " + ev.Id); return; }
        Check(ev.CurrentOptions.Count is >= 2 and <= 5 && !Find(ev, "LEAVE").IsLocked &&
            ev.CurrentOptions.All(o => Rendered(o.Title.GetFormattedText()) && Rendered(o.Description.GetFormattedText())),
            "options " + ev.Id);
    }
    private static async Task Choose(EventModel ev, params string[] keys)
    {
        foreach (var key in keys)
        {
            var choice = Find(ev, key);
            Check(!choice.IsLocked, "locked " + choice.TextKey);
            await choice.Chosen();
            await choice.Chosen(); // stale page or duplicate activation
            VerifyPage(ev);
        }
    }

    internal static async Task Run()
    {
        var manager = RunManager.Instance;
        Check(TestMode.IsOn && !manager.IsInProgress, "requires idle TestMode");
        var p = Player.CreateForNewRun<FangYuanCharacter>(UnlockState.all, 1);
        var run = RunState.CreateForTest([p], seed: "CLOUDSOIL");
        var catalog = RealmEvent.Catalog();
        var relics = ModelDb.AllRelics.OfType<RealmRelic>().ToArray();
        Check(catalog.Select(x => x.Scene).SequenceEqual(Enumerable.Range(1, 16)) && catalog.DistinctBy(x => x.Id).Count() == 16 &&
            !ModelDb.AllSharedEvents.OfType<RealmEvent>().Any(), "catalog or global leak");
        Check(relics.Length == 12 && relics.All(r => !r.IsAllowed(run) && !r.IsAllowedInShops), "relic pool leak");
        run.ActFloor = 1;
        Check(!catalog.Any(x => x.IsAllowed(run)), "entry floor");
        LocalContext.NetId = p.NetId;
        try
        {
            manager.SetUpTest(run, new NetSingleplayerGameService(), shouldSave: false);
            run.ActFloor = 3;
            p.Gold = 200;
            var selector = new TestCardSelector();
            using var scope = CardSelectorStack.SetTestSelector(selector);
            async Task<EventModel> Open(int scene)
            {
                var ev = catalog[scene - 1].ToMutable();
                Check(ev.IsAllowed(run), "not offered " + ev.Id);
                await ev.BeginEvent(p, null, false);
                VerifyPage(ev);
                return ev;
            }
            var hp = p.Creature.CurrentHp;
            var deck = p.Deck.Cards.ToArray();
            var original = p.Relics.ToArray();
            foreach (var model in catalog) await Choose(await Open(model.Scene), "LEAVE");
            Check(p.Gold == 200 && hp == p.Creature.CurrentHp && p.Deck.Cards.SequenceEqual(deck) && p.Relics.SequenceEqual(original),
                "leaving changed inventory");

            var raid = await Open(2);
            var stale = Find(raid, "RAID");
            Check(Find(raid, "DEFEND").IsLocked, "battle enabled without a synchronizer");
            await Choose(raid, "DIG");
            await stale.Chosen();
            Check(p.Gold == 232 && hp == p.Creature.CurrentHp && TrailPacts.Has(p, TrailPacts.DiamondSoil), "cloud soil or stale raid");
            await Choose(await Open(4), "SOIL");
            Check(!TrailPacts.Has(p, TrailPacts.DiamondSoil) && p.GetRelic<FireflySwarm>() != null && p.Gold == 232,
                "free fireflies or unspent soil");
            await Choose(await Open(3), "MIRE");
            Check(p.GetRelic<MireJar>() != null, "mire");
            await Choose(await Open(1), "TOWERS", "COPY");
            Check(p.Relics.Count(r => r is ExtensionRecipeRelicBase or Parent.Relics.AbstractRecipeRelic) == 1, "copy");
            await Choose(await Open(1), "TRADE", "OFFER");
            Check(p.GetRelic<LongHairNotes>() != null && !p.Relics.Any(r => r is ExtensionRecipeRelicBase or Parent.Relics.AbstractRecipeRelic),
                "trade");

            var tower = await Open(5);
            var first = Find(tower, "KEEP");
            await Choose(tower, "SECOND", "THIRD");
            await first.Chosen();
            Check(p.Creature.CurrentHp == hp - 6 && p.Deck.Cards.SequenceEqual(deck) && !tower.IsFinished, "tower price or stale prize");
            await Choose(tower, "LEAVE");
            await Choose(await Open(7), "TRIBUTE", "LEAVE");
            Check(p.Gold == 232 && p.GetRelic<HeavenlyBell>() == null, "charged first pledge");
            p.Deck.AddInternal(run.CreateCard<JiangShanRuGu>(p), silent: true);
            await Choose(await Open(7), "PROOF", "BELL_TRIBUTE");
            Check(p.GetRelic<HeavenlyBell>() != null && p.Gold == 182 && p.Deck.Cards.OfType<JiangShanRuGu>().Count() == 1,
                "second pledge or consumed proof");
            await Choose(await Open(3), "SAVE");
            Check(p.GetRelic<DangHunShan>() != null, "mountain");
            await Choose(await Open(9), "CLIMB", "STAIRS", "LEAVE");
            await Choose(await Open(11), "LETTER", "TOKEN");
            await Choose(await Open(15), "SCHOLAR", "BRUSH");
            Check(p.GetRelic<ThreeKingsToken>()?.DisplayAmount == 3 && p.GetRelic<OldBrush>() != null, "token or brush");

            var sea = await Open(14);
            var before = p.Deck.Cards.ToArray();
            await Find(sea, "FORGET").Chosen();
            Check(!sea.IsFinished && p.Creature.CurrentHp == hp - 6 && p.Deck.Cards.SequenceEqual(before), "cancel removal");
            var target = before.First(c => c is Gu.YueGuangGu && c.IsRemovable);
            selector.PrepareToSelect(new[] { target });
            await Choose(sea, "FORGET");
            Check(!p.Deck.Cards.Contains(target) && p.Deck.Cards.Count == before.Length - 1 && p.Creature.CurrentHp == hp - 12,
                "confirmed removal");
            await Choose(await Open(6), "UNSEAL");
            var plume = p.GetRelic<FrostFeather>()!;
            var weak = ModelDb.Power<WeakPower>();
            Check(plume.TryModifyPowerAmountReceived(weak, p.Creature, 1, null, out var reduced) && reduced == 0 &&
                plume.TryModifyPowerAmountReceived(weak, p.Creature, 2, null, out reduced) && reduced == 1, "plume preview spent");
            await plume.AfterModifyingPowerAmountReceived(weak);
            Check(!plume.TryModifyPowerAmountReceived(ModelDb.Power<FrailPower>(), p.Creature, 2, null, out _), "plume twice");
            await Choose(await Open(8), "EGG");
            await Choose(await Open(13), "READ", "REEF");
            var egg = p.GetRelic<CrystalEagleEgg>()!;
            var seal = p.GetRelic<MeritRubbing>()!;
            var room = new CombatRoom(ModelDb.Encounter<MockMonsterEncounter>().ToMutable(), run);
            var coins = p.Gold;
            for (var i = 1; i <= 6; ++i)
            {
                await egg.AfterCombatVictory(room);
                await seal.AfterCombatVictory(room);
                Check(egg.ShouldAllowFreeTravel() == (i == 6) && p.Gold == coins + (i < 2 ? 0 : 65), "hatch or mission " + i);
            }
            Check(RelicModel.FromSerializable(egg.ToSerializable()) is CrystalEagleEgg { Victories: 6, Flown: false } &&
                RelicModel.FromSerializable(seal.ToSerializable()) is MeritRubbing { Battles: 2, Closed: true } &&
                !seal.DynamicDescription.GetFormattedText().Contains('{'), "saved progress");
            GD.Print("[CombatCheck] RealmJourney: 16 native events, 12 exclusive relics, stale choices, barter, soil, gates, cancellation, counters and saves passed");
        }
        finally { manager.CleanUp(); }
    }
}
#endif
