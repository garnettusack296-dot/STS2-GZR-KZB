using GZR_KZB.Assets;
using GZR_KZB.Core;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Commands.Builders;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models.Powers;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Content;

namespace GZR_KZB.Powers;

[RegisterPower]
public sealed class AftertastePower : ModPowerTemplate
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;
    public override PowerAssetProfile AssetProfile => new(
        ModAssetPaths.PowerIcon(nameof(AftertastePower)), ModAssetPaths.PowerIcon("AftertastePower_p"));

    // Vigor tracks a whole AttackCommand, not individual targets or hits. Its
    // AfterAttack owns the debit. Wait until it has actually removed the spent
    // power before applying a fresh one, regardless of the two powers' order.
    internal static void Initialize()
    {
        var after = AccessTools.DeclaredMethod(typeof(VigorPower), nameof(VigorPower.AfterAttack),
            [typeof(PlayerChoiceContext), typeof(AttackCommand)]);
        if (after?.ReturnType != typeof(Task))
        {
            Entry.Logger.Warn("Vigor hook changed; leaving the original Vigor behavior intact.");
            return;
        }
        new Harmony(Entry.ModId + ".Aftertaste").Patch(after,
            prefix: new HarmonyMethod(typeof(AftertastePower), nameof(Measure)),
            postfix: new HarmonyMethod(typeof(AftertastePower), nameof(Recover)));
    }

    private static void Measure(VigorPower __instance, AttackCommand __1, out int __state)
    {
        __state = __1.Attacker == __instance.Owner && __instance.Owner.HasPower<AftertastePower>()
            ? __instance.Amount : 0;
    }

    private static void Recover(VigorPower __instance, PlayerChoiceContext __0, int __state, ref Task __result)
    {
        if (__state >= 2) __result = RecoverAfterSpend(__result, __instance, __0, __state);
    }

    private static async Task RecoverAfterSpend(Task spend, VigorPower vigor, PlayerChoiceContext context, int before)
    {
        var owner = vigor.Owner;
        var combat = owner.CombatState;
        await spend;
        var refund = (before - Math.Max(0, vigor.Amount)) / 2;
        if (refund <= 0 || combat == null || owner.CombatState != combat || !owner.IsAlive ||
            CombatManager.Instance.IsOverOrEnding || owner.GetPower<AftertastePower>() is not { } power) return;
        power.Flash();
        await PowerCmd.Apply<VigorPower>(context, owner, refund, owner, null);
    }
}
