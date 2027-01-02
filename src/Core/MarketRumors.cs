using GZR_KZB.Events;
using GZR_KZB.Relics;
using HarmonyLib;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Odds;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;

namespace GZR_KZB.Core;

internal sealed record MarketOffer(int Kind, string Title, string Description, int Cost, bool Available);

internal static class MarketRumors
{
    internal const int GuLead = 1, Inheritance = 2, Ingredient = 3;
    private static readonly HashSet<Player> Buying = [];

    internal static void Initialize()
    {
        try
        {
            new Harmony(Entry.ModId + ".MarketTutorial").Patch(
                AccessTools.DeclaredMethod(typeof(UnknownMapPointOdds), nameof(UnknownMapPointOdds.Roll)),
                postfix: new HarmonyMethod(typeof(MarketRumors), nameof(TutorialQuestion)));
        }
        catch (Exception ex) { Entry.Logger.Warn($"Market: tutorial exception unavailable: {ex.Message}"); }
    }

    // The first run's third ? returns Monster before the game's normal room
    // modifiers. Honour a paid ring without rerolling or changing other rooms.
    private static void TutorialQuestion(IRunState runState, ref RoomType __result)
    {
        if (__result != RoomType.Monster || runState.UnlockState.NumberOfRuns != 0 ||
            runState.Players is not [var p] || p.GetRelic<MarketLetter>() is not { } note || !AtMarkedPoint(note) ||
            runState.MapPointHistory.SelectMany(act => act).Count(point => point.MapPointType == MapPointType.Unknown) != 2) return;
        __result = RoomType.Event;
    }

    private static int Price(int kind) => kind switch { GuLead => 40, Inheritance => 60, Ingredient => 80, _ => 0 };
    private static string Text(string key) => new LocString("card_selection", "GZR_KZB_MARKET_" + key).GetFormattedText();
    internal static bool Visible(Player p) => Pilgrimage.Solo(p) && p.Creature.IsAlive &&
        p.RunState.CurrentActIndex is >= 0 and < 3 && p.RunState.CurrentRoom is MerchantRoom;

    private static bool AtSameShop(Player p, MarketLetter note) =>
        note.Act == p.RunState.CurrentActIndex && note.Floor == p.RunState.ActFloor;

    internal static string Describe(MarketLetter note)
    {
        if (note.Kind == Inheritance) return Text("MAP_PENDING");
        if (note.Kind is not (GuLead or Ingredient)) return "";
        var name = ModelDb.AllCards.FirstOrDefault(c => c.Id.Entry == note.Target)?.Title ?? "—";
        var label = new LocString("card_selection", "GZR_KZB_MARKET_" + (note.Kind == GuLead ? "GU_PENDING" : "MAT_PENDING"));
        label.Add("Target", name + (note.Upgraded ? "+" : ""));
        return label.GetFormattedText();
    }

    internal static string Status(Player player)
    {
        if (player.GetRelic<MarketLetter>() is { } note)
        {
            if (note.Kind != 0) return Describe(note);
            if (AtSameShop(player, note)) return Text("SOLD");
        }
        return Text(Offers(player).Count == 0 ? "EMPTY" : "TERMS");
    }

    // Deliberately do not look ahead into the event or encounter decks. Follow
    // actual graph edges, not row numbers: a ? on a different branch is not stock.
    internal static IEnumerable<MapPoint> Ahead(MapPoint? start, bool stopAtQuestion = false)
    {
        if (start == null) yield break;
        var seen = new HashSet<MapPoint> { start };
        var queue = new Queue<MapPoint>(start.Children);
        while (queue.TryDequeue(out var point))
        {
            if (!seen.Add(point)) continue;
            yield return point;
            if (stopAtQuestion && OpenQuestion(point)) continue;
            foreach (var child in point.Children) queue.Enqueue(child);
        }
    }

    private static bool OpenQuestion(MapPoint? point) => point is { PointType: MapPointType.Unknown, Quests.Count: 0 };
    private static bool Battle(MapPoint point) => point.PointType is MapPointType.Monster or MapPointType.Elite or MapPointType.Boss;

    internal static bool Mark(Player p, MapPoint point) => OpenQuestion(point) &&
        p.GetRelic<MarketLetter>() is { Kind: Inheritance, IsMelted:false } letter &&
        letter.Act == p.RunState.CurrentActIndex && Pilgrimage.Solo(p) &&
        Ahead(p.RunState.CurrentMapPoint, true).Contains(point);

    internal static bool AtMarkedPoint(MarketLetter note) => note.Kind == Inheritance && !note.IsMelted &&
        Pilgrimage.Solo(note.Owner) && note.Owner.RunState is { } run && run.CurrentActIndex == note.Act &&
        run.ActFloor > note.Floor && OpenQuestion(run.CurrentMapPoint);

    private static IEnumerable<CardModel> Searchable(Player p)
    {
        var tags = Pilgrimage.Paths().Select(path => path.Tag).ToHashSet();
        var owned = p.Deck.Cards.Select(c => c.Id).ToHashSet();
        return Pilgrimage.Pool(p).Where(c => c is GuZhenRenCardTemplate { Rank: > 0 } &&
            !owned.Contains(c.Id) && c.Tags.Any(tags.Contains));
    }

    // Check eligibility again after a native picker. The broker and the rug
    // share the old letter format, but never each other's payment channels.
    private static bool FreeLetter(Player p) => p.GetRelic<MarketLetter>() is not { } note ||
        !note.IsMelted && note.Kind == 0 && !AtSameShop(p, note);

    internal static bool CanBuyMap(Player p) => Visible(p) && FreeLetter(p) &&
        Ahead(p.RunState.CurrentMapPoint).Any(OpenQuestion);

    internal static Task<bool> GrantPaidMap(Player p) => CanBuyMap(p)
        ? Accept(p, Inheritance, prepaid: true) : Task.FromResult(false);

    internal static bool CanAskOutside(Player p, int kind) => kind is GuLead or Ingredient &&
        Offers(p, outside: true).Any(o => o.Kind == kind && o.Available);

    internal static Task<bool> AskOutside(Player p, int kind) => CanAskOutside(p, kind)
        ? Accept(p, kind, outside: true) : Task.FromResult(false);

    internal static IReadOnlyList<MarketOffer> Offers(Player p, bool outside = false)
    {
        if (!FreeLetter(p)) return [];
        if (outside)
        {
            if (!Pilgrimage.Solo(p) || !p.Creature.IsAlive || p.RunState.CurrentActIndex is < 0 or >= 3 ||
                p.RunState.CurrentRoom is not EventRoom) return [];
        }
        else if (!Visible(p)) return [];
        var future = Ahead(p.RunState.CurrentMapPoint).ToArray();
        var offers = new List<MarketOffer>();
        void Offer(int kind, string key) => offers.Add(new(kind, Text(key), Text(key + "_DETAIL"), Price(kind), p.Gold >= Price(kind)));
        // No guessed stock when the map is absent, or only a boss (rare-only
        // rewards) remains. Await the same rarity; never create a rare slot.
        if (future.Any(c => c.PointType is MapPointType.Monster or MapPointType.Elite) && Searchable(p).Any()) Offer(GuLead,"GU");
        if (!outside && future.Any(OpenQuestion)) Offer(Inheritance,"MAP");
        if (future.Any(Battle) && Pilgrimage.Missing(p).Any()) Offer(Ingredient,"MAT");
        return offers;
    }

    internal static Task<bool> Buy(Player p, MarketOffer offer) => offer.Available && Offers(p).Contains(offer)
        ? Accept(p, offer.Kind) : Task.FromResult(false);

    private static async Task<bool> Accept(Player p, int kind, bool prepaid = false, bool outside = false)
    {
        if (!Buying.Add(p)) return false;
        try
        {
            var room = p.RunState.CurrentRoom;
            bool Valid() => p.RunState.CurrentRoom == room && (prepaid ? kind == Inheritance && CanBuyMap(p) :
                Offers(p, outside).Any(o => o.Kind == kind && o.Available));
            var context = new BlockingPlayerChoiceContext();
            CardModel? target = null, move = null;
            if (kind == GuLead)
            {
                var pool = Searchable(p).ToArray();
                var tags = Pilgrimage.Primary(p);
                if (Ascension.Secondary(p) is { } secondary) tags.Add(secondary);
                var paths = Pilgrimage.Paths().Where(path => pool.Any(c => c.Tags.Contains(path.Tag)))
                    .OrderByDescending(path => tags.Contains(path.Tag)).ToArray();
                var pathCard = await Pilgrimage.Pick(context, p, paths.Select(path => Pilgrimage.PathCard(path.Tag)), "GZR_KZB_MARKET_PATH");
                if (pathCard == null) return false;
                var path = paths.First(pair => Pilgrimage.PathCard(pair.Tag).Id == pathCard.Id);
                target = await Pilgrimage.Pick(context, p, pool.Where(c => c.Tags.Contains(path.Tag)), "GZR_KZB_MARKET_PICK");
                if (target == null || !Searchable(p).Any(c => c.Id == target.Id)) return false;
            }
            else if (kind == Ingredient)
            {
                var missing = Pilgrimage.Missing(p).ToArray();
                move = await Pilgrimage.Pick(context, p, missing.Select(m => m.Move).DistinctBy(c => c.Id), "GZR_KZB_INQUIRY_FORMULA");
                if (move == null) return false;
                target = await Pilgrimage.Pick(context, p, missing.Where(m => m.Move.Id == move.Id).Select(m => m.Material),
                    "GZR_KZB_INQUIRY_MATERIAL");
                if (target == null || !Pilgrimage.Missing(p).Any(m => m.Move.Id == move.Id && m.Material.Id == target.Id &&
                    m.Material.IsUpgraded == target.IsUpgraded)) return false;
            }
            if (!Valid()) return false;
            var letter = p.GetRelic<MarketLetter>() ?? await RelicCmd.Obtain<MarketLetter>(p);
            if (letter == null || letter.IsMelted || letter != p.GetRelic<MarketLetter>() || !Valid()) return false;
            if (!prepaid)
            {
                int gold = p.Gold;
                await PlayerCmd.LoseGold(Price(kind), p);
                if (p.Gold == gold) return false;
            }
            letter.Act = p.RunState.CurrentActIndex;
            letter.Floor = p.RunState.ActFloor;
            letter.Target = target?.Id.Entry ?? "";
            letter.Formula = move?.Id.Entry ?? "";
            letter.Upgraded = target?.IsUpgraded ?? false;
            letter.Kind = kind;
            letter.Flash();
            return true;
        }
        finally { Buying.Remove(p); }
    }

    // A lead promises one real offer, not an extra reward or a guaranteed pick.
    // If the desired card comes up naturally, do not modify any of its neighbours.
    internal static bool FulfillCardOffer(Player p, CardCreationOptions options, ref IEnumerable<CardCreationResult> results)
    {
        if (p.GetRelic<MarketLetter>() is not { Kind: GuLead, IsMelted:false } note || !Pilgrimage.Solo(p) ||
            note.Act != p.RunState.CurrentActIndex || p.RunState.CurrentRoom is not CombatRoom { RoomType: RoomType.Monster or RoomType.Elite } ||
            options.Source != CardCreationSource.Encounter || !options.Flags.HasFlag(CardCreationFlags.IsCardReward) ||
            (options.Flags & (CardCreationFlags.NoModifyHooks | CardCreationFlags.NoCardModelModifications)) != 0) return false;
        var target = Searchable(p).FirstOrDefault(c => c.Id.Entry == note.Target);
        if (target == null || !options.GetPossibleCards(p).Any(c => c.Id == target.Id)) return false;
        var list = results as List<CardCreationResult> ?? results.ToList();
        results = list;
        if (!list.Any(r => r.Card.Id == target.Id))
        {
            var owned = MainDaoResonanceSystem.OwnedImmortals(p);
            var slot = list.LastOrDefault(r => r.Card.Rarity == target.Rarity && r.Card is not FangWeiGu &&
                r.Card.Pool is GuZhenRenCardPool && MainDaoResonanceSystem.CanReplace(r) &&
                MainDaoResonanceSystem.CanTakeSlot(target,r.Card.IsUpgraded,owned));
            if (slot == null) return false;
            MainDaoResonanceSystem.ReplaceCard(p,slot,target);
        }
        note.Settle();
        return true;
    }

    internal static async Task OnEntry(MarketLetter note, AbstractRoom room)
    {
        if (note.Kind == 0 || note.IsMelted || !Pilgrimage.Solo(note.Owner)) return;
        var p = note.Owner;
        var run = p.RunState;
        if (AtSameShop(p,note)) return;
        if (note.Kind == Inheritance && AtMarkedPoint(note) && room is EventRoom ev &&
            ev.CanonicalEvent.Id == EncounterPaths.ForRumor(p).Id) { note.Settle(); return; }
        var future = Ahead(run.CurrentMapPoint);
        bool available = note.Kind switch
        {
            Inheritance => future.Any(OpenQuestion),
            GuLead => (room.RoomType is RoomType.Monster or RoomType.Elite ||
                future.Any(c => c.PointType is MapPointType.Monster or MapPointType.Elite)) &&
                Searchable(p).Any(c => c.Id.Entry == note.Target),
            Ingredient => room is CombatRoom || future.Any(Battle),
            _ => false
        };
        if (run.CurrentActIndex != note.Act || !available) await Refund(note);
    }

    internal static async Task OnVictory(MarketLetter note, CombatRoom room)
    {
        var p = note.Owner;
        if (note.Kind == 0 || note.IsMelted || !Pilgrimage.Solo(p) || p.RunState.CurrentActIndex != note.Act) return;
        if (note.Kind == GuLead && room.RoomType == RoomType.Boss) { await Refund(note); return; }
        if (note.Kind != Ingredient || room.RoomType is not (RoomType.Monster or RoomType.Elite or RoomType.Boss)) return;
        var material = Pilgrimage.Missing(p).FirstOrDefault(m => m.Move.Id.Entry == note.Formula &&
            m.Material.Id.Entry == note.Target && m.Material.IsUpgraded == note.Upgraded).Material;
        if (material == null || !await Pilgrimage.Grant(p,material)) { await Refund(note); return; }
        note.Settle();
    }

    private static Task Refund(MarketLetter note)
    {
        var gold = Price(note.Kind);
        note.Settle();
        // A reimbursement is not income (notably for Dragon Fruit).
        if (gold > 0) note.Owner.Gold += gold;
        return Task.CompletedTask;
    }
}
