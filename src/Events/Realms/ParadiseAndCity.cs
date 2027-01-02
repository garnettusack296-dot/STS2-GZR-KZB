using GZR_KZB.Cards;
using GZR_KZB.Core;
using GZR_KZB.Relics;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.Models;

namespace GZR_KZB.Events;

public sealed class GzrKzbEventMeritObelisk() : RealmEvent(13)
{
    protected override IEnumerable<EventOption> Start(Player p)
    {
        yield return Open("READ", Tasks, x => !Owns(x, ModelDb.Relic<MeritRubbing>()));
        yield return Gold("CORAL", 23);
    }
    private IEnumerable<EventOption> Tasks(Player p)
    {
        var rubbing = ModelDb.Relic<MeritRubbing>();
        foreach (var (key, contract) in new[] { ("REEF", MeritRubbing.Reef), ("FERRY", MeritRubbing.Ferry), ("HUNT", MeritRubbing.Hunt) })
            yield return Reward(key, async x =>
            {
                var signed = (MeritRubbing)rubbing.ToMutable();
                signed.Contract = contract;
                return await RelicCmd.Obtain(signed, x) != null;
            }, x => !Owns(x, rubbing), Preview(rubbing));
    }
}

public sealed class GzrKzbEventRegretSea() : RealmEvent(14)
{
    private static bool Forgettable(CardModel c) => c.IsRemovable && c is not AbstractBenMingGuCard;
    private static bool Tradeable(RelicModel r) => r.Rarity == RelicRarity.Common && r.IsTradable && !r.IsMelted && !r.IsUsedUp && !Recipe(r);
    protected override IEnumerable<EventOption> Start(Player p)
    {
        yield return Reward("FORGET", x => Remove(x, Forgettable, 6), x => x.Creature.CurrentHp > 6 && x.Deck.Cards.Any(Forgettable));
        // Only ordinary relics. No quest flags, recipes, starting apertures,
        // event relics or spent items can ever be traded through this path.
        if (Roll(Relics(p, RelicRarity.Uncommon)) is { } replacement)
        {
            var choice = Open("ECHO", x => Bargain(x, replacement, 0), x => x.Gold >= 35 && x.Relics.Any(Tradeable));
            choice.Description.Add("Loot", Name(replacement));
            choice.HoverTips = Preview(replacement);
            yield return choice;
        }
        yield return Reward("LISTEN", async x =>
        {
            await CreatureCmd.Heal(x.Creature, 6);
            return true;
        }, x => x.Creature.CurrentHp < x.Creature.MaxHp);
    }

    private IEnumerable<EventOption> Bargain(Player p, RelicModel replacement, int offset)
    {
        var candidates = p.Relics.Where(Tradeable).ToArray();
        foreach (var r in candidates.Skip(offset).Take(3))
        {
            var change = Reward("SWAP", async x =>
            {
                await PlayerCmd.LoseGold(35, x);
                await RelicCmd.Replace(r, replacement.ToMutable());
                return true;
            }, x => x.Relics.Contains(r) && Tradeable(r) && x.Gold >= 35 && CanTake(x, replacement),
                [.. Preview(r), .. Preview(replacement)]);
            change.Description.Add("Old", Name(r));
            change.Description.Add("Loot", Name(replacement));
            yield return change;
        }
        if (candidates.Length > 3) yield return Choice("NEXT", x => Page("ECHO", Bargain(x, replacement,
            offset + 3 < candidates.Length ? offset + 3 : 0)));
    }
}

public sealed class GzrKzbEventMuralLife() : RealmEvent(15)
{
    protected override IEnumerable<EventOption> Start(Player p) =>
        [Open("SCHOLAR", Study), Open("HERO", Wander), Open("DOCTOR", Heal)];
    private IEnumerable<EventOption> Study(Player p) =>
        [Offer("BOOK", ModelDb.Card<ShuShengGu>()), Gift<OldBrush>("BRUSH")];
    private IEnumerable<EventOption> Wander(Player p) =>
        [Offer("SWORD", ModelDb.Card<DaXiaGu>()), Reward("SCAR", async x =>
        {
            await CreatureCmd.GainMaxHp(x.Creature, 5);
            return true;
        })];
    private IEnumerable<EventOption> Heal(Player p) =>
        [Reward("HERBS", async x =>
        {
            await CreatureCmd.Heal(x.Creature, 18);
            return true;
        }, x => x.Creature.CurrentHp < x.Creature.MaxHp), Gold("FEE", 48)];
}

public sealed class GzrKzbEventBeanSoldiers() : RealmEvent(16)
{
    protected override IEnumerable<EventOption> Start(Player p)
    {
        if (Roll(Relics(p, RelicRarity.Rare)) is { } spoils) yield return Offer("STAND", spoils, life: 12);
        yield return Reward("LOOT", async x =>
        {
            await PayLife(x, 4);
            await PlayerCmd.GainGold(85, x);
            return true;
        }, x => x.Creature.CurrentHp > 4);
        yield return Open("CROSS", Shelter);
    }
    private IEnumerable<EventOption> Shelter(Player p)
    {
        yield return Reward("RAIN", async x =>
        {
            await CreatureCmd.Heal(x.Creature, 8);
            return true;
        }, x => x.Creature.CurrentHp < x.Creature.MaxHp);
        if (Roll(Pilgrimage.Pool(p).Where(c => c.Tags.Contains(ExpansionDaoTags.RenDao))) is { } card)
            yield return Offer("DRAW", card);
    }
}
