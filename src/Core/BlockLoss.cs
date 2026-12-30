using GZR_KZB.Powers;
using HarmonyLib;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;

namespace GZR_KZB.Core;

// Damage and the start-of-turn clear have native async hooks. LoseBlock has one only
// when Block reaches zero. Chain the same drain after the command, including partial loss.
internal static class BlockLoss
{
    internal static void Install() => new Harmony(Entry.ModId + ".BlockLoss").Patch(
        AccessTools.DeclaredMethod(typeof(CreatureCmd), nameof(CreatureCmd.LoseBlock),
            [typeof(PlayerChoiceContext), typeof(Creature), typeof(decimal), typeof(Creature)]),
        postfix: new HarmonyMethod(typeof(BlockLoss), nameof(AfterLoseBlock)));

    private static void AfterLoseBlock(PlayerChoiceContext choiceContext, Creature target, ref Task __result)
    {
        if (target.IsPlayer && target.GetPower<ShanBengDiLiePower>() is { } power)
            __result = Finish(__result, power, choiceContext);
    }

    private static async Task Finish(Task original, ShanBengDiLiePower power, PlayerChoiceContext context)
    {
        await original;
        await power.ResolveLosses(context);
    }
}
