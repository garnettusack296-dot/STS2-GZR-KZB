using GZR_KZB.Relics;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Runs;

namespace GZR_KZB.Core;

internal static partial class YellowMarket
{
    internal static bool CanBuy(Player p, Goods goods) => AtShop(p) && Volatile.Read(ref For(p).Busy) == 0 &&
        ReadAccount(p) is { } account && ValidOffer(p, goods, account);

    private static bool ValidOffer(Player p, Goods goods, Account account)
    {
        // A slot number and matching price are not a capability. An old popup
        // from another shop, a copied quote and a second click must all fail.
        if (goods.Sold || goods.Price <= 0 || (long)p.Gold + account.Gold < goods.Price ||
            !Stock(p).Any(item => ReferenceEquals(item, goods))) return false;
        if (goods.Card is { } card)
        {
            if (MainDaoResonanceSystem.IsUniqueImmortalGu(card) &&
                RunManager.Instance.MerchantSynchronizer.GetInventoryFor(p).CardEntries
                    .Any(e => e.CreationResult?.Card.Id == card.Id)) return false;
            return Pilgrimage.Pool(p).Any(c => c.Id == card.Id);
        }
        if (goods.Relic is not { } relic) return MarketRumors.CanBuyMap(p);
        if (p.Relics.Any(r => r.Id == relic.Id)) return false;
        if (IsRecipe(relic)) return !account.Spent.Contains(relic.Id.Entry, StringComparer.Ordinal);
        // Don't take the other page's unique item out from under its own buyer.
        return relic.IsAllowedInShops && relic.IsAllowed(p.RunState) &&
            !RunManager.Instance.MerchantSynchronizer.GetInventoryFor(p).RelicEntries.Any(e => e.Model?.Id == relic.Id);
    }

    internal static async Task<bool> Buy(Player p, Goods goods)
    {
        if (!AtShop(p) || !For(p).Begin()) return false;
        try
        {
            if (ReadAccount(p) is not { } before || !ValidOffer(p, goods, before)) return false;
            var shop = WithShop(p, before);
            var entry = shop.Shelf[goods.Slot];
            if (entry.Sold || entry.Price != goods.Price || entry.Card != goods.Card?.Id.Entry ||
                entry.Relic != goods.Relic?.Id.Entry) return false;
            var paid = Math.Min(before.Gold, goods.Price);
            var cash = goods.Price - paid;
            var rows = (Listing[])shop.Shelf.Clone();
            rows[goods.Slot] = entry with { Sold = true };
            var session = For(p);
            var current = session.Shelf;
            var count = goods.Card == null ? 0 : p.Deck.Cards.Count(c => c.Id == goods.Card.Id);
            var relic = goods.Relic?.ToMutable();
            // Reserve both balances and mark the original line sold before any
            // callbacks (including a native relic's own card picker) can run.
            Save(p, shop with { Gold = before.Gold - paid, Shelf = rows });
            session.Shelf = Array.AsReadOnly(current.Select(g => ReferenceEquals(g, goods) ? g with { Sold = true } : g).ToArray());
            bool granted = false;
            try
            {
                if (cash > 0) p.Gold -= cash;
                if (goods.Card is { } card) granted = await Pilgrimage.Grant(p, card);
                else if (relic != null) granted = await RelicCmd.Obtain(relic, p) == relic;
                else granted = await MarketRumors.GrantPaidMap(p);
            }
            catch (Exception ex)
            {
                // RelicCmd installs the model BEFORE running AfterObtained. A
                // failing cosmetic hook must not make the installed item free.
                granted = relic != null ? p.Relics.Contains(relic) : goods.Card != null
                    ? p.Deck.Cards.Count(c => c.Id == goods.Card.Id) > count
                    : p.GetRelic<MarketLetter>()?.Kind == MarketRumors.Inheritance;
                Entry.Logger.Warn($"[YellowMarket] Delivery slot {goods.Slot}, granted={granted}: {ex.Message}");
            }
            if (!granted)
            {
                Save(p, before);
                session.Shelf = current;
                if (cash > 0) p.Gold += cash;
                return false;
            }
            RecordSpending(p, goods.Price);
            return true;
        }
        finally { For(p).End(); }
    }

    internal static int SellPrice(RelicModel relic)
    {
        if (!Ready || relic.IsMelted || relic.IsWax) return 0;
        if (relic is MireJar) return 100;
        if (!IsRecipe(relic) || !Recipes.Value.ContainsKey(relic.Id)) return 0;
        return (IsImmortalRecipe(relic), relic.IsUsedUp) switch
        {
            (true, false) => 60, (true, true) => 25,
            (false, false) => 35, (false, true) => 15
        };
    }

    internal static IReadOnlyList<RelicModel> Sellable(Player p) => AtShop(p) && ReadAccount(p) is { } account
        ? p.Relics.Where(r => SellPrice(r) > 0 && !account.Spent.Contains(r.Id.Entry, StringComparer.Ordinal)).ToArray()
        : [];

    internal static async Task<bool> Sell(Player p, RelicModel relic, bool deposit)
    {
        if (!AtShop(p) || !For(p).Begin()) return false;
        try
        {
            if (!p.Relics.Any(r => ReferenceEquals(r, relic)) || ReadAccount(p) is not { } before ||
                before.Spent.Contains(relic.Id.Entry, StringComparer.Ordinal)) return false;
            var price = SellPrice(relic);
            if (price <= 0) return false;
            // Selling is genuine income (unlike withdrawal). Apply the same
            // native gain rules once, whichever purse the seller selected.
            var run = p.RunState;
            var gain = Hook.ModifyGoldGained(run, null, price, p, out var modifiers);
            if (gain is < 1 or > int.MaxValue || (long)(deposit ? before.Gold : p.Gold) + (int)gain > int.MaxValue) return false;
            var account = WithShop(p, before);
            if (IsRecipe(relic) && relic.IsUsedUp)
                account = account with { Spent = [.. account.Spent, relic.Id.Entry] };
            if (deposit) account = account with { Gold = account.Gold + (int)gain };
            Save(p, account);
            try { await RelicCmd.Remove(relic); }
            catch (Exception ex) { Entry.Logger.Warn($"[YellowMarket] Remove {relic.Id}: {ex.Message}"); }
            if (p.Relics.Contains(relic))
            {
                Save(p, before);
                return false;
            }
            // No crafting callback: keep the finished move, materials and other
            // copies exactly where they were. Never reset IsCrafted on the relic.
            if (!deposit) p.Gold += (int)gain;
            if (run.CurrentMapPointHistoryEntry?.GetEntry(p.NetId) is { } history) history.GoldGained += (int)gain;
            try
            {
                await Hook.AfterModifyingGoldGained(run, null, modifiers, p, gain);
                await Hook.AfterGoldGained(run, p);
            }
            catch (Exception ex) { Entry.Logger.Warn($"[YellowMarket] Sale committed, gain hook failed: {ex.Message}"); }
            return true;
        }
        finally { For(p).End(); }
    }
}
