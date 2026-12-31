using MegaCrit.Sts2.Core.Runs;
using STS2RitsuLib;

namespace GZR_KZB.Core;

// Only persist eligibility, not a preferred path, rolled choices or a second copy
// of the player's deck. RitsuLib carries it in solo saves, host saves and join snapshots.
internal static class OpeningDraftSave
{
    private sealed class Ticket
    {
        public bool Pending { get; set; }
    }

    private delegate bool Read(RunState run, ulong netId, out Ticket ticket);
    private sealed record Slot(Read TryGet, Action<RunState, ulong, Ticket> Write, Func<RunState, ulong, bool> Remove);
    private static Slot? _slot;

    internal static void Initialize()
    {
        // Some supported RitsuLib builds predate RunData. Keep those types out
        // of our assembly's signatures and resolve the optional API only once.
        try
        {
            var store = typeof(RitsuLibFramework).GetMethod("GetRunSavedDataStore", [typeof(string)])?
                .Invoke(null, [Entry.ModId]);
            var slot = store?.GetType().GetMethod("RegisterPerPlayer")?.MakeGenericMethod(typeof(Ticket))
                .Invoke(store, ["opening_draft", null, null]);
            if (slot == null) throw new MissingMethodException("RegisterPerPlayer");
            var type = slot.GetType();
            _slot = new Slot(type.GetMethod("TryGet")!.CreateDelegate<Read>(slot),
                type.GetMethod("Set")!.CreateDelegate<Action<RunState, ulong, Ticket>>(slot),
                type.GetMethod("Remove")!.CreateDelegate<Func<RunState, ulong, bool>>(slot));
        }
        catch (Exception ex)
        {
            Entry.Logger.Warn($"[Opening] No per-player save support; only fresh drafts available: {ex.Message}");
        }
    }

    internal static bool Pending(RunState run, ulong netId)
    {
        try { return _slot != null && _slot.TryGet(run, netId, out var ticket) && ticket is { Pending: true }; }
        catch (Exception ex)
        {
            Entry.Logger.Warn($"[Opening] Ignored unreadable draft: {ex.Message}");
            return false;
        }
    }

    internal static void Set(RunState run, ulong netId, bool pending)
    {
        if (_slot == null) return;
        try
        {
            if (pending) _slot.Write(run, netId, new Ticket { Pending = true });
            else _slot.Remove(run, netId);
        }
        catch (Exception ex) { Entry.Logger.Warn($"[Opening] Could not update draft marker: {ex.Message}"); }
    }
}
