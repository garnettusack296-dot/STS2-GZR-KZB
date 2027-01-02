#if COMBAT_CHECK
using Godot;
using GZR_KZB.Core;
using GZR_KZB.Relics;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Acts;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Models.Encounters.Mocks;
using MegaCrit.Sts2.Core.Multiplayer;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Runs.History;
using MegaCrit.Sts2.Core.TestSupport;
using MegaCrit.Sts2.Core.Unlocks;

namespace GZR_KZB.Events;

internal static class TrailEventCheck
{
    private static void Check(bool ok, string name)
    {
        if (!ok) throw new InvalidOperationException("Trails: " + name);
    }

    private static EventOption Button(EventModel ev, string key) =>
        ev.CurrentOptions.Single(o => o.TextKey.EndsWith("." + key, StringComparison.Ordinal));

    private static async Task<EventModel> Open(Player p, int scene)
    {
        var ev = TrailEvent.Catalog().Single(e => e.Scene == scene).ToMutable();
        await ev.BeginEvent(p, null, false);
        static bool Text(string s) => !string.IsNullOrWhiteSpace(s) && !s.Contains('{');
        Check(Text(ev.Title.GetFormattedText()) && Text(ev.InitialDescription.GetFormattedText()) &&
            ev.CurrentOptions.Count >= 2 && ev.CurrentOptions.All(o => Text(o.Title.GetFormattedText()) &&
            Text(o.Description.GetFormattedText())) && !Button(ev, "LEAVE").IsLocked, "options " + ev.Id);
        return ev;
    }

    private static async Task Choose(EventModel ev, string key)
    {
        var button = Button(ev, key);
        Check(!button.IsLocked, "locked " + button.TextKey);
        await button.Chosen();
        await button.Chosen();
        Check(ev.IsFinished && ev.CurrentOptions.Count == 0 && ev.Description!.GetFormattedText().Length > 0,
            "settle " + button.TextKey);
    }

    internal static async Task Run()
    {
        var manager = RunManager.Instance;
        Check(TestMode.IsOn && !manager.IsInProgress, "requires idle TestMode");
        var models = TrailEvent.Catalog();
        Check(models.Select(e => e.Scene).SequenceEqual(Enumerable.Range(17, 16)) &&
            models.DistinctBy(e => e.Id).Count() == 16 && !ModelDb.AllSharedEvents.OfType<TrailEvent>().Any(), "catalog");
        var p = Player.CreateForNewRun<FangYuanCharacter>(UnlockState.all, 1);
        var other = RunState.CreateForTest([Player.CreateForNewRun<Ironclad>(UnlockState.all, 2)], seed: "TRAILS");
        var run = RunState.CreateForTest([p], [ModelDb.Act<Overgrowth>()], seed: "TRAILS");
        LocalContext.NetId = p.NetId;
        manager.SetUpTest(run, new NetSingleplayerGameService(), shouldSave: false);
        try
        {
            run.ActFloor = 1;
            other.ActFloor = 3;
            Check(models.All(e => !e.IsAllowed(run) && !e.IsAllowed(other)), "entrance or wrong character");
            run.ActFloor = 3;
            var picker = new TestCardSelector();
            using var scope = CardSelectorStack.SetTestSelector(picker);
            p.Gold = 150;
            int hp = p.Creature.CurrentHp;
            var deck = p.Deck.Cards.ToArray();
            var streams = OpeningDeckCheck.StreamState(run);
            foreach (var ev in models) await Choose(await Open(p, ev.Scene), "LEAVE");
            Check(p.Gold == 150 && hp == p.Creature.CurrentHp && deck.SequenceEqual(p.Deck.Cards) &&
                streams == OpeningDeckCheck.StreamState(run) && p.GetRelic<MarketLetter>() == null, "leave or RNG");
            await CreatureCmd.SetCurrentHp(p.Creature, hp - 15);
            var stale = await Open(p, 17);
            p.Gold = 18;
            await Choose(stale, "DRINK");
            Check(p.Creature.CurrentHp == hp - 15 && p.Gold == 18, "stale funds");
            p.Gold = 150;
            await Choose(await Open(p, 17), "DRINK");
            Check(p.Creature.CurrentHp == hp - 1 && p.Gold == 131, "wine or double payment");
            var caravan = await Open(p, 18);
            var raid = Button(caravan, "RAID");
            await Choose(caravan, "HELP");
            await raid.Chosen();
            Check(p.Creature.CurrentHp == hp - 6 && p.Gold == 131, "late sibling");
            await Choose(await Open(p, 22), "DELIVER");
            await Choose(await Open(p, 24), "KEEP");
            await Choose(await Open(p, 26), "WRAP");
            var fight = new CombatRoom(ModelDb.Encounter<MockMonsterEncounter>().ToMutable(), run);
            await p.GetRelic<MarketLetter>()!.AfterCombatVictory(fight);
            p.SyncWithSerializedPlayer(p.ToSerializable());
            var note = p.GetRelic<MarketLetter>()!;
            Check(note.TrailCount == 2 && TrailPacts.Discount(note, 100m) == 90m &&
                TrailPacts.Has(p, TrailPacts.TornRecipe) && TrailPacts.Has(p, TrailPacts.RealmShard) &&
                TrailPacts.Describe(note).StartsWith('\n') && !TrailPacts.Describe(note).Contains('{'), "receipt reload");
            int health = p.Creature.MaxHp;
            await note.AfterCombatVictory(fight);
            Check(p.Gold == 131 && note.TrailCount == 1, "early delivery");
            await note.AfterCombatVictory(fight);
            await note.AfterCombatVictory(fight);
            Check(p.Gold == 236 && p.Creature.MaxHp == health + 3 && !TrailPacts.Has(p, TrailPacts.LastWish), "delivery");
            await History(run, p, picker);
            await Exchange(p, picker);
            await Sale(run, p);
            GD.Print("[Trails] 16 models, no-op exits, streams, stale prices, receipts, history, swaps and deposit sale passed");
        }
        finally { manager.CleanUp(); }
    }

    private static async Task History(RunState run, Player p, TestCardSelector picker)
    {
        run.AppendToMapPointHistory(MapPointType.Monster, RoomType.Monster, null);
        var log = run.CurrentMapPointHistoryEntry!.GetEntry(p.NetId).CardChoices;
        var missed = run.CreateCard<Cards.CuiHuoGu>(p);
        var chosen = run.CreateCard<Cards.JiuChong>(p);
        log.Add(new CardChoiceHistoryEntry(missed, false));
        log.Add(new CardChoiceHistoryEntry(chosen, true));
        run.RemoveCard(missed);
        run.RemoveCard(chosen);
        run.AppendToMapPointHistory(MapPointType.Unknown, RoomType.Event, ModelDb.Event<GzrKzbEventTimeBranch>().Id);
        Check(GzrKzbEventTimeBranch.Missed(p).Single() is Cards.CuiHuoGu, "history picked filter");
        int hp = p.Creature.CurrentHp, cards = p.Deck.Cards.Count;
        picker.PrepareToSelect(Array.Empty<int>());
        await Choose(await Open(p, 30), "DIVE");
        Check(hp == p.Creature.CurrentHp && cards == p.Deck.Cards.Count, "cancelled recall");
        picker.PrepareToSelect(new[] { 0 });
        await Choose(await Open(p, 30), "BRIDGE");
        Check(hp == p.Creature.CurrentHp && cards + 1 == p.Deck.Cards.Count &&
            !TrailPacts.Has(p, TrailPacts.RealmShard) && log.Count == 2, "shard recall");
    }

    private static async Task Exchange(Player p, TestCardSelector picker)
    {
        Check(await TrailPacts.Set(p, TrailPacts.LangYaAlly), "Lang Ya");
        var submitted = p.Deck.Cards.OfType<Cards.CuiHuoGu>().First();
        picker.PrepareToSelect(new CardModel[] { submitted });
        await Choose(await Open(p, 31), "ALLY");
        Check(submitted.IsUpgraded && !TrailPacts.Has(p, TrailPacts.LangYaAlly), "ally favor");
        var gourd = await RelicCmd.Obtain<HuaJiuHu>(p);
        int cards = p.Deck.Cards.Count;
        await Choose(await Open(p, 32), "SWAP");
        Check(!p.Relics.Contains(gourd) && p.Deck.Cards.Count == cards + 2, "common relic swap");
        await Choose(await Open(p, 28), "BIND");
        Check(p.Deck.Cards.Count == cards + 4 && p.Deck.Cards.OfType<Cards.SpentGuMaterial>().Count() == 1,
            "strange Gu with curse");
    }

    private static async Task Sale(RunState run, Player p)
    {
        p.Gold = 200;
        var sale = ModelDb.Event<GzrKzbEventFlashSale>();
        var stock = sale.Lots(p).ToArray();
        var browse = await Open(p, 23);
        Check(stock.Length == 3 && stock.Select(t => t.Card.Id).Distinct().Count() == 3 &&
            browse.CurrentOptions.Take(3).All(o => o.IsLocked), "cash used instead of deposit");
        await Choose(browse, "LEAVE");
        run.PushRoom(new MerchantRoom());
        try { Check(await YellowMarket.Transfer(p, 100, true), "deposit"); }
        finally { run.PopCurrentRoom(); }
        var shop = await Open(p, 23);
        int i = Array.FindIndex(stock, t => Pilgrimage.Pool(p).Any(c => c.Id == t.Card.Id));
        Check(i >= 0 && sale.Lots(p).SequenceEqual(stock), "rerolled lots");
        int count = p.Deck.Cards.Count;
        await Choose(shop, "BUY" + (i + 1));
        Check(p.Gold == 100 && YellowMarket.Balance(p) == 100 - stock[i].Price &&
            p.Deck.Cards.Count == count + 1 && p.Deck.Cards.Any(c => c.Id == stock[i].Card.Id) &&
            sale.Lots(p).SequenceEqual(stock), "remote debit or delivery");
    }
}
#endif
