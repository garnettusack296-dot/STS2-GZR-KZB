using GZR_KZB.Core;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;

namespace GZR_KZB.Events;

public sealed class GzrKzbEventLifespan() : TrailEvent(25)
{
    protected override IEnumerable<EventOption> Offers(Player p) =>
    [
        Choice("EAT", async player =>
        {
            await CreatureCmd.GainMaxHp(player.Creature, 7);
            return true;
        }),
        Coins("SELL", 96)
    ];
}

public sealed class GzrKzbEventRealmShard() : TrailEvent(26)
{
    protected override IEnumerable<EventOption> Offers(Player p) =>
    [
        Choice("WRAP", player => TrailPacts.Set(player, TrailPacts.RealmShard),
            player => !TrailPacts.Has(player, TrailPacts.RealmShard)),
        Choice("GRIND", async player =>
        {
            await CreatureCmd.GainMaxHp(player.Creature, 3);
            return true;
        })
    ];
}

public sealed class GzrKzbEventRuinedAperture() : TrailEvent(27)
{
    protected override IEnumerable<EventOption> Offers(Player p)
    {
        bool tainted = Stream(p, "ash").NextInt(2) == 0;
        yield return Choice("SCOUR", async player =>
        {
            await PlayerCmd.GainGold(92, player);
            if (tainted) await Slag(player);
            return true;
        }, page: tainted ? "ASH" : "SCOUR", tips: [HoverTipFactory.FromCard(ModelDb.Card<Cards.SpentGuMaterial>(), false)]);
        yield return Choice("GUIDE", player => EncounterPaths.Train(player, false),
            player => EncounterPaths.CanTrain(player, false));
        yield return Choice("BREATHE", async player =>
        {
            await CreatureCmd.Heal(player.Creature, 9);
            return true;
        }, player => player.Creature.CurrentHp < player.Creature.MaxHp);
    }
}

public sealed class GzrKzbEventStrangeGu() : TrailEvent(28)
{
    protected override IEnumerable<EventOption> Offers(Player p)
    {
        if (Draw(p, "seal", Immortal(p)) is { } gu)
        {
            var bind = Choice("BIND", async player =>
            {
                if (!await Pilgrimage.Grant(player, gu)) return false;
                await Slag(player);
                return true;
            }, player => Immortal(player).Any(c => c.Id == gu.Id), tips: [HoverTipFactory.FromCard(gu, false),
                HoverTipFactory.FromCard(ModelDb.Card<Cards.SpentGuMaterial>(), false)]);
            bind.Description.Add("Gu", gu.Title);
            yield return bind;
        }
        yield return Coins("BOX", 24);
    }
}
