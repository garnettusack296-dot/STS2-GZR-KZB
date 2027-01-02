using System.Reflection;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Combat.History.Entries;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using STS2RitsuLib.Networking.ManagedActions;

namespace GZR_KZB.Core;

// Both parents queue the rolled result. Guard the receiver, never roll or submit a second action.
internal static class LoveGuGuard
{
    private sealed record Attempt(AiQingGu Card, Player Owner, ICombatState Combat, PlayerChoiceContext Choice, int Start);
    private static readonly HashSet<AiQingGu> Pending = new(ReferenceEqualityComparer.Instance);
    private static PropertyInfo _owner = null!, _index = null!;

    internal static void Initialize()
    {
        try
        {
            var payload = ParentMod.FindType("Multiplayer.AiQingGuPayload") ?? throw new MissingMemberException("AiQingGuPayload");
            var receiver = AccessTools.DeclaredMethod(typeof(AiQingGu), "ExecuteManagedDrawAsync",
                [typeof(RitsuLibManagedNetActionContext<>).MakeGenericType(payload)]);
            _owner = AccessTools.DeclaredProperty(payload, "OwnerNetId");
            _index = AccessTools.DeclaredProperty(payload, "CardIndex");
            if (receiver?.ReturnType != typeof(Task) || !receiver.IsStatic || _owner?.PropertyType != typeof(ulong) ||
                _index?.PropertyType != typeof(uint)) throw new MissingMemberException("AiQingGu receiver contract changed");
            new Harmony(Entry.ModId + ".LoveGu").Patch(receiver,
                prefix: new HarmonyMethod(AccessTools.DeclaredMethod(typeof(LoveGuGuard), nameof(Before)).MakeGenericMethod(payload)),
                postfix: new HarmonyMethod(typeof(LoveGuGuard), nameof(After)));
        }
        catch (Exception ex) { Entry.Logger.Warn($"Love Gu: keeping workshop resolution: {ex.Message}"); }
    }

    private static bool InHand(AiQingGu card, Player owner) => !CombatManager.Instance.IsOverOrEnding &&
        owner.Creature.IsAlive && owner.PlayerCombatState is { } state && card.Pile == state.Hand &&
        card.Owner == owner && card.CombatState != null && card.CombatState == owner.Creature.CombatState;

    private static bool Before<T>(RitsuLibManagedNetActionContext<T> __0, ref Task __result, out Attempt? __state)
    {
        __state = null;
        var owner = __0.Player;
        if (owner != __0.Action.Player || owner.NetId != (ulong)_owner.GetValue(__0.Message)! ||
            !NetCombatCardDb.Instance.TryGetCard((uint)_index.GetValue(__0.Message)!, out var model) || model is not AiQingGu card ||
            !InHand(card, owner) || !Pending.Add(card))
        {
            __result = Task.CompletedTask;
            return false;
        }
        __state = new(card, owner, card.CombatState!, __0.PlayerChoiceContext, CombatManager.Instance.History.Entries.Count());
        return true;
    }

    private static void After(Attempt? __state, bool __runOriginal, ref Task __result)
    {
        if (__state == null) return;
        if (__runOriginal) __result = Finish(__result, __state);
        else Pending.Remove(__state.Card);
    }

    private static async Task Finish(Task original, Attempt attempt)
    {
        try { await original; }
        finally
        {
            // Only repair an unrecorded, still-in-hand result. A real Exhaust can trigger
            // an immediate return to hand; neither that nor cancellation warrants a retry.
            try
            {
                if (!original.IsCanceled && InHand(attempt.Card, attempt.Owner) && attempt.Card.CombatState == attempt.Combat &&
                    !CombatManager.Instance.History.Entries.Skip(attempt.Start).OfType<CardExhaustedEntry>().Any(e => e.Card == attempt.Card))
                    await CardCmd.Exhaust(attempt.Choice, attempt.Card);
            }
            catch (Exception ex) when (original.IsFaulted) { Entry.Logger.Warn($"Love Gu cleanup failed: {ex}"); }
            finally { Pending.Remove(attempt.Card); }
        }
    }
}
