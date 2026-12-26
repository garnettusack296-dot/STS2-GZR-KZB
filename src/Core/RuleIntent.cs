using GZR_KZB.Powers;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;

namespace GZR_KZB.Core;

// Intent queries have an owner but no AttackCommand. Never change the intent or its Repeats getter.
internal static class RuleIntent
{
    internal static bool CapReady { get; private set; }
    internal static bool SingleReady { get; private set; }

    internal static void Initialize()
    {
        var harmony = new Harmony(Entry.ModId + ".RuleIntent");
        void Patch(Type type, string name, Type result, string handler, bool prefix = false)
        {
            var method = AccessTools.DeclaredMethod(type, name, [typeof(IEnumerable<Creature>), typeof(Creature)]);
            if (method is not { IsStatic: false } || method.ReturnType != result)
                throw new MissingMethodException(type.FullName, name);
            var patch = new HarmonyMethod(typeof(RuleIntent), handler);
            if (prefix) harmony.Patch(method, prefix: patch);
            else harmony.Patch(method, postfix: patch);
        }

        // Each rule is enabled only together with all of its displays, including the hover text.
        try
        {
            Patch(typeof(AttackIntent), nameof(AttackIntent.GetSingleDamage), typeof(int), nameof(CapDamage));
            CapReady = true;
        }
        catch (Exception ex) { Entry.Logger.Warn($"Rule damage limit disabled: {ex.Message}"); }
        try
        {
            Patch(typeof(MultiAttackIntent), nameof(MultiAttackIntent.GetTotalDamage), typeof(int), nameof(Total), prefix: true);
            Patch(typeof(MultiAttackIntent), nameof(MultiAttackIntent.GetIntentLabel), typeof(LocString), nameof(Repeat));
            Patch(typeof(AttackIntent), "GetIntentDescription", typeof(LocString), nameof(Repeat));
            SingleReady = true;
        }
        catch (Exception ex) { Entry.Logger.Warn($"Rule hit limit disabled: {ex.Message}"); }
    }

    private static bool TargetsPlayer(IEnumerable<Creature> targets) => targets.Any(c => c.Side == CombatSide.Player);

    private static bool LimitsHits(Creature owner, IEnumerable<Creature> targets) =>
        SingleReady && owner.IsEnemy && (owner.HasPower<RuleSinglePower>() || owner.HasPower<SnatchedHitPower>()) &&
        TargetsPlayer(targets);

    private static void CapDamage(IEnumerable<Creature> __0, Creature __1, ref int __result)
    {
        if (CapReady && __result > RuleLimitPower.Cap && __1.IsEnemy &&
            __1.GetPower<RuleLimitPower>() is { Amount: > 0 } && TargetsPlayer(__0))
            __result = RuleLimitPower.Cap;
    }

    private static bool Total(MultiAttackIntent __instance, IEnumerable<Creature> __0, Creature __1, ref int __result)
    {
        if (!LimitsHits(__1, __0)) return true;
        // Keep the original evaluation order and read a dynamic repeat count only once, even at zero.
        __result = __instance.GetSingleDamage(__0, __1) * SnatchedHitPower.Remaining(__1, __instance.Repeats);
        return false;
    }

    private static void Repeat(AttackIntent __instance, IEnumerable<Creature> __0, Creature __1, LocString __result)
    {
        // Both native formatters have already evaluated Repeats. Use the value they wrote.
        if (__instance is MultiAttackIntent && LimitsHits(__1, __0) &&
            __result.Variables.TryGetValue("Repeat", out var value) && value is decimal count && count is > 1 and <= int.MaxValue)
            __result.Add("Repeat", SnatchedHitPower.Remaining(__1, (int)count));
    }
}
