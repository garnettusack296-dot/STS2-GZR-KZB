using GZR_KZB.Powers;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;

namespace GZR_KZB.Cards;

// Workshop 0.8.2 uses one affinity for unrelated Gu. Replace only this expansion's
// matching tooltip, not its tag (used in recipes) or the workshop localization.
internal static class CanonTips
{
    private static LocString Text(string key) => new("card_keywords", "GZR_KZB_CANON_" + key);
    internal static IHoverTip Tip(string key) => new HoverTip(Text(key + ".title"), Text(key + ".description"));

    internal static IHoverTip Human(CardModel card)
    {
        if (!card.IsMutable || card.CombatState == null) return Tip("HUMAN");
        var live = Text("HUMAN.live");
        live.Add("Will", HumanWill.Count(card));
        return new HoverTip(Text("HUMAN.title"), live);
    }

    internal static string Meter(Creature body)
    {
        var capacity = SoulPower.Capacity(body);
        var threshold = SoulPower.Threshold(body);
        var reserved = SoulPower.Reserved(body);
        var current = SoulPower.Current(body);
        var line = Text("SOUL.meter");
        line.Add("Free", current);
        line.Add("Cap", capacity);
        line.Add("Weight", SoulPower.Weight(body));
        line.Add("Need", threshold);
        var status = SoulPower.Pressure(body) ? "ready" : capacity < threshold ? "locked" : "short";
        var crush = Text("SOUL.crush");
        crush.Add("Percent", SoulPower.CrushPercent(body));
        return line.GetFormattedText() + Text("SOUL." + status).GetFormattedText() +
            (reserved == 0 ? "" : Text("SOUL.reserved").GetFormattedText()) + "\n" + crush.GetFormattedText();
    }

    // The compendium, recipe previews and upgraded canonical copies may not
    // have an owner. Only use the live meter on a real holder in combat.
    internal static IHoverTip Soul(CardModel card)
    {
        if (!card.IsMutable || card.Owner?.Creature is not { CombatState: not null } body) return Tip("SOUL");
        var text = Meter(body);
        var cost = card switch
        {
            HunXiaoGu or ZangHunChan => 3,
            Shazhao.RanHunBaoYun => Math.Min(SoulPower.Current(body), card.DynamicVars["Limit"].IntValue),
            JingHunGu when !body.HasPower<SoulRefinePower>() && !body.HasPower<HumanSoulPower>() => 3,
            HunShouLingGu when (body.GetPower<SoulBeastPower>()?.Amount ?? 0) + card.DynamicVars["Beasts"].IntValue < SoulBeastPower.Limit => 2,
            _ => 0
        };
        if (cost > 0 && SoulPower.Current(body) >= cost && SoulPower.Pressure(body) && !SoulPower.Pressure(body, -cost))
        {
            var warning = Text("SOUL.loss");
            warning.Add("Cost", cost);
            text += "\n" + warning.GetFormattedText();
        }
        return new HoverTip(Text("SOUL.title"), text);
    }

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
        if (card is QieXiGu) { yield return Tip("SNATCH"); yield return Tip("SPOILS"); }
        if (card is FengRenGu) yield return Tip("WIND");
        if (card is DiLiGu) yield return Tip("EARTH_GUARD");
        if (card is GuRouTuanYuanGu) yield return Tip("BONE_SHELL");
        if (card is DianJinGu) yield return Tip("ARMOR_FORGE");
        if (card is HongYunGu) yield return Tip("LUCK");
        if (card is HunGu)
        {
            yield return Soul(card);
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
        if (card is XiWangGu)
        {
            yield return Human(card);
            yield return HoverTipFactory.FromPower<PassTorchPower>();
        }
        foreach (var tip in tips)
            if (tip is not HoverTip h || h.Title != oldTitle) yield return tip;
    }
}
