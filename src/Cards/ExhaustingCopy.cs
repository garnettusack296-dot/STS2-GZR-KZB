using System.Runtime.CompilerServices;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;

namespace GZR_KZB.Cards;

// The game normally removes Powers from combat before checking the Exhaust keyword.
// Mark only copies made by our two Time Path effects, never the original or a replay.
internal static class ExhaustingCopy
{
    private static readonly ConditionalWeakTable<CardModel, object> PowerCopies = new();

    internal static CardModel Create(CardModel source)
    {
        var copy = source.CreateClone();
        copy.EnergyCost.SetThisTurnOrUntilPlayed(0);
        copy.AddKeyword(CardKeyword.Exhaust);
        if (copy.Type == CardType.Power) PowerCopies.Add(copy, new object());
        return copy;
    }

    internal static void Initialize()
    {
        var method = AccessTools.DeclaredMethod(typeof(CardModel), "GetResultLocationForCardPlay", Type.EmptyTypes);
        if (method?.ReturnType != typeof(CardLocation))
        {
            Core.Entry.Logger.Warn("Power copy exhaust hook unavailable; keeping the game's card destinations.");
            return;
        }
        new Harmony(Core.Entry.ModId + ".ExhaustingCopy").Patch(method,
            postfix: new HarmonyMethod(typeof(ExhaustingCopy), nameof(AfterDestination)));
    }

    // Set the default destination before the game's relics and powers modify it.
    private static void AfterDestination(CardModel __instance, ref CardLocation __result)
    {
        if (__result.pileType == PileType.None && !__instance.IsDupe &&
            PowerCopies.TryGetValue(__instance, out _) && __instance.Keywords.Contains(CardKeyword.Exhaust))
            __result.pileType = PileType.Exhaust;
    }
}
