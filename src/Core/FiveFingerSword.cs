#if !MY_GUZHENREN
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Cards;

namespace GZR_KZB.Core;

// Only the original workshop card. Kai has a different, intentional return-to-hand rule.
internal static class FiveFingerSword
{
    internal static bool Active { get; private set; }

    internal static void Initialize()
    {
        var method = AccessTools.DeclaredMethod(typeof(Gu.WuZhiQuanXinJian), "GetResultLocationForCardPlay", Type.EmptyTypes);
        if (method?.ReturnType != typeof(CardLocation))
        {
            Entry.Logger.Warn("Five-Finger Sword: missing destination override, keeping the original rule.");
            return;
        }
        new Harmony(Entry.ModId + ".FiveFingerSword").Patch(method,
            postfix: new HarmonyMethod(typeof(FiveFingerSword), nameof(ReturnToDraw)));
        Active = true;
    }

    // The card itself decides last-use Exhaust before OnPlay decrements the counter.
    // Keep that decision and all other non-discard destinations intact.
    private static void ReturnToDraw(ref CardLocation __result)
    {
        if (__result.pileType != PileType.Discard) return;
        __result.pileType = PileType.Draw;
        __result.position = CardPilePosition.Random;
    }
}
#endif
