using GZR_KZB.Relics;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Monsters;

namespace GZR_KZB.Core;

// A permanent recruit costs the same in its original encounter, in a different
// act and after loading an old roster. Temporary packs and soul beasts never enter it.
internal static class Dominion
{
    internal const int MaxSlots = 5;

    internal static int Limit(Player? owner)
    {
        var sessions = owner?.GetRelic<SoulLedger>() is { IsMelted: false } ledger ? ledger.Sessions : 0;
        return sessions switch { >= 10 => MaxSlots, >= 3 => 4, _ => 3 };
    }

    // RoomType describes the entire encounter, including sidekicks (KinFollower,
    // TorchHeadAmalgam, Wriggler). Never price the whole room as a boss or elite.
    internal static int Cost(MonsterModel monster) => monster switch
    {
        Aeonglass or CeremonialBeast or Crusher or Rocket or KnowledgeDemon or LagavulinMatriarch
            or Queen or SoulFysh or TestSubject or TheInsatiable or KinPriest or Vantom or WaterfallGiant => 3,
        BygoneEffigy or Byrdonis or DecimillipedeSegment or Entomancer or InfestedPrism or FlailKnight
            or SpectralKnight or MagiKnight or MechaKnight or PhantasmalGardener or PhrogParasite
            or SkulkingColony or SoulNexus or TerrorEel => 2,
        _ => ThingsMonsters.Cost(monster)
    };

    // Call only for a new capture. Restoring a roster, including an overweight
    // pre-0.33 save, must never silently retire a survivor.
    internal static int EvictCount(Player owner, IReadOnlyList<Creature> team, MonsterModel incoming)
    {
        int excess = team.Sum(c => Cost(c.Monster!)) + Cost(incoming) - Limit(owner);
        int count = 0;
        while (excess > 0 && count < team.Count) excess -= Cost(team[count++].Monster!);
        return count;
    }

    internal static IHoverTip Tip(Player? owner, IEnumerable<MonsterModel> roster)
    {
        var text = new LocString("card_keywords", "GZR_KZB_DOMINION.description");
        text.Add("Used", roster.Sum(Cost));
        text.Add("Limit", Limit(owner));
        return new HoverTip(new LocString("card_keywords", "GZR_KZB_DOMINION.title"), text.GetFormattedText());
    }
}
