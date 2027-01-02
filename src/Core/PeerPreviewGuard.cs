using System.Reflection.Emit;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Models;

namespace GZR_KZB.Core;

// A client is free to ask for a forecast any number of times. Only the
// engine's committed modifier list may spend a once-per-turn effect.
internal static class PeerPreviewGuard
{
    internal static void Initialize()
    {
        InstallShield();
        var h = new Harmony(Entry.ModId + ".FirstPlay");
        try
        {
            var type = typeof(GuoDeQuPower);
            var modify = AccessTools.DeclaredMethod(type, nameof(PowerModel.ModifyCardPlayCount));
            var used = AccessTools.DeclaredField(type, "_triggeredThisTurn");
            var blocked = AccessTools.DeclaredField(type, "_nullifiedCard");
            if (modify?.ReturnType != typeof(int) || used?.FieldType != typeof(bool) || blocked?.FieldType != typeof(CardModel)) return;
            var code = PatchProcessor.GetOriginalInstructions(modify);
            if (!code.Any(i => i.opcode == OpCodes.Stfld && Equals(i.operand, used)) ||
                !code.Any(i => i.opcode == OpCodes.Stfld && Equals(i.operand, blocked))) return;
            h.Patch(modify, postfix: new HarmonyMethod(typeof(PeerPreviewGuard), nameof(DeferFirstPlay)));
            h.Patch(AccessTools.DeclaredMethod(type, nameof(PowerModel.AfterModifyingCardPlayCount)),
                prefix: new HarmonyMethod(typeof(PeerPreviewGuard), nameof(CommitFirstPlay)));
        }
        catch (Exception ex)
        {
            h.UnpatchAll(h.Id);
            Entry.Logger.Warn($"First-play preview guard unavailable: {ex.Message}");
        }
    }

    // Preserve the parent's eligibility and count calculation. The two fields
    // are only set together when that calculation nullifies this exact card.
    private static void DeferFirstPlay(CardModel __0, int __result, ref bool ____triggeredThisTurn, ref CardModel? ____nullifiedCard)
    {
        if (__result != 0 || ____nullifiedCard != __0) return;
        ____triggeredThisTurn = false;
        ____nullifiedCard = null;
    }

    private static void CommitFirstPlay(CardModel __0, ref bool ____triggeredThisTurn, ref CardModel? ____nullifiedCard)
    {
        ____triggeredThisTurn = true;
        ____nullifiedCard = __0;
    }

    private static void InstallShield()
    {
        var h = new Harmony(Entry.ModId + ".ShieldCharge");
        try
        {
            var type = typeof(Parent.Relics.FeiGuDunGu);
            var query = AccessTools.DeclaredMethod(type, nameof(RelicModel.ModifyHpLostAfterOstyLate));
            var setter = AccessTools.DeclaredPropertySetter(type, nameof(Parent.Relics.FeiGuDunGu.Counter));
            var commit = nameof(RelicModel.AfterModifyingHpLostAfterOsty);
            // Kai already consumes in the final callback. Also leave updated
            // originals alone once the calculation no longer writes Counter.
            if (AccessTools.DeclaredMethod(type, commit) != null || query == null || setter == null ||
                !PatchProcessor.GetOriginalInstructions(query).Any(i => Equals(i.operand, setter)))
                return;
            h.Patch(query, prefix: new HarmonyMethod(typeof(PeerPreviewGuard), nameof(QuoteShield)));
            h.Patch(AccessTools.DeclaredMethod(typeof(Hook), commit),
                prefix: new HarmonyMethod(typeof(PeerPreviewGuard), nameof(CommitShield)));
        }
        catch (Exception ex)
        {
            h.UnpatchAll(h.Id);
            Entry.Logger.Warn($"Shield preview guard unavailable: {ex.Message}");
        }
    }

    // CreatureCmd calculates twice with None, even on a real hit. Only use
    // the relic's non-spending branch; don't change timing for any other model.
    private static void QuoteShield(ref DamagePreviewTiming __5)
    {
        if (__5 == DamagePreviewTiming.None) __5 = DamagePreviewTiming.Immediate;
    }

    private static void CommitShield(IEnumerable<AbstractModel> __2)
    {
        foreach (var model in __2)
        {
            if (model is not Parent.Relics.FeiGuDunGu { Counter: > 0 } shield) continue;
            shield.Counter--;
            shield.Flash();
        }
    }
}
