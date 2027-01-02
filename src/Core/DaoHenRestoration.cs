using System.Runtime.CompilerServices;
using HarmonyLib;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;

namespace GZR_KZB.Core;

// The parent uses one counter per path for both direct grants and transformed marks.
// Only the latter have a return trip. Key by the actual power, not by player or path:
// removing a power and gaining a fresh one must discard the old conversion history.
internal static class DaoHenRestoration
{
    private sealed class ConvertedLayers { public int Amount; }
    private static readonly ConditionalWeakTable<AbstractDaoHenPower, ConvertedLayers> Converted = new();

    internal static void Initialize()
    {
        var transform = AccessTools.DeclaredMethod(typeof(BianHuaDaoDaoHenPower), nameof(PowerModel.AfterCardPlayed));
        var unity = AccessTools.DeclaredMethod(typeof(WanWuDaTongBianPower), "ApplyConvertedDaoHen");
        var reset = AccessTools.DeclaredMethod(typeof(AbstractDaoHenPower), "ResetToBianHua",
            [typeof(PlayerChoiceContext), typeof(Player)]);
        if (transform?.ReturnType != typeof(Task) || unity?.ReturnType != typeof(Task) || reset?.ReturnType != typeof(Task))
        {
            Entry.Logger.Warn("DaoHen restoration hooks changed; keeping the parent mod's conversion rules.");
            return;
        }

        var harmony = new Harmony(Entry.ModId + ".DaoHenRestoration");
        foreach (var method in new[] { transform, unity })
            harmony.Patch(method, prefix: new HarmonyMethod(typeof(DaoHenRestoration), nameof(BeginConversion)),
                postfix: new HarmonyMethod(typeof(DaoHenRestoration), nameof(EndConversion)));
        harmony.Patch(reset, prefix: new HarmonyMethod(typeof(DaoHenRestoration), nameof(BeforeReset)));
    }

    // Observe only the first actual grant inside the parent's conversion, not the
    // whole card play. A single card can grant direct marks AND trigger a conversion.
    private sealed class Conversion : IDisposable
    {
        private readonly Creature _owner;

        public Conversion(Creature owner)
        {
            _owner = owner;
            owner.PowerIncreased += OnIncrease;
        }

        private void OnIncrease(PowerModel power, int amount, bool silent)
        {
            if (power is not AbstractDaoHenPower mark || amount <= 0) return;
            Dispose();
            var layers = Converted.GetOrCreateValue(mark);
            layers.Amount = Math.Min(mark.Amount, layers.Amount + amount);
            _owner.Player?.GetRelic<Relics.RecklessTotem>()?.Observe(mark);
        }

        public void Dispose() => _owner.PowerIncreased -= OnIncrease;
    }

    private static void BeginConversion(PowerModel __instance, out Conversion __state) =>
        __state = new Conversion(__instance.Owner);

    private static void EndConversion(Conversion __state, ref Task __result) =>
        __result = FinishAsync(__result, __state);

    private static async Task FinishAsync(Task original, Conversion conversion)
    {
        using (conversion) await original;
    }

    // Explicit changes on the extension's sword and wisdom cards bypass AfterCardPlayed.
    internal static async Task ConvertAll<T>(PlayerChoiceContext context, CardModel source) where T : AbstractDaoHenPower
    {
        var owner = source.Owner.Creature;
        if (owner.GetPower<BianHuaDaoDaoHenPower>() is not { Amount: > 0 } change) return;
        var amount = change.Amount;
        await PowerCmd.Remove(change);
        using (new Conversion(owner))
            await PowerCmd.Apply<T>(context, owner, amount, owner, source);
        await ZhuanYiPower.TriggerConversion(owner, owner, source);
    }

    // Patch the shared reset, not AfterPlayerTurnStart: keep each parent's wisdom effect.
    private static bool BeforeReset(AbstractDaoHenPower __instance, PlayerChoiceContext __0, Player __1, ref Task __result)
    {
#if MY_GUZHENREN
        // These powers are always temporary, including grants outside our conversion hooks.
        if (__instance is LinShiZhiDaoDaoHenPower or LinShiLiDaoDaoHenPower) return true;
#endif
        if (__instance.Owner != __1.Creature || __instance.Amount <= 0) return true;
        if (!Converted.TryGetValue(__instance, out var layers))
        {
            __result = Task.CompletedTask;
            return false;
        }
        Converted.Remove(__instance);
        if (layers.Amount >= __instance.Amount) return true; // pure conversion: keep native cleanup + triggers
        __result = SplitAsync(__0, __instance, layers.Amount);
        return false;
    }

    private static async Task SplitAsync(PlayerChoiceContext context, AbstractDaoHenPower mark, int amount)
    {
        var owner = mark.Owner;
        await PowerCmd.ModifyAmount(context, mark, -amount, owner, null);
        await ReduceBonus(context, mark, amount);
        await PowerCmd.Apply<BianHuaDaoDaoHenPower>(context, owner, amount, owner, null);
        await ZhuanYiPower.TriggerConversion(owner, owner, null);
    }

    // These four powers only account for increases and full removal. Reduce their
    // outstanding grant as well, or later removal will subtract the same bonus twice.
    // Reapplying the direct layers would renew spent plating and fire unrelated hooks.
    private static async Task ReduceBonus(PlayerChoiceContext context, AbstractDaoHenPower mark, int amount)
    {
        var owner = mark.Owner;
        (string field, PowerModel? bonus, int count) = mark switch
        {
            GuDaoDaoHenPower => ("ThornsGranted", owner.GetPower<ThornsPower>(), amount * 2),
            JinDaoDaoHenPower => ("PlatingGranted", owner.GetPower<PlatingPower>(), amount),
            JianDaoDaoHenPower => ("JianFengGranted", owner.GetPower<JianFengPower>(), amount),
            LiDaoDaoHenPower => ("StrengthGranted", owner.GetPower<StrengthPower>(), amount),
            _ => ("", (PowerModel?)null, 0)
        };
        if (count == 0) return;
        var data = AccessTools.Field(typeof(PowerModel), "_internalData")?.GetValue(mark);
        var counter = data == null ? null : AccessTools.Field(data.GetType(), field);
        if (counter?.GetValue(data) is not int granted)
        {
            Entry.Logger.Warn($"Missing DaoHen grant counter: {field}");
            return;
        }
        var remove = Math.Min(count, granted);
        counter.SetValue(data, granted - remove);
        if (bonus != null && remove > 0) await PowerCmd.ModifyAmount(context, bonus, -remove, owner, null);
    }
}
