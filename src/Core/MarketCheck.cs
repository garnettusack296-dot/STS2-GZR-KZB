#if COMBAT_CHECK
using Godot;
using System.Text.Json;
using GZR_KZB.Cards;
using GZR_KZB.Events;
using GZR_KZB.Recipes;
using GZR_KZB.Relics;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Acts;
using MegaCrit.Sts2.Core.Models.Encounters.Mocks;
using MegaCrit.Sts2.Core.Multiplayer;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Saves.Runs;
using MegaCrit.Sts2.Core.TestSupport;
using MegaCrit.Sts2.Core.Unlocks;

namespace GZR_KZB.Core;

internal static class MarketCheck
{
    private static void Check(bool ok, string what)
    {
        if (!ok) throw new InvalidOperationException("Market: " + what);
    }

    internal static async Task Run()
    {
        var manager = RunManager.Instance;
        Check(TestMode.IsOn && !manager.IsInProgress, "requires idle TestMode");
        foreach (int kind in new[] { MarketRumors.Inheritance, MarketRumors.GuLead, MarketRumors.Ingredient, -1, -2, -3 })
        {
            var p = Player.CreateForNewRun<FangYuanCharacter>(UnlockState.all,1);
            LocalContext.NetId = p.NetId;
            var run = RunState.CreateForTest([p], [ModelDb.Act<Overgrowth>()], seed: "MARKET");
            manager.SetUpTest(run,new NetSingleplayerGameService(),shouldSave:false);
            try { await Purchase(run,p,Math.Abs(kind),kind < 0); }
            finally { manager.CleanUp(); }
        }
        await RepeatMap(UnlockState.all);
        await RepeatMap(UnlockState.none);
        GD.Print("[CombatCheck] Market: shop, picker, map route, repeat maps, three deliveries, three refunds and contract reloads passed");
    }

    // Two different merchants on one path. One earlier ? puts the second paid
    // room at the tutorial's forced fight, not just a lucky event roll.
    private static async Task RepeatMap(UnlockState unlocks)
    {
        var p = Player.CreateForNewRun<FangYuanCharacter>(unlocks, 1);
        LocalContext.NetId = p.NetId;
        var run = RunState.CreateForTest([p], [ModelDb.Act<Overgrowth>()], seed: "TWO-LETTERS");
        var manager = RunManager.Instance;
        manager.SetUpTest(run, new NetSingleplayerGameService(), shouldSave: false);
        try
        {
            var start = new MapPoint(0, 0) { PointType = MapPointType.Unknown };
            var boss = new MapPoint(0, 5) { PointType = MapPointType.Boss };
            var map = new MockCraftedActMap(1, 6, start, boss);
            var previous = start;
            for (int row = 1; row <= 4; row++)
            {
                map.Put(0, row, row % 2 == 1 ? MapPointType.Shop : MapPointType.Unknown);
                var next = map.GetPoint(0, row)!;
                previous.AddChildPoint(next);
                previous = next;
            }
            previous.AddChildPoint(boss);
            run.Map = map;
            run.Act.GenerateRooms(run);
            run.AppendToMapPointHistory(MapPointType.Unknown, RoomType.Event, null);
            p.Gold = 200;
            for (int purchase = 1; purchase <= 2; purchase++)
            {
                var shop = map.GetPoint(0, 2 * purchase - 1)!;
                var question = map.GetPoint(0, 2 * purchase)!;
                await manager.EnterMapCoord(shop.coord).WaitAsync(TimeSpan.FromSeconds(5));
                if (purchase == 2 && run.UnlockState.NumberOfRuns == 0)
                    Check(run.Odds.UnknownMapPoint.Roll(Array.Empty<RoomType>(), run) == RoomType.Monster,
                        "the unpurchased tutorial fight must remain intact");
                var offer = MarketRumors.Offers(p).Single(o => o.Kind == MarketRumors.Inheritance);
                Check(await MarketRumors.Buy(p, offer) && MarketRumors.Mark(p, question), "repeat receipt or ring " + purchase);
                if (purchase == 2) p.SyncWithSerializedPlayer(p.ToSerializable());
                var letter = p.GetRelic<MarketLetter>()!;
                Check(MarketRumors.Mark(p, question) && letter.Floor == run.ActFloor, "ring missing after reload");
                await manager.EnterMapCoord(question.coord).WaitAsync(TimeSpan.FromSeconds(5));
                GD.Print($"[RepeatMap] {ParentMod.Id} runs={run.UnlockState.NumberOfRuns} purchase={purchase} " +
                    $"room={run.CurrentRoom?.RoomType} id={run.CurrentRoom?.ModelId} pending={letter.Kind} gold={p.Gold}");
                Check(run.CurrentRoom is EventRoom ev && ev.CanonicalEvent.Id == EncounterPaths.ForRumor(p).Id &&
                    letter.Kind == 0 && p.Gold == 200 - 60 * purchase, $"marked question #{purchase} was not delivered");
            }
        }
        finally { manager.CleanUp(); }
    }

    private static async Task Purchase(RunState run, Player p, int kind, bool refund)
    {
        var manager = RunManager.Instance;
        var shop = new MapPoint(0,0) {PointType = MapPointType.Shop};
        var boss = new MapPoint(0,4) {PointType = MapPointType.Boss};
        var map = new MockCraftedActMap(3,5,shop,boss);
        map.Put(0,1,MapPointType.Shop);
        map.Put(0,2,MapPointType.Unknown);
        map.Put(1,2,MapPointType.Monster);
        map.Put(2,2,MapPointType.RestSite);
        map.Put(0,3,MapPointType.Unknown);
        var merchant = map.GetPoint(0,1)!;
        var first = map.GetPoint(0,2)!;
        var second = map.GetPoint(0,3)!;
        var battle = map.GetPoint(1,2)!;
        var rest = map.GetPoint(2,2)!;
        shop.AddChildPoint(merchant);
        merchant.AddChildPoint(first); merchant.AddChildPoint(battle); merchant.AddChildPoint(rest);
        first.AddChildPoint(second); second.AddChildPoint(boss); battle.AddChildPoint(boss); rest.AddChildPoint(boss);
        run.Map = map;
        run.ActFloor = 2;
        run.AddVisitedMapCoord(merchant.coord);
        run.Act.GenerateRooms(run);
        await manager.EnterRoom(new MerchantRoom());
        p.Gold = 200;
        p.Deck.AddInternal(run.CreateCard<GuangYinGu>(p),silent:true);
        var primary = run.CreateCard<YiHouXianGu>(p);
        primary.UpgradeInternal(silent:true); primary.FinalizeUpgradeInternal();
        p.Deck.AddInternal(primary,silent:true);
        var formula = ModelDb.Relic<RecipeSanXiHouXian>().ToMutable();
        p.AddRelicInternal(formula,silent:true);
        var expectedPaths = ModSettingsPage.ResolvePath("enslavement") == null ? 21 : 22;
        Check(Pilgrimage.Solo(p) && Pilgrimage.Paths().Select(t => Pilgrimage.PathCard(t.Tag).Id).Distinct().Count() == expectedPaths &&
            Pilgrimage.PathCard(ExpansionDaoTags.QiDao) is XiaoJiaZiQiGu,
            "available paths or Vital Gu previews");
        var mats = Pilgrimage.Missing(p).Select(i => i.Material).ToList();
        Check(mats.Count == 2 && mats.All(c => c is HuiSuGu or YueGu), "wrong missing parts for Three Breaths");
        var pool = Pilgrimage.Pool(p).ToArray();
        Check(pool.All(c => c is not (AbstractBenMingGuCard or AbstractShaZhaoCard or PilgrimageChoice or SpentGuMaterial or
            YiHouXianGu or FangWeiGu) && !MainDaoResonanceSystem.IsPermanentMeal(c)), "protected cards or duplicate immortal");
        var stock = MarketRumors.Offers(p);
        Check(stock.Count == 3 && stock.All(o => o.Available && !string.IsNullOrWhiteSpace(o.Description)), "stock");
        if (kind == MarketRumors.Inheritance && !refund) await MarketPanelCheck.Run(p);
        var offer = stock.Single(o => o.Kind == kind);
        Check(!await MarketRumors.Buy(p, offer with { Cost = 0 }) && p.Gold == 200, "forged offer");
        var picker = new TestCardSelector();
        using var scope = CardSelectorStack.SetTestSelector(picker);
        if (kind != MarketRumors.Inheritance)
        {
            picker.PrepareToSelect(Array.Empty<int>());
            Check(!await MarketRumors.Buy(p,offer) && p.Gold == 200 && p.GetRelic<MarketLetter>() == null,"paid cancellation");
            picker.PrepareToSelect(new[] {0});
            picker.PrepareToSelect(new[] {0});
        }
        Check(await MarketRumors.Buy(p,offer) && p.Gold == 200-offer.Cost && MarketRumors.Offers(p).Count == 0 &&
            !await MarketRumors.Buy(p,offer),"double charge");
        var data = JsonSerializationUtility.GetTypeInfo<SerializablePlayer>();
        p.SyncWithSerializedPlayer(JsonSerializer.Deserialize(JsonSerializer.Serialize(p.ToSerializable(),data),data)!);
        var note = p.GetRelic<MarketLetter>()!;
        Check(note.Kind == kind && note.Floor == 2 && p.Gold == 200-offer.Cost && !note.DynamicDescription.GetFormattedText().Contains('{'),
            "unreadable receipt");
        Check(MarketRumors.Mark(p,first) == (kind == MarketRumors.Inheritance) && !MarketRumors.Mark(p,second) &&
            !MarketRumors.Mark(p,battle), "wrong map markers");
        if (refund && kind != MarketRumors.Ingredient)
        {
            run.AddVisitedMapCoord(rest.coord); run.ActFloor++;
            await note.AfterRoomEntered(new MerchantRoom());
            await note.AfterRoomEntered(new MerchantRoom());
            Check(p.Gold == 200 && note.Kind == 0 && MarketRumors.Offers(p).All(o => o.Kind == MarketRumors.Ingredient), "refund or impossible sale");
            return;
        }
        if (kind == MarketRumors.Inheritance)
        {
            await manager.EnterMapCoord(first.coord).WaitAsync(TimeSpan.FromSeconds(5));
            Check(run.CurrentRoom is EventRoom ev && ev.CanonicalEvent.Id == EncounterPaths.ForRumor(p).Id && note.Kind == 0 &&
                !MarketRumors.Mark(p,second) && p.Gold == 140, "next question was not the inheritance");
            return;
        }
        run.AddVisitedMapCoord(battle.coord); run.ActFloor++;
        var room = new CombatRoom(ModelDb.Encounter<MockMonsterEncounter>().ToMutable(),run);
        run.PopCurrentRoom(); run.PushRoom(room);
        await note.AfterRoomEntered(room);
        Check(note.Kind == kind, "delivery prematurely expired at last fight");
        var count = p.Deck.Cards.Count;
        if (kind == MarketRumors.Ingredient)
        {
            if (refund) p.Deck.AddInternal(run.CreateCard<HuiSuGu>(p),silent:true);
            await note.AfterCombatVictory(room);
            await note.AfterCombatVictory(room);
            Check(note.Kind == 0 && p.Gold == (refund ? 200 : 120) && p.Deck.Cards.Count == count+1 &&
                ExtensionRecipeCraftSystem.GetCraftableRecipes(p).Single() is RecipeSanXiHouXian,
                "material not usable, duplicate or stale order");
            return;
        }
        var sought = pool.Single(c => c.Id.Entry == note.Target);
        var trial = CardCreationOptions.ForRoom(p,RoomType.Monster);
        var other = pool.First(c => c.Rarity != sought.Rarity);
        var equal = pool.First(c => c.Rarity == sought.Rarity && c.Id != sought.Id);
        IEnumerable<CardCreationResult> options = [new(run.CreateCard(other,p))];
        trial = trial.WithFlags(CardCreationFlags.IsCardReward);
        Check(!MarketRumors.FulfillCardOffer(p,trial,ref options) && note.Kind == kind,"promoted rarity");
        var payment = run.CreateCard(equal,p);
        options = [new(payment)];
        Check(!MarketRumors.FulfillCardOffer(p,(trial with {}).WithFilter(c => c.Id != sought.Id),ref options),"ignored filter");
        if (payment.IsUpgradable) { payment.UpgradeInternal(silent:true); payment.FinalizeUpgradeInternal(); }
        MainDaoResonanceSystem.CreateForRewardPostfix(p,1,trial,ref options);
        var offered = options.Single().Card;
        Check(note.Kind == 0 && offered.Id == sought.Id && offered.CurrentUpgradeLevel == payment.CurrentUpgradeLevel &&
            p.Deck.Cards.Count == count && p.Gold == 160, "paid choice not honored exactly once");
        Check(!MarketRumors.FulfillCardOffer(p,trial,ref options),"repeat delivery");
        var guarded = CardCreationOptions.ForNonCombatWithUniformOdds([p.Character.CardPool],
            c => c is SpentGuMaterial or PilgrimageChoice or KeGu);
        Check(CardFactory.CreateForReward(p,3,guarded).Single().Card is KeGu,"curse or preview in reward pool");
    }
}
#endif
