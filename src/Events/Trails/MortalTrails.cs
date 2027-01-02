using GZR_KZB.Core;
using GZR_KZB.Relics;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;

namespace GZR_KZB.Events;

public sealed class GzrKzbEventQingMaoWine() : TrailEvent(17)
{
    protected override IEnumerable<EventOption> Offers(Player p)
    {
        yield return Choice("DRINK", async player =>
        {
            await CreatureCmd.Heal(player.Creature, 14);
            return true;
        }, player => player.Creature.CurrentHp < player.Creature.MaxHp, gold: 19);
        if (p.GetRelic<HuaJiuHu>() == null)
        {
            var gourd = ModelDb.Relic<HuaJiuHu>();
            yield return Choice("FOLLOW", player => Receive(player, gourd), player => player.GetRelic<HuaJiuHu>() == null,
                hp: 6, tips: HoverTipFactory.FromRelic(gourd).ToArray());
        }
        var worm = ModelDb.Card<Cards.JiuChong>();
        yield return Choice("CATCH", player => Pilgrimage.Grant(player, worm),
            player => Mortal(player).Any(c => c.Id == worm.Id), tips: [HoverTipFactory.FromCard(worm, false)]);
    }
}

public sealed class GzrKzbEventCaravan() : TrailEvent(18)
{
    protected override IEnumerable<EventOption> Offers(Player p) =>
    [
        Choice("HELP", player => TrailPacts.Set(player, TrailPacts.Caravan),
            player => !TrailPacts.Has(player, TrailPacts.Caravan), hp: 5),
        Coins("RAID", 54)
    ];
}

public sealed class GzrKzbEventAcademy() : TrailEvent(19)
{
    private static bool Starter(CardModel c) => c.Rarity == CardRarity.Basic && c.IsUpgradable && !c.IsUpgraded &&
        c is GuZhenRenCardTemplate and not AbstractBenMingGuCard and not AbstractShaZhaoCard;

    protected override IEnumerable<EventOption> Offers(Player p)
    {
        var specimen = p.Deck.Cards.FirstOrDefault(c => c is GuZhenRenCardTemplate { Rank: 1 or 2 }
            and not AbstractBenMingGuCard and not AbstractShaZhaoCard);
        if (specimen != null)
        {
            var show = Choice("SHOW", async player =>
            {
                await PlayerCmd.GainGold(32, player);
                return true;
            }, player => player.Deck.Cards.Contains(specimen) && specimen is GuZhenRenCardTemplate { Rank: 1 or 2 },
                tips: [HoverTipFactory.FromCard(specimen, false)]);
            show.Description.Add("Gu", specimen.Title);
            yield return show;
        }
        yield return Choice("LESSON", async player => await Submit(player, Starter) is { } card && Upgrade(card),
            player => player.Deck.Cards.Any(Starter));
        yield return Choice("STONES", player => EncounterPaths.Train(player, false),
            player => EncounterPaths.CanTrain(player, false), gold: 42);
    }
}

public sealed class GzrKzbEventStoneHeap() : TrailEvent(20)
{
    protected override IEnumerable<EventOption> Offers(Player p)
    {
        // One vein under both cuts. The safe cut leaves the deepest seams alone.
        int vein = Stream(p, "vein").NextInt(6);
        var shallow = Draw(p, "outer", Mortal(p));
        var deep = Draw(p, "core", Immortal(p));
        yield return Choice("CHIP", player => vein < 3 ? Task.FromResult(true) : Pilgrimage.Grant(player, shallow!),
            _ => shallow != null, page: vein < 3 ? "DUST" : "CHIP");
        yield return Choice("SPLIT", player => vein < 4 ? Task.FromResult(true) : Pilgrimage.Grant(player, deep!),
            _ => deep != null, hp: 4, page: vein < 4 ? "DUST" : "SPLIT");
        yield return Coins("CART", 21);
    }
}
