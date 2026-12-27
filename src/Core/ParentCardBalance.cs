#if !MY_GUZHENREN
using HarmonyLib;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;

namespace GZR_KZB.Core;

// Only the original workshop cards below. Change the initial variable, not the
// result of playing a card: clones, upgrades and saves follow the game's own path.
internal static class ParentCardBalance
{
    private readonly record struct Budget((int From, int To)? Damage = null, (int From, int To)? Block = null);

    // GuZhenRen 0.8.3-beta.6. Keep the old values as guards against upstream changes.
    private static readonly Dictionary<Type, Budget> Plans = new()
    {
        [typeof(Gu.YuPiGu)]          = new(Block: (5, 7)),
        [typeof(Gu.MuJiaGu)]         = new(Block: (8, 9)),
        [typeof(Gu.LeiGuDunGu)]      = new(Block: (6, 8)),
        [typeof(Gu.TuQiangGu)]       = new(Block: (12, 16)),
        [typeof(Gu.ShiGuiFuLiGu)]    = new(Block: (11, 17)),
        [typeof(Gu.QingNiuLaoLiGu)]  = new(Damage: (5, 8)),
        [typeof(Gu.BaiXiangYuanLiGu)] = new(Damage: (10, 13)),
        [typeof(Gu.JianYingGu)]      = new(Damage: (4, 6)),
        [typeof(Gu.ZhanNianGu)]      = new(Damage: (9, 10)),
        [typeof(Gu.XueYueGu)]        = new(Damage: (5, 7)),
        [typeof(Gu.RongYanZhaLieGu)] = new(Damage: (7, 11)),
        [typeof(Gu.ChiLi)]           = new(Damage: (9, 12)),
        [typeof(Gu.ShiZhen)]         = new(Damage: (4, 6), Block: (4, 6))
    };

    private static bool _initialized;

    internal static void Initialize()
    {
        if (_initialized) return;
        _initialized = true;
        var harmony = new Harmony(Entry.ModId + ".ParentCardBalance");
        var postfix = new HarmonyMethod(typeof(ParentCardBalance), nameof(SetPrintedValues));
        foreach (var type in Plans.Keys)
        {
            // Never fall back to a shared getter, even if a future release moves it.
            var getter = AccessTools.DeclaredPropertyGetter(type, "CanonicalVars");
            if (getter?.DeclaringType != type || getter.ReturnType != typeof(IEnumerable<DynamicVar>))
            {
                Entry.Logger.Warn($"[ParentCardBalance] Missing local getter on {type.Name}; keeping original values.");
                continue;
            }
            try { harmony.Patch(getter, postfix: postfix); }
            catch (Exception ex) { Entry.Logger.Warn($"[ParentCardBalance] Skipped {type.Name}: {ex.Message}"); }
        }
    }

    private static void SetPrintedValues(CardModel __instance, ref IEnumerable<DynamicVar> __result)
    {
        if (!Plans.TryGetValue(__instance.GetType(), out var budget)) return;
        // Materialize once so a lazy getter cannot make new variables after this check.
        // Leave the original objects (properties, tooltips, previews) intact.
        var values = __result.ToArray();
        __result = values;
        var damage = values.FirstOrDefault(v => v is DamageVar && v.Name == "Damage");
        var block = values.FirstOrDefault(v => v is BlockVar && v.Name == "Block");
        if (budget.Damage is { } hit && damage?.BaseValue != hit.From ||
            budget.Block is { } guard && block?.BaseValue != guard.From) return;

        if (budget.Damage is { } attack) damage!.BaseValue = attack.To;
        if (budget.Block is { } defense) block!.BaseValue = defense.To;
    }
}
#endif
