using GZR_KZB.Cards;
using GZR_KZB.Core;
using GZR_KZB.Relics;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.HoverTips;

namespace GZR_KZB.Events;

// Separate from both domains: taking this opportunity never closes either
// domain's visited ID. An owner who already sprouted a fruit can feed it instead.
public sealed class GzrKzbEventQiHarvest() : PathEvent("InquiryQiPlot")
{
    protected override bool Available(Player p) => EncounterPaths.Here(p) &&
        (QiInheritance.HasVital(p) || Ascension.Secondary(p) == ExpansionDaoTags.QiDao || EncounterPaths.Knows(p, "qi")) &&
        (p.Relics.OfType<QiGongGuo>().FirstOrDefault() is null or { IsMelted: false, Growth: < QiGongGuo.Ripe });

    protected override IEnumerable<EventOption> Start(Player p)
    {
        if (p.GetRelic<QiGongGuo>() is { } fruit)
        {
            var feed = Reward("FEED", _ =>
            {
                fruit.Growth += 5;
                fruit.Flash();
                return Task.FromResult(true);
            }, player => player.GetRelic<QiGongGuo>() == fruit, HoverTipFactory.FromRelic(fruit).ToArray());
            feed.Description.Add("Gain", Math.Min(5, QiGongGuo.Ripe - fruit.Growth));
            yield return feed;
        }
        else
            yield return Reward("TAKE", async player =>
            {
                await RelicCmd.Obtain<QiGongGuo>(player);
                return true;
            }, player => !player.Relics.Any(r => r is QiGongGuo), HoverTipFactory.FromRelic<QiGongGuo>().ToArray());
    }
}
