using GZR_KZB.Cards;
using GZR_KZB.Core;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.HoverTips;

namespace GZR_KZB.Localization;

// Both parents format rank, effective paths and card type in one localized line.
// Supply their missing names rather than rewriting the line or the card body.
internal static class ExpansionDaoHeaders
{
    internal const string Prefix = "GZR_KZB_PATH_";

    private static string? Stem(CardTag tag)
    {
        if (tag == ExpansionDaoTags.LianDao) return Prefix + "REFINEMENT";
        if (tag == ExpansionDaoTags.RenDao) return Prefix + "HUMAN";
        if (tag == ExpansionDaoTags.HunDao) return Prefix + "SOUL";
        if (tag == ExpansionDaoTags.QiDao) return Prefix + "QI";
#if !MY_GUZHENREN
        // Wolf Soul Gu and Hundred and Eight Slaves share this path. Kai names its own tag.
        if (tag == ExpansionDaoTags.NuDao) return Prefix + "ENSLAVEMENT";
#endif
        return null;
    }

    internal static void Initialize()
    {
        try
        {
            var template = typeof(GuZhenRenCardTemplate);
            var stem = AccessTools.DeclaredMethod(template, "GetDaoKeywordStem", [typeof(CardTag)]);
            var tip = AccessTools.DeclaredMethod(template, "CreateDaoHoverTip", [typeof(CardTag)]);
            if (stem is not { IsStatic: true } || stem.ReturnType != typeof(string) ||
                tip is not { IsStatic: true } || tip.ReturnType != typeof(IHoverTip))
            {
                Entry.Logger.Warn("Dao header hooks unavailable; keeping the parent's card labels.");
                return;
            }
            var patch = new Harmony(Entry.ModId + ".DaoHeaders");
            patch.Patch(tip, prefix: new HarmonyMethod(typeof(ExpansionDaoHeaders), nameof(UseParentTip)));
            patch.Patch(stem, postfix: new HarmonyMethod(typeof(ExpansionDaoHeaders), nameof(AddMissingName)));
        }
        catch (Exception ex)
        {
            Entry.Logger.Warn($"Dao header hooks unavailable: {ex.Message}");
        }
    }

    // The same lookup normally creates a generic sidebar tip. Keep our existing
    // path-specific explanations instead of generating duplicates.
    private static bool UseParentTip(CardTag __0) => Stem(__0) == null;

    private static void AddMissingName(CardTag __0, ref string? __result) => __result ??= Stem(__0);
}
