using GZR_KZB.Cards;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Cards.DynamicVars;

namespace GZR_KZB.Core;

// Display only. No model text or DynamicVar.BaseValue is ever rewritten.
internal static class WoodPreview
{
    internal static void Initialize()
    {
        var harmony = new Harmony(Entry.ModId + ".WoodPreview");
        try
        {
            harmony.Patch(AccessTools.PropertyGetter(typeof(CardModel), nameof(CardModel.HoverTips)),
                postfix: new HarmonyMethod(typeof(WoodPreview), nameof(Tips)));
            harmony.Patch(AccessTools.Method(typeof(CardModel), nameof(CardModel.GetDescriptionForPile),
                [typeof(PileType), typeof(Creature)]), postfix: new HarmonyMethod(typeof(WoodPreview), nameof(Label)));
            harmony.Patch(AccessTools.Method(typeof(CardModel), nameof(CardModel.UpdateDynamicVarPreview)),
                postfix: new HarmonyMethod(typeof(WoodPreview), nameof(StoredStats)));
        }
        catch (Exception ex) { Entry.Logger.Warn($"Wood preview unavailable: {ex.Message}"); }
    }

    private static bool Grafted(CardModel card) => card.IsMutable && !WoodGrowth.Natural(card) &&
        WoodGrowth.IsRooted(card) && card.CombatState != null;

    private static void Tips(CardModel __instance, ref IEnumerable<IHoverTip> __result)
    {
        if (Grafted(__instance) && __instance is not (MuBenGu or DiZangHuaGu or MuMeiGu or CaoMuJieBingGu))
            __result = __result.Append(CanonTips.Tip("ROOT"));
    }

    private static void Label(CardModel __instance, ref string __result)
    {
        if (!Grafted(__instance)) return;
        var label = new LocString("card_keywords", "GZR_KZB_CANON_ROOT.title").GetFormattedText();
        __result += $"\n[gold]{label}[/gold]";
    }

    // The game skips combat modifiers outside Hand/Play. Show the stored growth
    // there as well, without importing transient Strength, Dexterity or a target.
    private static void StoredStats(CardModel __instance, DynamicVarSet __2)
    {
        var bonus = WoodGrowth.Bonus(__instance);
        if (bonus == 0 || __instance.Pile?.Type is not (PileType.Discard or PileType.Draw or PileType.Exhaust) ||
            __instance.UpgradePreviewType == CardUpgradePreviewType.Combat) return;
        foreach (var value in __2.Values)
        {
            bool apply = value switch
            {
                DamageVar hit => hit.Props.IsPoweredAttack(),
                BlockVar guard => guard.Props.IsPoweredCardOrMonsterMoveBlock(),
                CalculatedDamageVar hit => hit.Props.IsPoweredAttack(),
                CalculatedBlockVar guard => guard.Props.IsPoweredCardOrMonsterMoveBlock(),
                ComputedDynamicVar computed => computed.Name is "Damage" or "Block",
                _ => false
            };
            if (apply) value.PreviewValue += bonus;
        }
    }
}
