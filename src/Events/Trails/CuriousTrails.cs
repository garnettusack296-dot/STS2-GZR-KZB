using GZR_KZB.Core;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rooms;

namespace GZR_KZB.Events;

public sealed class GzrKzbEventWealthGu() : TrailEvent(29)
{
    protected override IEnumerable<EventOption> Offers(Player p)
    {
        var bargain = Draw(p, "reed", Mortal(p));
        var premium = Draw(p, "jade", Immortal(p));
        bool empty = Stream(p, "reed-bag").NextInt(4) == 0;
        bool fake = Stream(p, "jade-box").NextInt(3) == 0;
        yield return Choice("BAG", player => empty ? Task.FromResult(true) : Pilgrimage.Grant(player, bargain!),
            _ => bargain != null, gold: 12, page: empty ? "EMPTY" : "BAG");
        yield return Choice("JADE", player => fake ? Task.FromResult(true) : Pilgrimage.Grant(player, premium!),
            _ => premium != null, gold: 52, page: fake ? "EMPTY" : "JADE");
    }
}

public sealed class GzrKzbEventTimeBranch() : TrailEvent(30)
{
    // A map point may have several rooms. Only past normal fights, and only
    // *unpicked* cards from the owner's log. Never replay an effect or grant a
    // card merely because it was removed from the deck. Ignore enchantments.
    internal static IEnumerable<CardModel> Missed(Player p)
    {
        var pool = Pilgrimage.Pool(p).ToDictionary(c => c.Id);
        var seen = new HashSet<ModelId>();
        var run = p.RunState;
        foreach (var point in run.MapPointHistory.SelectMany(act => act).Reverse())
        {
            if (point == run.CurrentMapPointHistoryEntry || !point.HasRoomOfType(RoomType.Monster)) continue;
            var owner = point.PlayerStats.FirstOrDefault(s => s.PlayerId == p.NetId);
            if (owner == null) continue;
            foreach (var choice in owner.CardChoices)
            {
                if (choice.wasPicked || choice.Card?.Id is not { } id || !pool.TryGetValue(id, out var model) ||
                    !seen.Add(id)) continue;
                yield return model;
            }
        }
    }

    protected override IEnumerable<EventOption> Offers(Player p)
    {
        var choices = Missed(p).Take(6).ToArray();
        bool Shard(Player player) => TrailPacts.Has(player, TrailPacts.RealmShard);
        async Task<bool> Retrieve(Player player, bool shard)
        {
            var card = await Pilgrimage.Pick(new BlockingPlayerChoiceContext(), player, choices, "GZR_KZB_INHERITANCE");
            if (card == null || (shard ? !Shard(player) : player.Creature.CurrentHp <= 6) ||
                !Missed(player).Take(6).Any(c => c.Id == card.Id) || !await Pilgrimage.Grant(player, card)) return false;
            if (shard) TrailPacts.Clear(player, TrailPacts.RealmShard);
            return true;
        }
        yield return Choice("DIVE", player => Retrieve(player, false), _ => choices.Length != 0, hp: 6);
        if (Shard(p)) yield return Choice("BRIDGE", player => Retrieve(player, true),
            player => choices.Length != 0 && Shard(player));
        yield return Coins("PAN", 26);
    }
}

public sealed class GzrKzbEventHairyContest() : TrailEvent(31)
{
    protected override IEnumerable<EventOption> Offers(Player p)
    {
        bool CanEnter(Player player) => player.Deck.Cards.Any(RefinementEvent.CanTemper);
        bool win = Stream(p, "kiln").NextInt(3) != 0;
        yield return Choice("ENTER", async player =>
        {
            if (await Submit(player, RefinementEvent.CanTemper) is not { } gu) return false;
            if (win) return Upgrade(gu);
            await PlayerCmd.GainGold(18, player);
            return true;
        }, CanEnter, page: win ? "ENTER" : "SOOT");
        if (TrailPacts.Has(p, TrailPacts.LangYaAlly))
        {
            yield return Choice("ALLY", async player =>
            {
                if (await Submit(player, RefinementEvent.CanTemper) is not { } gu ||
                    !TrailPacts.Has(player, TrailPacts.LangYaAlly) || !Upgrade(gu)) return false;
                TrailPacts.Clear(player, TrailPacts.LangYaAlly);
                return true;
            }, player => CanEnter(player) && TrailPacts.Has(player, TrailPacts.LangYaAlly));
        }
        var gift = ModelDb.Card<Cards.RongCaiGu>();
        yield return Choice("GIFT", player => Pilgrimage.Grant(player, gift),
            player => Mortal(player).Any(c => c.Id == gift.Id), tips: [HoverTipFactory.FromCard(gift, false)]);
    }
}

public sealed class GzrKzbEventGreatLove() : TrailEvent(32)
{
    private static bool Tradeable(RelicModel r) => r.Rarity == RelicRarity.Common && r.IsTradable &&
        !r.IsMelted && !r.IsUsedUp;

    protected override IEnumerable<EventOption> Offers(Player p)
    {
        var price = Draw(p, "pledge", p.Relics.Where(Tradeable).OrderBy(r => r.Id.Entry, StringComparer.Ordinal));
        var goods = Mortal(p).Where(c => c.Rarity == CardRarity.Common).ToList();
        var left = Draw(p, "left", goods);
        var right = Draw(p, "right", goods.Where(c => c.Id != left?.Id));
        if (price != null && left != null && right != null)
        {
            var swap = Choice("SWAP", async player =>
            {
                // A refused first delivery does not take the relic. If the
                // second is refused, settle that parcel in cash as advertised.
                if (!await Pilgrimage.Grant(player, left)) return false;
                await RelicCmd.Remove(price);
                if (!await Pilgrimage.Grant(player, right)) await PlayerCmd.GainGold(20, player);
                return true;
            }, player => player.Relics.Contains(price) && Tradeable(price),
                tips: HoverTipFactory.FromRelic(price).ToArray());
            swap.Description.Add("Name", price.Title.GetFormattedText());
            yield return swap;
        }
        yield return Coins("SCRIBE", 23);
    }
}
