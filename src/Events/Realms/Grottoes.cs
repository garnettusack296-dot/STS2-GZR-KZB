using GZR_KZB.Core;
using GZR_KZB.Recipes;
using GZR_KZB.Relics;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.Models;

namespace GZR_KZB.Events;

public sealed class GzrKzbEventSuccessionPeak() : RealmEvent(7)
{
    private enum Vote { Proof, Tribute, Gu, Silence }
    private static bool CanPledge(Player p, Vote vote) => vote switch
    {
        Vote.Proof => p.Deck.Cards.Any(Immortal),
        Vote.Tribute => p.Gold >= 50,
        Vote.Gu => p.Deck.Cards.Any(c => c.IsRemovable && Mortal(c)),
        _ => p.Creature.CurrentHp > 14
    };

    protected override IEnumerable<EventOption> Start(Player p) => Ballot(null);

    // These are pledges. Pay only at the bell: leaving after a first vote or
    // closing the deck picker must never eat half the price of a failed bid.
    private IEnumerable<EventOption> Ballot(Vote? first)
    {
        var bell = ModelDb.Relic<HeavenlyBell>();
        foreach (var (vote, key) in new[] { (Vote.Proof, "PROOF"), (Vote.Tribute, "TRIBUTE"), (Vote.Gu, "GIVE"), (Vote.Silence, "SILENCE") })
        {
            if (vote == first || first == null && vote == Vote.Silence) continue;
            if (first == null)
            {
                yield return Choice(key, _ => Page(key, Ballot(vote)), x => CanPledge(x, vote) && CanTake(x, bell), Preview(bell));
                continue;
            }
            var pledged = first.Value;
            bool Ready(Player p) => CanPledge(p, vote) && CanPledge(p, pledged) && CanTake(p, bell);
            yield return Reward("BELL_" + key, async x =>
            {
                if ((pledged == Vote.Gu || vote == Vote.Gu) && !await Remove(x, Mortal)) return false;
                if (pledged == Vote.Tribute || vote == Vote.Tribute) await PlayerCmd.LoseGold(50, x);
                if (vote == Vote.Silence) await PayLife(x, 14);
                return await Give(x, bell);
            }, Ready, Preview(bell));
        }
    }
}

public sealed class GzrKzbEventEagleNest() : RealmEvent(8)
{
    protected override IEnumerable<EventOption> Start(Player p)
    {
        yield return Gold("CRYSTAL", 105);
        yield return Gift<CrystalEagleEgg>("EGG");
        var egg = ModelDb.Relic<CrystalEagleEgg>();
        yield return Reward("HATCH", async x =>
        {
            var fledgling = (CrystalEagleEgg)egg.ToMutable();
            fledgling.Victories = CrystalEagleEgg.Hatch;
            if (await RelicCmd.Obtain(fledgling, x) == null) return false;
            await PlayerCmd.LoseGold(65, x);
            return true;
        }, x => x.Gold >= 65 && !Owns(x, egg), Preview(egg));
    }
}

public sealed class GzrKzbEventStarHall() : RealmEvent(9)
{
    protected override IEnumerable<EventOption> Start(Player p) => [Gold("FRUIT", 45), Open("CLIMB", Lair)];

    private IEnumerable<EventOption> Lair(Player p)
    {
        if (Roll(Relics(p, RelicRarity.Uncommon)) is { } cache) yield return Offer("CACHE", cache, life: 6);
        yield return Open("STAIRS", Gate);
    }
    private IEnumerable<EventOption> Gate(Player p)
    {
        yield return Elite("BATTLE");
        if (Roll(Scrolls(p).Where(YellowMarket.IsImmortalRecipe)) is { } rubbing) yield return Offer("RUBBING", rubbing, life: 10);
    }
}

public sealed class GzrKzbEventDiamondBear() : RealmEvent(10)
{
    protected override IEnumerable<EventOption> Start(Player p)
    {
        yield return Reward("SOIL", async x =>
        {
            await TrailPacts.Set(x, TrailPacts.DiamondSoil);
            await PlayerCmd.GainGold(53, x);
            return true;
        });
        yield return Choice("DEN", async x =>
        {
            if (Rng.NextInt(2) == 0)
            {
                await PayLife(x, 9);
                await Page("AWAKE", Escape(x));
            }
            else await Page("SLEEP", Hoard(x));
        }, x => x.Creature.CurrentHp > 9);
    }

    private IEnumerable<EventOption> Escape(Player p)
    {
        yield return Gold("RUN", 17);
        if (Roll(Relics(p, RelicRarity.Rare)) is { } rare) yield return Offer("FANG", rare, life: 5);
    }
    private IEnumerable<EventOption> Hoard(Player p)
    {
        yield return Gold("GEMS", 110);
        if (Roll(Relics(p, RelicRarity.Uncommon)) is { } treasure) yield return Offer("GIFT", treasure);
    }
}

public sealed class GzrKzbEventThreeKings() : RealmEvent(11)
{
    protected override IEnumerable<EventOption> Start(Player p) =>
        [Open("DOG", Hounds), Open("LETTER", Letters), Open("FIRE", Kiln)];
    private IEnumerable<EventOption> Hounds(Player p)
    {
        yield return Gift<DogKingWhistle>("WHISTLE");
        if (ModSettingsPage.ResolvePath("enslavement") is { } tag)
            foreach (var gu in Draw(Pilgrimage.Pool(p).Where(c => c.Tags.Contains(tag)), 2)) yield return Offer("PACK", gu);
    }
    private IEnumerable<EventOption> Letters(Player p)
    {
        yield return Gift<ThreeKingsToken>("TOKEN");
        foreach (var r in Draw(Scrolls(p), 2)) yield return Offer("LETTERBOX", r);
    }
    private IEnumerable<EventOption> Kiln(Player p)
    {
        yield return Reward("REFINE", PromotionSystem.TryRefine, PromotionSystem.HasRoutes);
        yield return Reward("FURNACE", x => FreeFurnace.TryOpen(x), FreeFurnace.CanOffer);
    }
}

public sealed class GzrKzbEventWindOfAssimilation() : RealmEvent(12)
{
    protected override IEnumerable<EventOption> Start(Player p)
    {
        yield return Gold("CHEST", 80);
        if (Roll(Scrolls(p).Where(YellowMarket.IsImmortalRecipe)) is { } scroll) yield return Offer("JADE", scroll);
        if (Roll(Pilgrimage.Pool(p).Where(Immortal)) is { } gu) yield return Offer("GU", gu, life: 7);
        yield return Gift<ThreeKingsToken>("TOKEN");
    }
}
