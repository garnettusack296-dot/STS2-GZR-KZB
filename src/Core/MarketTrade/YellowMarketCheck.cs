#if COMBAT_CHECK
using Godot;
using GZR_KZB.Cards;
using GZR_KZB.Recipes;
using GZR_KZB.Relics;
using HarmonyLib;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Acts;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.Multiplayer;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Saves.Runs;
using MegaCrit.Sts2.Core.TestSupport;
using MegaCrit.Sts2.Core.Unlocks;
using Market = GZR_KZB.Core.YellowMarket;

namespace GZR_KZB.Core;

internal static partial class YellowMarket
{
    internal static bool Saved(Player p) => _slot!.TryGet((RunState)p.RunState, p.NetId, out _);
}

internal static class YellowMarketCheck
{
    private static void Check(bool test, string what)
    {
        if (!test) throw new InvalidOperationException("YellowMarket: " + what);
    }

    private static string Fingerprint(IEnumerable<Market.Goods> shelf) => string.Join('|', shelf.Select(g =>
        $"{g.Slot}:{g.Card?.Id.Entry}:{g.Relic?.Id.Entry}:{g.Price}:{g.Sold}"));

    private static bool GoodPrice(Market.Goods g) => g switch
    {
        { Card: GuZhenRenCardTemplate { Rank: >= 6 } } => g.Price is >= 100 and <= 220,
        { Card: GuZhenRenCardTemplate { Rank: > 0 } } => g.Price is >= 35 and <= 80,
        { Relic: Parent.Relics.AbstractRecipeRelic or ExtensionRecipeRelicBase } =>
            Market.IsImmortalRecipe(g.Relic) ? g.Price is >= 120 and <= 200 : g.Price is >= 70 and <= 110,
        { Relic.Rarity: RelicRarity.Common } => g.Price is >= 110 and <= 160,
        { Relic.Rarity: RelicRarity.Uncommon } => g.Price is >= 160 and <= 220,
        { Relic.Rarity: RelicRarity.Rare } => g.Price is >= 230 and <= 320,
        { Card: null, Relic: null } => g.Price == 60,
        _ => false
    };

    private static async Task<(RunState Run, Player Player)> Open(bool alternate)
    {
        var p = Player.CreateForNewRun<FangYuanCharacter>(UnlockState.all, 1);
        LocalContext.NetId = p.NetId;
        var run = RunState.CreateForTest([p], [ModelDb.Act<Overgrowth>()], seed: "FIVE-REGIONS");
        var manager = RunManager.Instance;
        manager.SetUpTest(run, new NetSingleplayerGameService(), shouldSave: false);
        Check(Market.Balance(p) == 0 && Market.Stock(p).Count == 0 && !await Market.Transfer(p, 10, true),
            "account leaked across runs or trade outside shop");
        var start = new MapPoint(0, 0) { PointType = MapPointType.Monster };
        var boss = new MapPoint(0, 5) { PointType = MapPointType.Boss };
        var map = new MockCraftedActMap(1, 6, start, boss);
        var previous = start;
        for (int row = 1; row < 5; row++)
        {
            map.Put(0, row, row % 2 == 1 ? MapPointType.Shop : MapPointType.Unknown);
            var next = map.GetPoint(0, row)!;
            previous.AddChildPoint(next);
            previous = next;
        }
        previous.AddChildPoint(boss);
        run.Map = map;
        run.Act.GenerateRooms(run);
        run.ActFloor = 2;
        run.AddVisitedMapCoord(map.GetPoint(0, 1)!.coord);
        run.AppendToMapPointHistory(MapPointType.Shop, RoomType.Shop, null);
        await manager.EnterRoom(new MerchantRoom());
        if (alternate)
        {
            p.Deck.AddInternal(run.CreateCard<GuangYinGu>(p), silent: true);
            p.Deck.AddInternal(run.CreateCard<YiHouXianGu>(p), silent: true);
            p.AddRelicInternal(ModelDb.Relic<RecipeSanXiHouXian>().ToMutable(), silent: true);
        }
        p.Gold = 1000;
        return (run, p);
    }

    internal static async Task Run()
    {
        var manager = RunManager.Instance;
        Check(TestMode.IsOn && !manager.IsInProgress && Market.Ready, "requires idle TestMode and per-run store");
        try
        {
            var (run, p) = await Open(false);
            var rng = OpeningDeckCheck.StreamState(run);
            var relicCount = p.Relics.Count();
            var stock = Market.Stock(p);
            var initial = Fingerprint(stock);
            foreach (var offer in stock) _ = Market.CanBuy(p, offer);
            Check(stock.Count == 10 && stock.All(g => GoodPrice(g) && !g.Sold) &&
                stock.Select(g => g.Slot).SequenceEqual(Enumerable.Range(0, 10)) &&
                Market.Stock(p).SequenceEqual(stock) && p.Relics.Count() == relicCount && !Market.Saved(p) &&
                OpeningDeckCheck.StreamState(run) == rng, "browse mutated RNG, issued a receipt or changed stock: " + initial);

            p.AddRelicInternal(ModelDb.Relic<DragonFruit>().ToMutable(), silent: true);
            var hp = p.Creature.MaxHp;
            Check(!await Market.Transfer(p, 0, true) && !await Market.Transfer(p, 1, false) &&
                !await Market.Transfer(p, int.MaxValue, true) && !Market.Saved(p), "invalid transfer wrote a ledger");
            bool nested = false, fired = false;
            void OnGold()
            {
                if (fired) return;
                fired = true;
                nested = Market.Transfer(p, 10, true).GetAwaiter().GetResult();
            }
            p.GoldChanged += OnGold;
            try { Check(await Market.Transfer(p, 100, true), "deposit"); }
            finally { p.GoldChanged -= OnGold; }
            Check(fired && !nested && p.Gold == 900 && Market.Balance(p) == 100 &&
                await Market.Transfer(p, 50, false) && await Market.Transfer(p, 50, false) &&
                p.Gold == 1000 && Market.Balance(p) == 0 && p.Creature.MaxHp == hp, "nested transfer or Dragon Fruit");
            Check(await Market.Transfer(p, 10, true) && !Market.SpendRemote(p, 11) && Market.SpendRemote(p, 10), "remote funds");
            Market.RestoreRemote(p, 11);
            Check(Market.Balance(p) == 0, "forged remote refund");
            Market.RestoreRemote(p, 10);
            Market.RestoreRemote(p, 10);
            Check(Market.Balance(p) == 10 && p.Gold == 990 && p.Creature.MaxHp == hp, "remote double refund");

            var selected = stock.First(g => g.Card != null && Market.CanBuy(p, g));
            var cards = p.Deck.Cards.Count;
            p.Gold = selected.Price - 11;
            Check(!await Market.Buy(p, selected) && !Market.CanBuy(p, selected) && Market.Balance(p) == 10 &&
                p.Gold == selected.Price - 11 && Fingerprint(Market.Stock(p)) == initial, "insufficient cash reserved stock");
            p.Gold = 990;
            Check(!await Market.Buy(p, selected with { Price = 1 }) && !await Market.Buy(p, selected with { }) &&
                await Market.Buy(p, selected) && !await Market.Buy(p, selected) && Market.Balance(p) == 0 &&
                p.Gold == 1000 - selected.Price && p.Deck.Cards.Count == cards + 1 && Market.Stock(p)[selected.Slot].Sold,
                "mixed tender, stale or duplicate purchase");

            await Sales(run, p);
            var expected = Fingerprint(Market.Stock(p));
            var expectedGold = p.Gold;
            var expectedBalance = Market.Balance(p);
            var old = p;
            var map = run.Map;
            var floor = run.ActFloor;
            // RitsuLib adds player data at the save-store boundary, not in
            // SaveManager.ToJson. Round-trip the actual augmented bytes in memory.
            var captured = manager.ToSave(null);
            var registry = AccessTools.TypeByName("STS2RitsuLib.RunData.RunSavedDataRegistry");
            var inject = AccessTools.Method(registry, "InjectIntoUtf8Json").CreateDelegate<Func<byte[], SerializableRun, byte[]>>();
            var attach = AccessTools.Method(registry, "AttachDocumentFromJson").CreateDelegate<Action<SerializableRun, string>>();
            var vanilla = System.Text.Encoding.UTF8.GetBytes(SaveManager.ToJson(captured));
            var bytes = inject(vanilla, captured);
            Check(bytes.Length > vanilla.Length, "save envelope missing");
            manager.CleanUp();
            var json = System.Text.Encoding.UTF8.GetString(bytes);
            var save = SaveManager.FromJson<SerializableRun>(json).SaveData ?? throw new InvalidOperationException("save decode");
            Check(!ReferenceEquals(save, captured), "fresh save decode");
            attach(save, json);
            GD.Print($"[YellowMarket] UTF-8 restore: {vanilla.Length} base, {bytes.Length} with run data");
            run = RunState.FromSerializable(save);
            p = run.Players.Single();
            LocalContext.NetId = p.NetId;
            await manager.SetUpSavedSingleplayer(run, save);
            AccessTools.Property(typeof(RunManager), nameof(RunManager.ShouldSave)).SetValue(manager, false);
            manager.Launch();
            run.Map = map;
            run.ActFloor = floor;
            await manager.EnterRoom(new MerchantRoom());
            Check(Market.Saved(p) && p.Gold == expectedGold && Market.Balance(p) == expectedBalance &&
                Market.IsSpent(p, ModelDb.Relic<RecipeImmortalGhostHand>()) && Fingerprint(Market.Stock(p)) == expected &&
                !await Market.Buy(p, selected) && !await Market.Transfer(old, 10, false), "run restore or stale callback");
            var current = Market.Stock(p).First(g => !g.Sold);
            run.AddVisitedMapCoord(run.Map.GetPoint(0, 3)!.coord);
            run.ActFloor += 2;
            Check(Fingerprint(Market.Stock(p)) != expected && Market.Stock(p).All(g => !g.Sold) &&
                !await Market.Buy(p, current) && Market.Balance(p) == expectedBalance, "next shop stock or stale quote");
            manager.CleanUp();
            (run, p) = await Open(true);
            Check(Fingerprint(Market.Stock(p)) == initial && !Market.Saved(p) &&
                !Market.IsSpent(p, ModelDb.Relic<RecipeImmortalGhostHand>()), "market followed build or carried account across runs");
            await MoreOffers(run, p);
            GD.Print($"[YellowMarket] {ParentMod.Id}: RNG isolation, 10 fixed lots, remote refunds, double click, " +
                "Dragon Fruit, mixed payment, old and new scrolls, saved run, restart, map and rejected grant passed");
        }
        finally { if (manager.IsInProgress) manager.CleanUp(); }
    }

    // No seeded fixture needs to guarantee an item type. Sample other shop keys
    // on a throwaway map, keeping the very same real merchant synchronizer.
    private static async Task MoreOffers(RunState run, Player p)
    {
        var map = new MockCraftedActMap(1, 68, new MapPoint(0, 0), new MapPoint(0, 67));
        run.Map = map;
        bool refused = false, boughtMap = false, boughtScroll = false, boughtRelic = false;
        Check(await Market.Transfer(p, 10, true), "deposit before refused grant");
        for (int row = 3; row < 67 && !(refused && boughtMap && boughtScroll && boughtRelic); row += 2)
        {
            map.Put(0, row, MapPointType.Shop);
            map.Put(0, row + 1, MapPointType.Unknown);
            var shop = map.GetPoint(0, row)!;
            shop.AddChildPoint(map.GetPoint(0, row + 1)!);
            run.AddVisitedMapCoord(shop.coord);
            run.ActFloor = row + 1;
            var stock = Market.Stock(p);
            Check(stock.Count == 10 && stock.All(GoodPrice), "category, price or slot count");
            if (!refused)
            {
                var offer = stock.FirstOrDefault(g => g.Card is GuZhenRenCardTemplate { Rank: >= 6 } && Market.CanBuy(p, g));
                if (offer == null) continue;
                // A concurrent native hook acquired this unique Gu between the
                // quote and delivery. The debit must be completely rolled back.
                bool inserted = false;
                void Acquire()
                {
                    if (inserted) return;
                    inserted = true;
                    p.Deck.AddInternal(run.CreateCard(offer.Card!, p), silent: true);
                }
                p.GoldChanged += Acquire;
                try { Check(!await Market.Buy(p, offer), "duplicate immortal was granted"); }
                finally { p.GoldChanged -= Acquire; }
                Check(inserted && p.Gold == 990 && Market.Balance(p) == 10 && !Market.Stock(p)[offer.Slot].Sold &&
                    !Market.CanBuy(p, offer), "failed grant did not reverse both purses and sale bit");
                Check(await Market.Transfer(p, 990, true), "deposit entire purse");
                refused = true;
            }
            foreach (var g in stock)
            {
                bool mapOffer = g.Card == null && g.Relic == null;
                bool scroll = g.Relic is ExtensionRecipeRelicBase or Parent.Relics.AbstractRecipeRelic;
                // Skip those which would open another native picker in the test.
                bool ordinary = !scroll && g.Relic != null &&
                    g.Relic.GetType().GetMethod(nameof(RelicModel.AfterObtained))?.DeclaringType == typeof(RelicModel);
                if (!(mapOffer && !boughtMap || scroll && !boughtScroll || ordinary && !boughtRelic) || !Market.CanBuy(p, g)) continue;
                int before = Market.Balance(p);
                Check(await Market.Buy(p, g) && Market.Balance(p) == before - g.Price && p.Gold == 0 &&
                    !await Market.Buy(p, g), "prepaid delivery or duplicate debit");
                if (mapOffer)
                {
                    Check(p.GetRelic<MarketLetter>()?.Kind == MarketRumors.Inheritance && !MarketRumors.CanBuyMap(p), "map receipt");
                    boughtMap = true;
                }
                else
                {
                    Check(p.Relics.Any(r => r.Id == g.Relic!.Id), "purchased relic not owned");
                    boughtScroll |= scroll;
                    boughtRelic |= ordinary;
                }
            }
        }
        Check(refused && boughtMap && boughtScroll && boughtRelic, $"missing coverage {refused}/{boughtMap}/{boughtScroll}/{boughtRelic}");
    }

    private static async Task Sales(RunState run, Player p)
    {
        var used = (RecipeImmortalGhostHand)ModelDb.Relic<RecipeImmortalGhostHand>().ToMutable();
        var old = (RecipeZhongWangSuoGui)ModelDb.Relic<RecipeZhongWangSuoGui>().ToMutable();
        var unused = ModelDb.Relic<RecipeTianGuangLunZhuan>().ToMutable();
        var mud = ModelDb.Relic<MireJar>().ToMutable();
        var native = (Parent.Relics.AbstractRecipeRelic)ModelDb.Relic<Parent.Relics.RecipeGuangYinFeiRen>().ToMutable();
        foreach (var r in new RelicModel[] { used, old, unused, mud, native }) p.AddRelicInternal(r, silent: true);
        Check(Market.SellPrice(used) == 60 && Market.SellPrice(unused) == 35 && Market.SellPrice(mud) == 100,
            "fresh quotes");
        used.IsCrafted = true;
        old.IsCrafted = true;
        native.IsCrafted = true;
        var move = run.CreateCard(used.RewardCard, p);
        p.Deck.AddInternal(move, silent: true);
        var deck = p.Deck.Cards.ToArray();
        var gold = p.Gold;
        var hp = p.Creature.MaxHp;
        var offers = Market.Sellable(p);
        Check(offers.Contains(used) && offers.Contains(unused) && offers.Contains(mud) && offers.Contains(native) &&
            !offers.OfType<DragonFruit>().Any() && Market.SellPrice(used) == 25 && Market.SellPrice(old) == 15 &&
            Market.SellPrice(native) is 15 or 25,
            "old scroll eligibility");
        Check(!await Market.Sell(p, ModelDb.Relic<RecipeTianGuangLunZhuan>().ToMutable(), false) &&
            !await Market.Sell(p, p.GetRelic<DragonFruit>()!, false),
            "forged or protected relic");
        Check(await Market.Sell(p, used, true) && !await Market.Sell(p, used, false) && Market.Balance(p) == 25 &&
            p.Gold == gold && p.Creature.MaxHp == hp + 1 && !p.Relics.Contains(used) && Market.IsSpent(p, used) &&
            p.Deck.Cards.SequenceEqual(deck) && used.IsCrafted, "old scroll modified deck, paid twice or reset");
        var nativeQuote = Market.SellPrice(native);
        Check(await Market.Sell(p, native, true) && await Market.Sell(p, old, true) &&
            await Market.Sell(p, unused, false) && await Market.Sell(p, mud, false) &&
            Market.IsSpent(p, native) && !Market.IsSpent(p, unused) && p.Gold == gold + 135 &&
            Market.Balance(p) == 40 + nativeQuote && p.Deck.Cards.SequenceEqual(deck), "native/unused/mud receipts");
        var drop = AccessTools.Method(ParentMod.FindType("Systems.ShaZhaoRecipeDropSystem")!, "GetUnownedRecipes");
        var pool = (List<RelicModel>)drop.Invoke(null, [p])!;
        Check(!pool.Any(r => r.Id == used.Id || r.Id == native.Id), "sold crafted scroll became a fresh drop");
    }
}
#endif
