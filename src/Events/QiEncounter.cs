using GZR_KZB.Cards;
using GZR_KZB.Core;
using GZR_KZB.Relics;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;

namespace GZR_KZB.Events;

// Independent native event IDs allow two encounters even without ascension.
// Both know the same domains; the first one reached need not be the first act.
public abstract class QiEncounter(string portrait) : PathEvent(portrait)
{
    protected sealed override string TextRoot => ModelDb.Event<GzrKzbEventQiTide>().Id.Entry;

    protected sealed override bool Available(Player p) => EncounterPaths.Here(p) &&
        (QiInheritance.HasVital(p) || Ascension.Secondary(p) == ExpansionDaoTags.QiDao || EncounterPaths.Knows(p, "qi"));

    protected sealed override IEnumerable<EventOption> Start(Player p)
    {
        var missing = QiInheritance.Missing(p).ToArray();
        if (missing.Length == 0)
            yield return Reward("BREATHE", QiInheritance.Breathe, player => !QiInheritance.Missing(player).Any());
        foreach (var land in missing)
            yield return Reward(land is XiDi ? "XI" : "HU", player => QiInheritance.Take(player, land),
                player => QiInheritance.Missing(player).Contains(land), HoverTipFactory.FromRelic(land).ToArray());
    }
}

public sealed class GzrKzbEventQiTide() : QiEncounter("XiXi") { }
public sealed class GzrKzbEventQiEcho() : QiEncounter("HuAng") { }
