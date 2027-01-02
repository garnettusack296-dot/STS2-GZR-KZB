#if COMBAT_CHECK
using Godot;
using GZR_KZB.Events;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Multiplayer;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.TestSupport;
using MegaCrit.Sts2.Core.Unlocks;

namespace GZR_KZB.Core;

internal static class RefinementEventCheck
{
    private static void Check(bool ok, string name)
    {
        if (!ok) throw new InvalidOperationException("Refinement events: " + name);
    }

    private static Player Fang() => Player.CreateForNewRun<FangYuanCharacter>(UnlockState.all, 1);
    private static Player Other() => Player.CreateForNewRun<Ironclad>(UnlockState.all, 2);

    internal static async Task Run()
    {
        var manager = RunManager.Instance;
        Check(TestMode.IsOn && !manager.IsInProgress, "requires idle TestMode");
        var player = Fang();
        var run = RunState.CreateForTest([player], seed: "KILN");
        var other = RunState.CreateForTest([Other()], seed: "KILN");
        var party = RunState.CreateForTest([Fang(), Other()], seed: "KILN");
        var catalog = Enumerable.Range(0, 3).SelectMany(RefinementEvents.Pair).ToArray();
        Check(catalog.DistinctBy(e => e.Id).Count() == 6 && !ModelDb.AllSharedEvents.OfType<RefinementEvent>().Any(),
            "model registration or global pool leak");
        for (var i = 0; i < 3; ++i)
        {
            foreach (var state in new[] { run, other, party })
            {
                state.CurrentActIndex = i;
                state.ActFloor = 3;
                state.Act.GenerateRooms(state);
                var rooms = state.Act.GetRoomsDebug();
                var inserted = rooms.events.OfType<RefinementEvent>().ToArray();
                if (state == run)
                {
                    Check(inserted.Length == 1 && RefinementEvents.Pair(i).Contains(inserted[0]) &&
                        rooms.events.IndexOf(inserted[0]) < 8, $"act {i} insertion");
                    Check(RoomSet.FromSave(rooms.ToSave()).events.SequenceEqual(rooms.events), "event save/restore");
                }
                else Check(inserted.Length == 0 && !catalog.Any(e => e.IsAllowed(state)) &&
                    !rooms.events.Any(e => e is RealmEvent or TrailEvent), "other character or party");
            }
            var source = run.Act.GetRoomsDebug();
            var control = other.Act.GetRoomsDebug();
            Check(source.events.Where(e => e is not (RefinementEvent or PathEvent or RealmEvent or TrailEvent)).SequenceEqual(control.events) &&
                source.normalEncounters.SequenceEqual(control.normalEncounters) && source.Boss.Id == control.Boss.Id,
                "changed original event order or room RNG");
        }
        run.CurrentActIndex = 0;
        LocalContext.NetId = player.NetId;
        try
        {
            manager.SetUpTest(run, new NetSingleplayerGameService(), shouldSave: false);
            await CheckOptions(run, player, catalog);
            GD.Print("[CombatCheck] Refinement events: 6 models, solo act pools, save, RNG, prices, cards, heal, removal, upgrade, cancel and leave passed");
        }
        finally { manager.CleanUp(); }
    }

    private static async Task CheckOptions(RunState run, Player p, RefinementEvent[] catalog)
    {
        var selector = new TestCardSelector();
        using var scope = CardSelectorStack.SetTestSelector(selector);
        async Task<EventModel> Open(int index)
        {
            run.CurrentActIndex = index / 2;
            run.ActFloor = 1;
            Check(!catalog[index].IsAllowed(run), "appeared at act entrance");
            run.ActFloor = 3;
            var ev = catalog[index].ToMutable();
            Check(ev.IsAllowed(run), ev.Id + " not eligible");
            await ev.BeginEvent(p, null, false);
            var waste = index == 3 && p.Deck.Cards.Any(c => c is Cards.SpentGuMaterial && c.IsRemovable);
            Check(ev.CurrentOptions.Count == (waste ? 5 : index is 0 or 3 ? 4 : 3) && !ev.CurrentOptions[^1].IsLocked &&
                ev.CurrentOptions[^1].TextKey.EndsWith(".LEAVE") && ev.Title.GetFormattedText().Length > 0 &&
                ev.InitialDescription.GetFormattedText().Length > 0 && ev.CurrentOptions.All(o =>
                    o.Title.GetFormattedText().Length > 0 && o.Description.GetFormattedText().Length > 0),
                "options / localization " + ev.Id);
            return ev;
        }
        async Task Choose(int index, int option)
        {
            var ev = await Open(index);
            var choice = ev.CurrentOptions[option];
            Check(!choice.IsLocked, choice.TextKey + " locked");
            await choice.Chosen();
            await choice.Chosen();
            Check(ev.IsFinished && ev.CurrentOptions.Count == 0 && ev.Description!.GetFormattedText().Length > 0,
                "did not finish " + choice.TextKey);
        }

        p.Gold = 150;
        var hp = p.Creature.CurrentHp;
        var deck = p.Deck.Cards.ToArray();
        for (int i = 0; i < catalog.Length; i++) await Choose(i, i is 0 or 3 ? 3 : 2);
        Check(p.Gold == 150 && p.Creature.CurrentHp == hp && deck.SequenceEqual(p.Deck.Cards), "leave changed player");
        p.Gold = 24;
        Check((await Open(1)).CurrentOptions[1].IsLocked, "insufficient gold");
        p.Gold = 150;
        await Choose(0, 0);
        var target = p.Deck.Cards.OfType<Cards.CuiHuoGu>().Single();
        await Choose(0, 1);
        await Choose(1, 0);
        await Choose(1, 1);
        Check(p.Gold == 125 && p.Deck.Cards.Count == deck.Length + 4 && p.Deck.Cards.Any(c => c is Cards.WenLuGu) &&
            p.Deck.Cards.Any(c => c is Cards.JiuChong) && p.Deck.Cards.Any(c => c is Cards.SiWeiJiuChong), "early rewards");
        await CreatureCmd.SetCurrentHp(p.Creature, hp - 15);
        await Choose(2, 1);
        Check(p.Creature.CurrentHp == hp - 5, "spring heal");
        await Choose(2, 0);
        Check(p.Gold == 105 && p.Deck.Cards.OfType<Cards.LengCuiGu>().Single().IsUpgraded, "quench");
        await Choose(3, 0);
        await Choose(3, 1);
        await Choose(4, 1);
        await Choose(5, 1);
        Check(p.Gold == 182 && p.Deck.Cards.Any(c => c is Cards.RongCaiGu) && p.Deck.Cards.Any(c => c is Cards.NingCuiGu),
            "slag, mortar or dew reward");
        Check(!RefinementEvent.CanTemper(ModelDb.Card<Cards.ChaYunGu>()) &&
            !RefinementEvent.CanTemper(ModelDb.Card<Cards.GuangYinGu>()) &&
            !RefinementEvent.CanTemper(ModelDb.Card<Cards.YiHouXianGu>()), "promotion, vital or immortal allowed");
        var before = p.Deck.Cards.ToArray();
        await Choose(0, 2);
        await Choose(3, 2);
        await Choose(4, 0);
        await Choose(5, 0);
        Check(p.Gold == 182 && p.Deck.Cards.SequenceEqual(before) && !target.IsUpgraded, "cancel charged or selected");
        var starter = before.First(c => c is Gu.YueGuangGu && c.IsRemovable && !c.IsUpgraded);
        selector.PrepareToSelect(new[] { starter });
        await Choose(4, 0);
        Check(p.Gold == 150 && !p.Deck.Cards.Contains(starter), "removal or price");
        selector.PrepareToSelect(new CardModel[] { target });
        await Choose(5, 0);
        Check(p.Gold == 122 && target.IsUpgraded && !RefinementEvent.CanTemper(target), "upgrade or price");
        var clean = p.Deck.Cards.ToArray();
        for (var i = 0; i < 2; ++i) p.Deck.AddInternal(run.CreateCard<Cards.SpentGuMaterial>(p), silent: true);
        await Choose(3, 2);
        Check(p.Deck.Cards.OfType<Cards.SpentGuMaterial>().Count() == 1 &&
            clean.SequenceEqual(p.Deck.Cards.Where(c => c is not Cards.SpentGuMaterial)) && p.Gold == 122,
            "slag did not clear exactly one spent material");
    }
}
#endif
