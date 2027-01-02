#if COMBAT_CHECK
using Godot;
using GZR_KZB.Cards;
using GZR_KZB.Events;
using GZR_KZB.Relics;
using GZR_KZB.Shazhao;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Multiplayer;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.TestSupport;
using MegaCrit.Sts2.Core.Unlocks;

namespace GZR_KZB.Core;

internal static class EncounterPathsCheck
{
    private static void Check(bool ok, string detail)
    {
        if (!ok) throw new InvalidOperationException("EncounterPaths: " + detail);
    }

    private static Player Fang() => Player.CreateForNewRun<FangYuanCharacter>(UnlockState.all, 1);
    private static void Floor(RunState run, int act)
    {
        run.CurrentActIndex = act;
        run.ActFloor = 3;
    }

    internal static async Task Run()
    {
        var manager = RunManager.Instance;
        Check(TestMode.IsOn && !manager.IsInProgress, "requires idle TestMode");
        var p = Fang();
        var run = RunState.CreateForTest([p], seed: "LANDSPIRIT");
        Queues(run, p);
        LocalContext.NetId = p.NetId;
        Floor(run, 0);
        try
        {
            manager.SetUpTest(run, new NetSingleplayerGameService(), shouldSave: false);
            var selector = new TestCardSelector();
            using var scope = CardSelectorStack.SetTestSelector(selector);
            await Retreat(run, p);
            await Countdown(run, p);
            await Inheritance(run, p, selector);
            GD.Print("[CombatCheck] EncounterPaths: 6 natural + paid map, queues, mortal XP cap, pending tribulation, refusal, 5 paths, costs and save passed");
        }
        finally { manager.CleanUp(); }
        await QiEncounters();
    }

    private static void Queues(RunState run, Player p)
    {
        var replay = RunState.CreateForTest([Fang()], seed: "LANDSPIRIT");
        var other = RunState.CreateForTest([Player.CreateForNewRun<Ironclad>(UnlockState.all, 1)], seed: "LANDSPIRIT");
        var custom = RunState.CreateForTest([Fang()], isCustomGame: true, seed: "LANDSPIRIT");
        var models = Enumerable.Range(0, 3).SelectMany(EncounterPaths.Candidates).DistinctBy(e => e.Id).ToArray();
        var all = Enumerable.Range(0, 3).SelectMany(i => JourneyDeck.Pool(i, true).Concat(JourneyDeck.Pool(i, false)))
            .DistinctBy(e => e.Id).ToList();
        Check(all.Count == 32 && all.OfType<RealmEvent>().Select(e => e.Scene).Order().SequenceEqual(Enumerable.Range(1, 16)) &&
            all.OfType<TrailEvent>().Select(e => e.Scene).Order().SequenceEqual(Enumerable.Range(17, 16)) &&
            !JourneyDeck.Pool(3, true).Any() && !JourneyDeck.Pool(3, false).Any() &&
            !ModelDb.AllSharedEvents.Any(e => e is RealmEvent or TrailEvent), "journey catalog / global pool leak");
        // A direct event unit test can verify a trade that is impossible on a
        // real map. Both soil sources need a distinct, later firefly visit.
        static bool InAct(int act, int scene) => JourneyDeck.Pool(act, scene <= 16).Any(e => e switch
        {
            RealmEvent realm => realm.Scene == scene, TrailEvent trail => trail.Scene == scene, _ => false
        });
        foreach (var (from, to) in new[] { (2, 4), (10, 4), (2, 31), (24, 1), (26, 30) })
            Check(Enumerable.Range(0, 2).Any(a => InAct(a, from) && Enumerable.Range(a + 1, 2 - a).Any(b => InAct(b, to))),
                $"unreachable cross-act follow-up {from} -> {to}");
        Check(models.Length == 6 && models.OfType<QiEncounter>().Count() == 2 && models.OfType<GzrKzbEventQiHarvest>().Count() == 1 &&
            !models.Contains(EncounterPaths.ForRumor(p)) && !EncounterPaths.Candidates(3).Any() &&
            !ModelDb.AllSharedEvents.OfType<PathEvent>().Any(), "wrong catalog / global or final-act leak");
        for (int act = 0; act < 3; act++)
        {
            foreach (var state in new[] { run, replay, other, custom })
            {
                Floor(state, act);
                state.Act.GenerateRooms(state);
            }
            var rooms = run.Act.GetRoomsDebug();
            var vanilla = other.Act.GetRoomsDebug();
            var paths = rooms.events.OfType<PathEvent>().ToList();
            Check(paths.Count == new[] { 3, 5, 4 }[act] && EncounterPaths.Candidates(act).All(paths.Contains) &&
                paths.All(e => rooms.events.IndexOf(e) < 9) && rooms.events.OfType<RefinementEvent>().Count() == 1,
                "wrong per-act order " + act);
            var fresh = rooms.events.Where(e => e is RealmEvent or TrailEvent).ToList();
            Check(fresh.Distinct().Count() == 2 && fresh.Count == 2 && fresh.Count(e => e is RealmEvent) <= 1 &&
                fresh.All(e => rooms.events.IndexOf(e) < 7 && JourneyDeck.Pool(act, e is RealmEvent).Contains(e)) &&
                rooms.events.Take(4).Contains(vanilla.events.First()), "new content crowded out the original queue");
            Check(!custom.Act.GetRoomsDebug().events.Any(e => e is PathEvent or RefinementEvent or RealmEvent or TrailEvent) &&
                rooms.events.SequenceEqual(replay.Act.GetRoomsDebug().events) &&
                rooms.events.Where(e => e is not (PathEvent or RefinementEvent or RealmEvent or TrailEvent)).SequenceEqual(vanilla.events) &&
                rooms.normalEncounters.SequenceEqual(vanilla.normalEncounters) && rooms.eliteEncounters.SequenceEqual(vanilla.eliteEncounters) &&
                rooms.Boss.Id == vanilla.Boss.Id, "custom leak or changed seeded room streams");
            var saved = rooms.ToSave();
            saved.EventsVisited = 1;
            var restored = RoomSet.FromSave(saved);
            Check(restored.events.SequenceEqual(rooms.events) && restored.eventsVisited == 1 && rooms.eventsVisited == 0,
                "event order / cursor round trip");
        }
    }

    private static Parent.Relics.AbstractKongQiaoRelic Equip<T>(Player p) where T : Parent.Relics.AbstractKongQiaoRelic
    {
        foreach (var old in p.Relics.OfType<Parent.Relics.AbstractKongQiaoRelic>().ToArray()) p.RemoveRelicInternal(old, silent: true);
        var aperture = (Parent.Relics.AbstractKongQiaoRelic)ModelDb.Relic<T>().ToMutable();
        p.AddRelicInternal(aperture, silent: true);
        return aperture;
    }

    private static async Task QiEncounters()
    {
        var p = Fang();
        var run = RunState.CreateForTest([p], seed: "QITIDE");
        var manager = RunManager.Instance;
        LocalContext.NetId = p.NetId;
        try
        {
            manager.SetUpTest(run, new NetSingleplayerGameService(), shouldSave: false);
            Floor(run, 0);
            var tide = ModelDb.Event<GzrKzbEventQiTide>();
            var echo = ModelDb.Event<GzrKzbEventQiEcho>();
            var harvest = ModelDb.Event<GzrKzbEventQiHarvest>();
            // Generate before the player has chosen a Vital Gu. Pull from the
            // actual cursor rather than manually putting a model at its head.
            run.Act.GenerateRooms(run);
            Check(!tide.IsAllowed(run) && !echo.IsAllowed(run) && !harvest.IsAllowed(run), "Qi events leaked to a non-Qi deck");
            Add(p, ModelDb.Card<QiJiaGu>());
            Check(!tide.IsAllowed(run) && !harvest.IsAllowed(run), "one ordinary card claimed a Qi event");
            var immortal = Add(p, ModelDb.Card<HuaQiXianGu>());
            Check(tide.IsAllowed(run) && harvest.IsAllowed(run) && !QiInheritance.HasVital(p), "two-card Qi entry unavailable");

            EventModel PullQi()
            {
                for (var i = 0; i < 9; ++i)
                {
                    var pulled = run.Act.PullNextEvent(run);
                    run.Act.MarkRoomVisited(RoomType.Event);
                    if (pulled is QiEncounter or GzrKzbEventQiHarvest) return pulled;
                }
                throw new InvalidOperationException("No reachable Qi event in act " + run.CurrentActIndex);
            }

            var firstAct = new[] { PullQi(), PullQi() };
            Check(firstAct.Contains(tide) && firstAct.Contains(harvest) && run.VisitedEventIds.Contains(tide.Id) &&
                run.VisitedEventIds.Contains(harvest.Id), "independent fruit and domain cursors");
            await Choose(await Open(p, harvest), "LEAVE");
            Check(p.GetRelic<QiGongGuo>() == null, "leaving granted fruit");
            await Choose(await Open(p, harvest), "TAKE");
            var fruit = p.Relics.OfType<QiGongGuo>().Single();
            Check(fruit.Growth == 0 && !fruit.IsAllowedInShops && !fruit.IsAllowed(run), "fruit pickup or random pool");
            await Choose(await Open(p, harvest), "FEED");
            Check(fruit.Growth == 5 && p.Relics.OfType<QiGongGuo>().Count() == 1, "fruit repeated or fed twice");
            fruit.Growth = 18;
            await Choose(await Open(p, harvest), "FEED");
            Check(fruit.Growth == 20 && !harvest.IsAllowed(run), "overripe fruit or stale event");
            var ev = await Open(p, tide);
            var stale = Option(ev, "XI");
            await Choose(ev, "HU");
            await stale.Chosen();
            Check(p.GetRelic<HuDi>() is { MoveGranted: true } && p.GetRelic<XiDi>() == null &&
                p.Deck.Cards.OfType<HuAng>().Count() == 1 && !p.Deck.Cards.OfType<XiXi>().Any(), "Hu Di reward / stale sibling");
            Floor(run, 1);
            run.Act.GenerateRooms(run);
            Check(PullQi() == echo && run.VisitedEventIds.Contains(echo.Id), "second Qi cursor repeated a visited event");
            ev = await Open(p, echo);
            Check(ev.CurrentOptions.Count == 2 && ev.CurrentOptions.All(o => !o.TextKey.EndsWith(".HU")), "duplicate domain offered");
            await Choose(ev, "XI");
            var xi = p.GetRelic<XiDi>()!;
            Check(xi is { MoveGranted: true } && RelicModel.FromSerializable(xi.ToSerializable()) is XiDi { MoveGranted: true } &&
                p.Deck.Cards.OfType<XiXi>().Count() == 1 && p.Deck.Cards.OfType<HuaQiXianGu>().Single() == immortal &&
                p.Relics.OfType<QiLand>().Count() == 2 && p.Relics.OfType<QiLand>().All(r => !r.IsAllowedInShops &&
                    !r.IsAllowed(run) && r.HoverTips.Any() && !r.DynamicDescription.GetFormattedText().Contains('{')),
                "Xi Di, move save, immortal uniqueness or random relic leak");
            var max = p.Creature.MaxHp;
            await Choose(await Open(p, echo), "BREATHE");
            Check(p.Creature.MaxHp == max + 4 && p.Relics.OfType<QiLand>().Count() == 2, "repeat fallback or duplicate domain");
            await CardPileCmd.RemoveFromDeck(p.Deck.Cards.OfType<XiXi>().Single(), showPreview: false);
            await xi.AfterObtained();
            Check(!p.Deck.Cards.OfType<XiXi>().Any(), "reissued a previously removed move");
            GD.Print("[CombatCheck] Qi domains: real event cursors, Hu then Xi, save, stale option, unique move, fallback and removal passed");
        }
        finally { manager.CleanUp(); }
    }

    private static CardModel Add(Player p, CardModel model)
    {
        var card = p.RunState.CreateCard(model, p);
        p.Deck.AddInternal(card, silent: true);
        return card;
    }

    private static async Task<EventModel> Open(Player p, EventModel model)
    {
        Check(model.IsAllowed(p.RunState), "ineligible " + model.Id);
        var ev = model.ToMutable();
        await ev.BeginEvent(p, null, false);
        Check(ev.Title.GetFormattedText().Length > 0 && !ev.IsFinished, "title / initial page " + ev.Id);
        CheckPage(ev);
        return ev;
    }

    private static void CheckPage(EventModel ev)
    {
        static bool Formatted(string text) => !string.IsNullOrWhiteSpace(text) && !text.Contains('{') && !text.Contains("GZR_KZB_EVENT_");
        Check(Formatted(ev.Description!.GetFormattedText()) && (ev.IsFinished ? ev.CurrentOptions.Count == 0 :
            ev.CurrentOptions.Count is >= 2 and <= 4 && !ev.CurrentOptions[^1].IsLocked &&
            ev.CurrentOptions.All(o => Formatted(o.Title.GetFormattedText()) && Formatted(o.Description.GetFormattedText()))),
            "missing text or invalid choices on " + ev.Id);
    }

    private static EventOption Option(EventModel ev, string key) =>
        ev.CurrentOptions.Single(o => o.TextKey.EndsWith("." + key, StringComparison.Ordinal));

    private static async Task Choose(EventModel ev, params string[] keys)
    {
        foreach (var key in keys)
        {
            var option = Option(ev, key);
            Check(!option.IsLocked, "locked " + option.TextKey);
            await option.Chosen();
            await option.Chosen();
            CheckPage(ev);
        }
    }

    private static async Task Retreat(RunState run, Player p)
    {
        var model = ModelDb.Event<GzrKzbEventRetreat>();
        var map = EncounterPaths.ForRumor(p);
        var a = Equip<Parent.Relics.KongQiao1>(p);
        run.ActFloor = 1;
        Check(!model.IsAllowed(run) && map.IsAllowed(run) && map.IsCanonical && !ModelDb.Event<GzrKzbEventBlessedLand>().IsAllowed(run),
            "entrance / paid map / mortal gate");
        run.ActFloor = 3;
        var hp = p.Creature.CurrentHp;
        var deck = p.Deck.Cards.ToArray();
        await Choose(await Open(p, model), "LEAVE");
        Check(a.Xp == 0 && deck.SequenceEqual(p.Deck.Cards) && p.Creature.CurrentHp == hp, "leave cost");
        await Choose(await Open(p, model), "TAKE");
        Check(a.Xp == 0 && p.Deck.Cards.Except(deck).Single() is GuZhenRenCardTemplate { Rank: > 0 and < 6, Rarity: CardRarity.Common },
            "ordinary mortal reward");
        await Choose(await Open(p, model), "CALM");
        Check(p.GetRelic<Parent.Relics.KongQiao2>() is { Xp: 1 } && p.Creature.CurrentHp == hp, "+2, rank overflow");
        a = Equip<Parent.Relics.KongQiao4>(p);
        var stale = await Open(p, model);
        await CreatureCmd.SetCurrentHp(p.Creature, 6);
        Check(Option(await Open(p, model), "PUSH").IsLocked, "lethal push");
        await Choose(stale, "PUSH");
        Check(a.Xp == 0 && p.Creature.CurrentHp == 6, "stale push charged");
        await CreatureCmd.SetCurrentHp(p.Creature, hp);
        await Choose(await Open(p, model), "PUSH");
        a = p.GetRelic<Parent.Relics.AbstractKongQiaoRelic>()!;
        Check(a.Rank == 5 && a.Xp == 0 && p.Creature.CurrentHp == hp - 6, "+4 / price");
        a.Xp = 4;
        var cap = await Open(p, model);
        Check(Option(cap, "PUSH").IsLocked, "charged for no extra XP");
        await Choose(cap, "CALM");
        Check(a is { Rank: 5, Xp: 5, TribulationState: 1 } && !model.IsAllowed(run) && !await EncounterPaths.Train(p, true) &&
            RelicModel.FromSerializable(a.ToSerializable()) is Parent.Relics.KongQiao5 { Xp: 5, TribulationState: 1 },
            "crossed ascension, advanced pending, or lost save");
        Check(!model.IsAllowed(run) && map.IsAllowed(run) && (await Open(p, map)).CurrentOptions.Count == 3, "mortal map unavailable");
        Equip<Parent.Relics.XianTaiGu>(p);
        Check(!model.IsAllowed(run) && !EncounterPaths.Invite(p), "sovereign aperture changed");
    }

    private static async Task Countdown(RunState run, Player p)
    {
        Floor(run, 1);
        var model = ModelDb.Event<GzrKzbEventTribulation>();
        var a = Equip<Parent.Relics.XianQiao6>(p);
        a.TribulationState = 2;
        a.BattlesToNextTribulation = 2;
        var disabled = ModelDb.Relic<Parent.Relics.ShenBuZhi>().ToMutable();
        p.AddRelicInternal(disabled, silent: true);
        Check(!model.IsAllowed(run) && !EncounterPaths.Invite(p), "disabled tribulation");
        p.RemoveRelicInternal(disabled, silent: true);
        var rooms = RoomSet.FromSave(run.Act.GetRoomsDebug().ToSave());
        rooms.eventsVisited = rooms.events.IndexOf(model);
        rooms.EnsureNextEventIsValid(run);
        Check(rooms.NextEvent == model, "native cursor skipped valid invitation");
        await CreatureCmd.SetCurrentHp(p.Creature, p.Creature.MaxHp - 15);
        await Choose(await Open(p, model), "LEAVE");
        await Choose(await Open(p, model), "REST");
        Check(p.Creature.CurrentHp == p.Creature.MaxHp - 5 && a is { TribulationState: 2, BattlesToNextTribulation: 2 }, "rest changed countdown");
        await Choose(await Open(p, model), "INVITE");
        Check(!EncounterPaths.Invite(p) && a is { TribulationState: 1, BattlesToNextTribulation: 0, Rank: 6, Xp: 0 } &&
            RelicModel.FromSerializable(a.ToSerializable()) is Parent.Relics.XianQiao6 { TribulationState: 1, BattlesToNextTribulation: 0, Xp: 0 },
            "early victory or pending save");
        a = Equip<Parent.Relics.XianQiao7>(p);
        a.TribulationState = 2;
        a.BattlesToNextTribulation = 1;
        a.Xp = 1;
        Check(EncounterPaths.Invite(p) && a is { Rank: 7, Xp: 1, TribulationState: 1 }, "rank 7 invite");
        Floor(run, 2);
        a = Equip<Parent.Relics.XianQiao8>(p);
        a.TribulationState = 2;
        a.BattlesToNextTribulation = 1;
        a.Xp = 2;
        Check(!EncounterPaths.Invite(p), "venerable decision bypassed");
        a.Xp = 1;
        var stale = await Open(p, model);
        run.Act.GetRoomsDebug().bossEncountersVisited = 1;
        await Choose(stale, "INVITE");
        Check(!model.IsAllowed(run) && a is { TribulationState: 2, BattlesToNextTribulation: 1 }, "post-boss invite");
        run.Act.GetRoomsDebug().bossEncountersVisited = 0;
        Check(EncounterPaths.Invite(p) && a is { Rank: 8, Xp: 1, TribulationState: 1 }, "rank 8 invite");
        a = Equip<Parent.Relics.XianQiao9>(p);
        a.TribulationState = 2;
        a.BattlesToNextTribulation = 2;
        Check(!model.IsAllowed(run) && !EncounterPaths.Invite(p), "rank 9 invite");
    }

    private static async Task Inheritance(RunState run, Player p, TestCardSelector selector)
    {
        Equip<Parent.Relics.XianQiao6>(p);
        var land = ModelDb.Event<GzrKzbEventBlessedLand>();
        var rumor = EncounterPaths.ForRumor(p);
        Check(rumor is GzrKzbEventTreasureMap && rumor.IsAllowed(run), "map invalid after ascension");
        p.Gold = 100;
        var ev = await Open(p, rumor);
        var previous = Option(ev, "BREAK");
        await Choose(ev, "SCOUT");
        await previous.Chosen();
        await Choose(ev, "CACHE");
        Check(ev.IsFinished && p.Gold == 142, "stale sibling / single payout");
        var hp = p.Creature.CurrentHp;
        var count = p.Deck.Cards.Count;
        await Choose(await Open(p, land), "BREAK", "RARE");
        Check(p.Creature.CurrentHp == hp && p.Deck.Cards.Count == count, "cancel charged");
        await Choose(await Open(p, land), "BREAK", "VAULT");
        Check(p.Creature.CurrentHp == hp - 7 && p.Gold == 237, "vault price / gold");
        await CreatureCmd.SetCurrentHp(p.Creature, 7);
        Check(Option(await Open(p, land), "BREAK").IsLocked, "lethal vault");
        await CreatureCmd.SetCurrentHp(p.Creature, hp);
        selector.PrepareToSelect(new[] { 0 });
        await Choose(await Open(p, land), "BREAK", "RARE");
        Check(p.Creature.CurrentHp == hp - 7 && p.Deck.Cards.Count == count + 1, "rare card acceptance / cost");

        var pool = Pilgrimage.Pool(p).ToArray();
        var enslavement = ModSettingsPage.ResolvePath("enslavement");
        foreach (var path in new[] { "wisdom", "theft", "strength", "refine", "enslavement" })
        {
            if (ModSettingsPage.ResolvePath(path) is not { } tag) { Check(path == "enslavement", "missing tag " + path); continue; }
            var card = pool.First(c => c.Tags.Contains(tag) && c is GuZhenRenCardTemplate { Rank: < 6 });
            var before = p.Deck.Cards.Count(c => c.Tags.Contains(tag) && MainDaoResonanceSystem.IsStandardDroppableCard(c));
            Add(p, card);
            if (before == 0 && !Pilgrimage.Primary(p).Contains(tag)) Check(!EncounterPaths.Knows(p, path), "one card passed " + path);
            Add(p, card);
            Check(EncounterPaths.Knows(p, path), "two cards failed " + path);
        }
        await Choose(await Open(p, land), "SCOUT", "MIND", "THEFT");
        Check(p.Gold == 315, "theft");
        var max = p.Creature.MaxHp;
        await Choose(await Open(p, land), "SCOUT", "WORK", "STRENGTH");
        Check(p.Creature.MaxHp == max + 4, "strength");
        var deck = p.Deck.Cards.ToArray();
        await Choose(await Open(p, land), "SCOUT", "WORK", "REFINE");
        Check(deck.SequenceEqual(p.Deck.Cards), "cancelled earth fire consumed a card");
        selector.PrepareToSelect(new[] { 0 });
        await Choose(await Open(p, land), "SCOUT", "MIND", "WISDOM");
        Check(p.Deck.Cards.Except(deck).Single().Tags.Contains(GuZhenRenTags.ZhiDao), "wisdom offer");
        if (enslavement is { } beast)
        {
            deck = p.Deck.Cards.ToArray();
            selector.PrepareToSelect(new[] { 0 });
            await Choose(await Open(p, land), "SCOUT", "WORK", "BEAST");
            Check(p.Deck.Cards.Except(deck).Single().Tags.Contains(beast), "enslavement offer");
        }
    }
}
#endif
