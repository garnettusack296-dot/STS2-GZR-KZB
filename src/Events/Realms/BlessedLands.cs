using GZR_KZB.Cards;
using GZR_KZB.Core;
using GZR_KZB.Recipes;
using GZR_KZB.Relics;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.Models;

namespace GZR_KZB.Events;

public sealed class GzrKzbEventThiefPact() : RealmEvent(1)
{
    private static bool Unused(RelicModel r) => Recipe(r) && !r.IsMelted && !r.IsUsedUp;

    protected override IEnumerable<EventOption> Start(Player p)
    {
        yield return Reward("REFINE", PromotionSystem.TryRefine, PromotionSystem.HasRoutes);
        yield return Open("TOWERS", Archives, x => Scrolls(x).Any());
        yield return Open("TRADE", Exchange, x => x.Relics.Any(Unused) && !Owns(x, ModelDb.Relic<LongHairNotes>()));
        yield return Gift<LangYaPromise>("PROMISE");
    }

    private IEnumerable<EventOption> Archives(Player p)
    {
        var pool = Scrolls(p).ToArray();
        var copies = Draw(pool, 3).ToArray();
        foreach (var r in copies) yield return Offer("COPY", r);
        if (TrailPacts.Has(p, TrailPacts.TornRecipe) &&
            Roll(pool.Except(copies).Where(YellowMarket.IsImmortalRecipe)) is { } restored)
        {
            var mend = Reward("MEND", async x =>
            {
                if (!await Give(x, restored)) return false;
                TrailPacts.Clear(x, TrailPacts.TornRecipe);
                return true;
            }, x => TrailPacts.Has(x, TrailPacts.TornRecipe) && CanTake(x, restored), Preview(restored));
            mend.Description.Add("Loot", Name(restored));
            yield return mend;
        }
    }

    private IEnumerable<EventOption> Exchange(Player p) => ExchangePage(p, 0);
    private IEnumerable<EventOption> ExchangePage(Player p, int offset)
    {
        var all = p.Relics.Where(Unused).ToArray();
        var notes = ModelDb.Relic<LongHairNotes>();
        foreach (var r in all.Skip(offset).Take(3))
        {
            var trade = Reward("OFFER", async x =>
            {
                if (!await Give(x, notes)) return false;
                await RelicCmd.Remove(r);
                return true;
            }, x => x.Relics.Contains(r) && Unused(r) && !Owns(x, notes), [.. Preview(r), .. Preview(notes)]);
            trade.Description.Add("Loot", Name(r));
            yield return trade;
        }
        if (all.Length > 3) yield return Choice("NEXT", x => Page("TRADE", ExchangePage(x, offset + 3 < all.Length ? offset + 3 : 0)));
    }
}

public sealed class GzrKzbEventCloudRaid() : RealmEvent(2)
{
    protected override IEnumerable<EventOption> Start(Player p)
    {
        yield return Elite("DEFEND", aid: true);
        var scrolls = Draw(Scrolls(p), 2).ToArray();
        yield return Reward("RAID", async x =>
        {
            await PayLife(x, 8);
            foreach (var r in scrolls) await Give(x, r);
            return true;
        }, x => x.Creature.CurrentHp > 8 && scrolls.Length == 2 && scrolls.All(r => CanTake(x, r)));
        yield return Reward("DIG", async x =>
        {
            await TrailPacts.Set(x, TrailPacts.DiamondSoil);
            await PlayerCmd.GainGold(32, x);
            return true;
        });
    }
}

public sealed class GzrKzbEventMeltingMountain() : RealmEvent(3)
{
    protected override IEnumerable<EventOption> Start(Player p)
    {
        yield return Offer("GUTS", ModelDb.Card<DanShiGu>());
        yield return Gift<MireJar>("MIRE");
        var mountain = ModelDb.Relic<DangHunShan>();
        yield return Reward(Owns(p, mountain) ? "REBUILD" : "SAVE", async x =>
        {
            if (!Owns(x, mountain)) return await Give(x, mountain);
            await CreatureCmd.GainMaxHp(x.Creature, 6);
            return true;
        }, x => x.Deck.Cards.Any(c => c is JiangShanRuGu), Preview(mountain));
        if (ModSettingsPage.ResolvePath("enslavement") is { } tag &&
            Roll(Pilgrimage.Pool(p).Where(c => c.Tags.Contains(tag))) is { } wolf) yield return Offer("WOLVES", wolf);
    }
}

public sealed class GzrKzbEventFireflyGrass() : RealmEvent(4)
{
    protected override IEnumerable<EventOption> Start(Player p)
    {
        if (TrailPacts.Has(p, TrailPacts.DiamondSoil))
        {
            var swarm = ModelDb.Relic<FireflySwarm>();
            yield return Reward("SOIL", async x =>
            {
                if (!await Give(x, swarm)) return false;
                TrailPacts.Clear(x, TrailPacts.DiamondSoil);
                return true;
            }, x => TrailPacts.Has(x, TrailPacts.DiamondSoil) && CanTake(x, swarm), Preview(swarm));
        }
        else yield return Gift<FireflySwarm>("TEND", gold: 35);
        if (Roll(Pilgrimage.Pool(p).Where(c => c.Tags.Contains(GuZhenRenTags.GuangDao))) is { } light)
            yield return Offer("CATCH", light);
    }
}

public sealed class GzrKzbEventTrueYang() : RealmEvent(5)
{
    protected override IEnumerable<EventOption> Start(Player p) => Chamber(p, 1);

    // Declining an offer never removes a relic from either grab bag. The costs
    // for the first two dives are certain; only the fourth light can be empty.
    private IEnumerable<EventOption> Chamber(Player p, int depth)
    {
        IEnumerable<AbstractModel> pool = depth switch
        {
            1 => Pilgrimage.Pool(p).Where(Mortal).Cast<AbstractModel>().Concat(Relics(p, RelicRarity.Common)),
            2 => Scrolls(p).Where(r => !YellowMarket.IsImmortalRecipe(r)).Concat(Relics(p, RelicRarity.Uncommon)),
            3 => Pilgrimage.Pool(p).Where(Immortal).Cast<AbstractModel>().Concat(Scrolls(p).Where(YellowMarket.IsImmortalRecipe)),
            _ => Relics(p, RelicRarity.Rare)
        };
        if (Roll(pool) is { } prize) yield return Offer("KEEP", prize);
        else yield return Gold("SHARDS", depth * 35);
        if (depth == 4) yield break;
        var (key, cost) = depth switch { 1 => ("SECOND", 2), 2 => ("THIRD", 4), _ => ("FOURTH", 10) };
        yield return Choice(key, async x =>
        {
            if (depth != 3 || Rng.NextInt(3) == 0)
            {
                await PayLife(x, cost);
                if (depth == 3) { await End("RECOIL"); return; }
            }
            await Page(key, Chamber(x, depth + 1));
        }, x => x.Creature.CurrentHp > cost);
    }
}

public sealed class GzrKzbEventFrostPeacock() : RealmEvent(6)
{
    protected override IEnumerable<EventOption> Start(Player p) =>
        [Gift<FrostFeather>("UNSEAL", hp: 5), Gift<FortuneChain>("CHAIN"), Gold("TELL", 65)];
}
