using GZR_KZB.Core;
using GZR_KZB.Relics;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Localization;

namespace GZR_KZB.Events;

// The existing receipt persists per player, including after a rumor pays out.
// Never use its shop stamp or paid order fields for an unrelated promise.
internal static class TrailPacts
{
    internal const int DiamondSoil = 1, LangYaAlly = 2, TornRecipe = 4, RealmShard = 8,
        Caravan = 16, LastWish = 32;

    internal static bool Has(Player p, int flag) => p.GetRelic<MarketLetter>() is { IsMelted: false } note &&
        (note.ExtraTrailFlags & flag) != 0;

    internal static async Task<bool> Set(Player p, int flag)
    {
        if (!Pilgrimage.Solo(p) || !p.Creature.IsAlive || Has(p, flag)) return false;
        var note = p.GetRelic<MarketLetter>() ?? await RelicCmd.Obtain<MarketLetter>(p);
        if (note == null || note.IsMelted || p.GetRelic<MarketLetter>() != note || Has(p, flag)) return false;
        note.ExtraTrailFlags |= flag;
        if (flag == LastWish) note.TrailCount = 3;
        note.Flash();
        return true;
    }

    internal static void Clear(Player p, int flag)
    {
        if (p.GetRelic<MarketLetter>() is not { } note) return;
        note.ExtraTrailFlags &= ~flag;
        if (flag == LastWish) note.TrailCount = 0;
    }

    internal static decimal Discount(MarketLetter note, decimal price) => !note.IsMelted &&
        (note.ExtraTrailFlags & Caravan) != 0 && Pilgrimage.Solo(note.Owner) ? price * 0.9m : price;

    internal static async Task Victory(MarketLetter note)
    {
        if (note.IsMelted || note.ExtraTrailFlags == 0) return;
        var p = note.Owner;
        if (!Pilgrimage.Solo(p) || !p.Creature.IsAlive || p.GetRelic<MarketLetter>() != note) return;
        if (Has(p, LastWish) && note.TrailCount > 0 && --note.TrailCount == 0)
        {
            Clear(p, LastWish);
            note.Flash();
            await PlayerCmd.GainGold(105, p);
            await CreatureCmd.GainMaxHp(p.Creature, 3);
        }
        if (Has(p, RealmShard) && (p.GetRelic<XiDi>() is { IsMelted: false } ||
            p.GetRelic<HuDi>() is { IsMelted: false }))
        {
            Clear(p, RealmShard);
            note.Flash();
            await CreatureCmd.GainMaxHp(p.Creature, 9);
        }
    }

    internal static string Describe(MarketLetter note)
    {
        if (note.ExtraTrailFlags == 0 || note.IsMelted) return "";
        string Line(int flag, string id)
        {
            if ((note.ExtraTrailFlags & flag) == 0) return "";
            var text = new LocString("events", "GZR_KZB_TRAIL_" + id);
            if (flag == LastWish) text.Add("Left", note.TrailCount);
            return "\n" + text.GetFormattedText();
        }
        return Line(LastWish, "WISH") + Line(Caravan, "CARAVAN") + Line(DiamondSoil, "SOIL") +
            Line(LangYaAlly, "ALLY") + Line(TornRecipe, "RECIPE") + Line(RealmShard, "SHARD");
    }
}
