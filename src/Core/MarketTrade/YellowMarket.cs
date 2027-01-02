using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using STS2RitsuLib;

namespace GZR_KZB.Core;

internal static partial class YellowMarket
{
    // Only plain values cross a save boundary. Neither the displayed models nor a
    // room instance, callback or transaction lock may survive a reload/restart.
    private sealed record Listing(int Slot, string? Card, string? Relic, int Price, bool Sold);
    private sealed record Account
    {
        public int Gold { get; init; }
        public string[] Spent { get; init; } = [];
        public string Shop { get; init; } = "";
        public Listing[] Shelf { get; init; } = [];
    }

    private sealed class Session
    {
        internal int Busy;
        internal string Shop = "";
        internal IReadOnlyList<Goods> Shelf = [];
        internal (Account Account, int Amount)? Refund;
        internal bool Begin() => Interlocked.CompareExchange(ref Busy, 1, 0) == 0;
        internal void End() => Volatile.Write(ref Busy, 0);
    }

    private delegate bool Read(RunState run, ulong netId, out Account value);
    private sealed record Slot(Read TryGet, Action<RunState, ulong, Account> Set);
    private static Slot? _slot;
    private static readonly ConditionalWeakTable<Player, Session> Sessions = new();
    private static Session For(Player p) => Sessions.GetValue(p, static _ => new Session());
    internal static bool Ready => _slot != null;

    internal static void Initialize()
    {
        if (Ready) return;
        try
        {
            // Like OpeningDraftSave, keep the newer RitsuLib types out of signatures.
            // An older runtime must never accept money into an unsavable account.
            var store = typeof(RitsuLibFramework).GetMethod("GetRunSavedDataStore", [typeof(string)])?
                .Invoke(null, [Entry.ModId]);
            var slot = store?.GetType().GetMethod("RegisterPerPlayer")?.MakeGenericMethod(typeof(Account))
                .Invoke(store, ["yellow_market", null, null]) ?? throw new MissingMethodException("RegisterPerPlayer");
            var type = slot.GetType();
            var adapter = new Slot(type.GetMethod("TryGet")!.CreateDelegate<Read>(slot),
                type.GetMethod("Set")!.CreateDelegate<Action<RunState, ulong, Account>>(slot));
            var drops = ParentMod.FindType("Systems.ShaZhaoRecipeDropSystem");
            const BindingFlags flags = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
            AllRecipes = drops?.GetMethod("GetAllRecipes", flags, Type.EmptyTypes)?
                .CreateDelegate<Func<IReadOnlyList<RelicModel>>>() ?? throw new MissingMethodException("GetAllRecipes");
            Excluded = ParentMod.FindType("Patches.ShaZhaoRewardPoolPatch")?
                .GetMethod("IsExcludedFromOrdinaryPools", flags, [typeof(CardModel)])?
                .CreateDelegate<Func<CardModel, bool>>() ?? throw new MissingMethodException("IsExcludedFromOrdinaryPools");
            var unowned = drops!.GetMethod("GetUnownedRecipes", flags, [typeof(Player)])
                ?? throw new MissingMethodException("GetUnownedRecipes");
            // Remove used scrolls before the existing resonance postfix chooses a subset.
            new Harmony(Entry.ModId + ".YellowMarket").Patch(unowned,
                postfix: new HarmonyMethod(typeof(YellowMarket), nameof(FilterSpent)) { priority = Priority.First });
            _slot = adapter;
        }
        catch (Exception ex) { Entry.Logger.Warn($"[YellowMarket] Trading disabled: {ex.GetBaseException().Message}"); }
    }

    private static bool InRun(Player p) => Ready && Pilgrimage.Solo(p) && p.Creature.IsAlive &&
        p.RunState.CurrentActIndex is >= 0 and < 3 && ReferenceEquals(p.RunState.Players[0], p) &&
        ReferenceEquals(RunManager.Instance.DebugOnlyGetState(), p.RunState);
    private static bool AtShop(Player p) => InRun(p) && p.RunState.CurrentRoom is MerchantRoom;

    private static Account? ReadAccount(Player p)
    {
        if (_slot == null || p.RunState is not RunState run) return null;
        try
        {
            if (!_slot.TryGet(run, p.NetId, out var account)) return new Account();
            if (account is { Gold: >= 0, Spent: not null, Shelf: not null, Shop: not null }) return account;
        }
        catch (Exception ex) { Entry.Logger.Warn($"[YellowMarket] Read failed: {ex.Message}"); }
        return null; // Never overwrite an unreadable balance with zero.
    }

    private static void Save(Player p, Account account) => _slot!.Set((RunState)p.RunState, p.NetId, account);

    internal static int Balance(Player p) => InRun(p) ? ReadAccount(p)?.Gold ?? 0 : 0;

    internal static bool IsSpent(Player p, RelicModel relic) =>
        ReadAccount(p)?.Spent.Contains(relic.Id.Entry, StringComparer.Ordinal) == true;

    private static void FilterSpent(Player player, List<RelicModel> __result)
    {
        if (player.RunState.Players.Count == 1 && ReadAccount(player)?.Spent is { Length: > 0 } spent)
            __result.RemoveAll(r => spent.Contains(r.Id.Entry, StringComparer.Ordinal));
    }

    // A transfer is neither a gain nor a loss. Gold's setter updates the native
    // HUD without running Dragon Fruit, a gold multiplier or a purchase hook.
    internal static Task<bool> Transfer(Player p, int amount, bool deposit) =>
        Task.FromResult(MoveGold(p, amount, deposit));

    private static bool MoveGold(Player p, int amount, bool deposit)
    {
        if (!AtShop(p) || amount <= 0 || !For(p).Begin()) return false;
        try
        {
            if (ReadAccount(p) is not { } account) return false;
            var delta = deposit ? amount : -amount;
            long balance = (long)account.Gold + delta, cash = (long)p.Gold - delta;
            if (balance is < 0 or > int.MaxValue || cash is < 0 or > int.MaxValue) return false;
            Save(p, WithShop(p, account) with { Gold = (int)balance });
            p.Gold = (int)cash;
            return true;
        }
        finally { For(p).End(); }
    }

    // A remote event pays from deposits only. Only its most recent successful
    // debit can be undone, once, before any subsequent account change or reload.
    internal static bool SpendRemote(Player p, int amount)
    {
        if (!InRun(p) || amount <= 0 || !For(p).Begin()) return false;
        try
        {
            if (ReadAccount(p) is not { } account || amount > account.Gold) return false;
            var next = account with { Gold = account.Gold - amount };
            Save(p, next);
            For(p).Refund = (next, amount);
            RecordSpending(p, amount);
            return true;
        }
        finally { For(p).End(); }
    }

    internal static void RestoreRemote(Player p, int amount)
    {
        if (!Ready || amount <= 0 || !For(p).Begin()) return;
        try
        {
            if (For(p).Refund is not { } receipt || receipt.Amount != amount ||
                !ReferenceEquals(ReadAccount(p), receipt.Account)) return;
            Save(p, receipt.Account with { Gold = receipt.Account.Gold + amount });
            For(p).Refund = null;
            RecordSpending(p, -amount);
        }
        finally { For(p).End(); }
    }

    private static void RecordSpending(Player p, int amount)
    {
        if (p.RunState.CurrentMapPointHistoryEntry?.GetEntry(p.NetId) is { } entry) entry.GoldSpent += amount;
    }
}
