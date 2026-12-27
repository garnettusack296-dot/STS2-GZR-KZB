using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;

namespace GZR_KZB.Cards;

// Workshop 0.8.2 uses one affinity for unrelated Gu. Replace only this expansion's
// matching tooltip, not its tag (used in recipes) or the workshop localization.
internal static class CanonTips
{
    private static LocString Text(string key) => new("card_keywords", "GZR_KZB_CANON_" + key);
    internal static IHoverTip Tip(string key) => new HoverTip(Text(key + ".title"), Text(key + ".description"));

    internal static IEnumerable<IHoverTip> AdaptedRank(IEnumerable<IHoverTip> tips, int rank, bool original)
    {
        var oldTitle = new LocString("card_keywords", $"{ParentMod.Keyword}PIN_JIE_{rank}.title").GetFormattedText();
        foreach (var tip in tips)
        {
            if (tip is HoverTip h && h.Title == oldTitle)
            {
                var title = Text("DESIGN.title");
                title.Add("Level", rank);
                yield return new HoverTip(title, Text(original ? "ORIGINAL.description" : "DESIGN.description"));
            }
            else yield return tip;
        }
    }

    internal static IEnumerable<IHoverTip> Group(IEnumerable<IHoverTip> tips, string key)
    {
        var oldTitle = new LocString("card_keywords", ParentMod.Keyword + "GU_CHONG_DAO.title").GetFormattedText();
        foreach (var tip in tips)
            yield return tip is HoverTip h && h.Title == oldTitle ? Tip(key) : tip;
    }

    internal static IEnumerable<IHoverTip> Vital(IEnumerable<IHoverTip> tips, int rank, PathVitalGu? card = null)
    {
        if (card is ShengLianGu) yield return Tip("HEAT");
        if (card is QieXiGu) yield return Tip("SNATCH");
        if (card is FengRenGu) yield return Tip("WIND");
        if (card is DiLiGu) yield return Tip("EARTH_GUARD");
        if (card is GuRouTuanYuanGu) yield return Tip("BONE_SHELL");
        if (card is DianJinGu) yield return Tip("ARMOR_FORGE");
        if (card is HongYunGu) yield return Tip("LUCK");
        if (card is HunGu)
        {
            yield return Tip("SOUL");
            if (rank >= 9) yield return Tip("REUNION");
        }
#if !MY_GUZHENREN
        if (card is YuLangGu) { yield return Tip("BIND"); yield return Tip("PACK"); }
#endif
        // The sealed workshop Rank is CurrentUpgradeLevel + 1, not a lore rank.
        var title = Text("GROWTH.title");
        title.Add("Level", rank);
        var detail = card switch
        {
            TianYuanBaoHuangLian => "LOTUS",
            QiXiangJiuChong => "LIQUOR",
            DianJinGu => "GOLD",
            GuRouTuanYuanGu => "KIN",
            _ => "GROWTH"
        };
        yield return new HoverTip(title, Text(detail + ".description"));
        var oldTitle = new LocString("card_keywords", $"{ParentMod.Keyword}PIN_JIE_{rank}.title").GetFormattedText();
        foreach (var tip in card is XiWangGu ? Group(tips, "HUMAN") : tips)
            if (tip is not HoverTip h || h.Title != oldTitle) yield return tip;
    }
}
