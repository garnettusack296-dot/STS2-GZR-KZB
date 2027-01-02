using GZR_KZB.Core;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;

namespace GZR_KZB.Events;

public sealed class GzrKzbEventBroker() : TrailEvent(21)
{
    protected override IEnumerable<EventOption> Offers(Player p) =>
    [
        Choice("TRACK", player => MarketRumors.AskOutside(player, MarketRumors.GuLead),
            player => MarketRumors.CanAskOutside(player, MarketRumors.GuLead)),
        Choice("SUPPLY", player => MarketRumors.AskOutside(player, MarketRumors.Ingredient),
            player => MarketRumors.CanAskOutside(player, MarketRumors.Ingredient)),
        Coins("TELL", 18)
    ];
}

public sealed class GzrKzbEventLastWish() : TrailEvent(22)
{
    protected override IEnumerable<EventOption> Offers(Player p) =>
    [
        Choice("DELIVER", player => TrailPacts.Set(player, TrailPacts.LastWish),
            player => !TrailPacts.Has(player, TrailPacts.LastWish)),
        Choice("TAKE", async player =>
        {
            // Pull only after committing. Looking in the bag would consume a
            // chest reward even when the player chose to deliver the letter.
            var relic = RelicFactory.PullNextRelicFromFront(player, RelicRarity.Common);
            return await RelicCmd.Obtain(relic.ToMutable(), player) != null;
        })
    ];
}

public sealed class GzrKzbEventFlashSale() : TrailEvent(23)
{
    internal IEnumerable<(CardModel Card, int Price)> Lots(Player p)
    {
        var rng = Stream(p, "lots");
        // Stock is drawn before looking at the buyer. A unique Gu already
        // owned is shown locked, never replaced by a better match.
        var stock = YellowMarket.Catalogue(p).ToList();
        for (int i = 0; i < 3 && stock.Count != 0; ++i)
        {
            int index = rng.NextInt(stock.Count);
            var card = stock[index];
            stock.RemoveAt(index);
            yield return (card, card is GuZhenRenCardTemplate { Rank: >= 6 } ? 65 : 25);
        }
    }

    protected override IEnumerable<EventOption> Offers(Player p)
    {
        int index = 0;
        foreach (var (card, price) in Lots(p))
        {
            var buy = Choice("BUY" + ++index, async player =>
            {
                if (!YellowMarket.SpendRemote(player, price)) return false;
                bool accepted = false;
                try { return accepted = await Pilgrimage.Grant(player, card); }
                finally { if (!accepted) YellowMarket.RestoreRemote(player, price); }
            }, player => YellowMarket.Balance(player) >= price && Pilgrimage.Pool(player).Any(c => c.Id == card.Id),
                page: "SOLD", tips: [HoverTipFactory.FromCard(card, false)]);
            buy.Description.Add("Gu", card.Title);
            buy.Description.Add("Price", price);
            buy.Description.Add("Funds", YellowMarket.Balance(p));
            yield return buy;
        }
        yield return Coins("SALVAGE", 16);
    }
}

public sealed class GzrKzbEventTornRecipe() : TrailEvent(24)
{
    protected override IEnumerable<EventOption> Offers(Player p)
    {
        yield return Coins("SELL", 46);
        if (Draw(p, "scribe", Recipes(p)) is { } recipe)
        {
            var copy = Choice("MEND", player => Receive(player, recipe),
                player => Recipes(player).Any(r => r.Id == recipe.Id), gold: 42,
                tips: HoverTipFactory.FromRelic(recipe).ToArray());
            copy.Description.Add("Name", recipe.Title.GetFormattedText());
            yield return copy;
        }
        yield return Choice("KEEP", player => TrailPacts.Set(player, TrailPacts.TornRecipe),
            player => !TrailPacts.Has(player, TrailPacts.TornRecipe));
    }
}
