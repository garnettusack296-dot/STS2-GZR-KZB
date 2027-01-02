using GZR_KZB.Core;
using GZR_KZB.Recipes;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.RelicPools;
using MegaCrit.Sts2.Core.Runs;
using STS2RitsuLib.Scaffolding.Content;

namespace GZR_KZB.Events;

// No global registration: these enter the solo Fang Yuan act queue only. A
// page owns its offers, including all random rolls. Returning from a native
// picker must not draw a new set or let a stale sibling redeem the old set.
public abstract class RealmEvent(int scene) : ModEventTemplate
{
    public int Scene { get; } = scene;
    internal static RealmEvent[] Catalog() =>
    [
        ModelDb.Event<GzrKzbEventThiefPact>(), ModelDb.Event<GzrKzbEventCloudRaid>(),
        ModelDb.Event<GzrKzbEventMeltingMountain>(), ModelDb.Event<GzrKzbEventFireflyGrass>(),
        ModelDb.Event<GzrKzbEventTrueYang>(), ModelDb.Event<GzrKzbEventFrostPeacock>(),
        ModelDb.Event<GzrKzbEventSuccessionPeak>(), ModelDb.Event<GzrKzbEventEagleNest>(),
        ModelDb.Event<GzrKzbEventStarHall>(), ModelDb.Event<GzrKzbEventDiamondBear>(),
        ModelDb.Event<GzrKzbEventThreeKings>(), ModelDb.Event<GzrKzbEventWindOfAssimilation>(),
        ModelDb.Event<GzrKzbEventMeritObelisk>(), ModelDb.Event<GzrKzbEventRegretSea>(),
        ModelDb.Event<GzrKzbEventMuralLife>(), ModelDb.Event<GzrKzbEventBeanSoldiers>()
    ];
    private bool _resolving;
    private bool _inBattle;
    public sealed override EventAssetProfile AssetProfile =>
        new(InitialPortraitPath: $"res://GZR_KZB/images/events/Journey{Scene:00}.png");
    public sealed override bool IsAllowed(IRunState runState) => RefinementEvents.Eligible(runState) &&
        runState.CurrentActIndex is >= 0 and < 3 && runState.ActFloor >= 2 && runState.Players[0].Creature.IsAlive;
    protected abstract IEnumerable<EventOption> Start(Player p);
    protected sealed override IReadOnlyList<EventOption> GenerateInitialOptions() =>
        Owner is { } p && IsAllowed(p.RunState) ? [.. Start(p), Leave()] : [Leave()];

    private LocString Text(string key) => new("events", $"{Id.Entry}.pages.{key}.description");
    private EventOption Leave() => Choice("LEAVE", _ => End("LEAVE"));
    protected Task End(string key)
    {
        SetEventFinished(Text(key));
        return Task.CompletedTask;
    }
    protected Task Page(string key, IEnumerable<EventOption> choices)
    {
        SetEventState(Text(key), [.. choices, Leave()]);
        return Task.CompletedTask;
    }

    protected EventOption Choice(string key, Func<Player, Task> action, Func<Player, bool>? ready = null,
        params IHoverTip[] tips)
    {
        EventOption? option = null;
        async Task Choose()
        {
            if (_resolving || _inBattle || IsFinished || !CurrentOptions.Contains(option!)) return;
            _resolving = true;
            try
            {
                if (Owner is not { } p || !IsAllowed(p.RunState)) await End("LEAVE");
                else if (ready?.Invoke(p) != false) await action(p);
            }
            finally { _resolving = false; }
        }
        option = new EventOption(this, ready?.Invoke(Owner!) != false ? Choose : null, InitialOptionKey(key),
            disableOnChosen: false, hoverTips: tips);
        return option;
    }

    protected EventOption Reward(string key, Func<Player, Task<bool>> grant, Func<Player, bool>? ready = null,
        params IHoverTip[] tips) => Choice(key, async p =>
    {
        if (await grant(p)) await End(key);
        else if (!IsFinished) SetEventState(Description!, CurrentOptions.ToArray());
    }, ready, tips);

    protected EventOption Open(string key, Func<Player, IEnumerable<EventOption>> page, Func<Player, bool>? ready = null) =>
        Choice(key, p => Page(key, page(p)), ready);

    protected EventOption Gold(string key, int amount) => Reward(key, async p =>
    {
        await PlayerCmd.GainGold(amount, p);
        return true;
    });

    protected static Task PayLife(Player p, int hp) => CreatureCmd.SetCurrentHp(p.Creature, p.Creature.CurrentHp - hp);
    protected static bool Owns(Player p, RelicModel relic) => p.Relics.Any(x => x.Id == relic.Id);
    protected static bool Recipe(RelicModel relic) => relic is ExtensionRecipeRelicBase or Parent.Relics.AbstractRecipeRelic;
    protected static bool CanTake(Player p, RelicModel r) => !Owns(p, r) &&
        (!Recipe(r) || !YellowMarket.IsSpent(p, r) && (r is not ExtensionRecipeRelicBase ext || ext.MeetsRequirements(p)));

    protected static IEnumerable<RelicModel> Scrolls(Player p) => ModelDb.AllRelics
        .Where(r => Recipe(r) && CanTake(p, r)).OrderBy(r => r.Id.Entry, StringComparer.Ordinal);

    protected static IEnumerable<RelicModel> Relics(Player p, RelicRarity rarity) =>
        ModelDb.RelicPool<SharedRelicPool>().GetUnlockedRelics(p.UnlockState)
            .Concat(p.Character.RelicPool.GetUnlockedRelics(p.UnlockState))
            .Where(r => r.Rarity == rarity && !Recipe(r) && r.IsAllowed(p.RunState) && !Owns(p, r))
            .DistinctBy(r => r.Id).OrderBy(r => r.Id.Entry, StringComparer.Ordinal);

    protected static async Task<bool> Give(Player p, RelicModel r)
    {
        if (!CanTake(p, r)) return false;
        return await RelicCmd.Obtain(r.ToMutable(), p) != null;
    }
    protected EventOption Gift<T>(string key, int gold = 0, int hp = 0) where T : RelicModel
    {
        var model = ModelDb.Relic<T>();
        return Reward(key, async p =>
        {
            if (!await Give(p, model)) return false;
            if (gold != 0) await PlayerCmd.LoseGold(gold, p);
            if (hp != 0) await PayLife(p, hp);
            return true;
        }, p => p.Gold >= gold && p.Creature.CurrentHp > hp && CanTake(p, model), [.. HoverTipFactory.FromRelic(model)]);
    }

    protected T? Roll<T>(IEnumerable<T> pool) where T : class
    {
        var all = pool.ToArray();
        return all.Length == 0 ? null : all[Rng.NextInt(all.Length)];
    }
    protected IEnumerable<T> Draw<T>(IEnumerable<T> candidates, int count)
    {
        var pool = candidates.ToList();
        while (pool.Count > 0 && count-- > 0)
        {
            int i = Rng.NextInt(pool.Count);
            yield return pool[i];
            pool.RemoveAt(i);
        }
    }
    protected static string Name(AbstractModel model) => model is CardModel c ? c.Title : ((RelicModel)model).Title.GetFormattedText();
    protected static IHoverTip[] Preview(AbstractModel model) => model is CardModel c
        ? [HoverTipFactory.FromCard(c)] : [.. HoverTipFactory.FromRelic((RelicModel)model)];
    protected EventOption Offer(string key, AbstractModel model, int life = 0)
    {
        var option = Reward(key, async p =>
        {
            var success = model is CardModel c ? await Pilgrimage.Grant(p, c) : await Give(p, (RelicModel)model);
            if (success && life > 0) await PayLife(p, life);
            return success;
        }, p => p.Creature.CurrentHp > life && (model is CardModel c ? Pilgrimage.Pool(p).Any(x => x.Id == c.Id)
            : CanTake(p, (RelicModel)model)), Preview(model));
        option.Description.Add("Loot", Name(model));
        return option;
    }

    protected static bool Mortal(CardModel card) => card is GuZhenRenCardTemplate { Rank: > 0 and < 6 } &&
        card is not (AbstractBenMingGuCard or AbstractGuWuCard or AbstractShaZhaoCard or AbstractXuYingCard or FangWeiGu);
    protected static bool Immortal(CardModel card) => card is GuZhenRenCardTemplate { Rank: >= 6 } &&
        card is not (AbstractBenMingGuCard or AbstractGuWuCard or AbstractShaZhaoCard or AbstractXuYingCard);
    protected static async Task<bool> Remove(Player p, Func<CardModel, bool> valid, int hp = 0)
    {
        var card = (await CardSelectCmd.FromDeckForRemoval(p,
            new CardSelectorPrefs(CardSelectorPrefs.RemoveSelectionPrompt, 1)
            { Cancelable = true, RequireManualConfirmation = true }, c => c.IsRemovable && valid(c))).FirstOrDefault();
        if (card == null || !card.IsRemovable || !valid(card) || !p.Deck.Cards.Contains(card) || p.Creature.CurrentHp <= hp) return false;
        await CardPileCmd.RemoveFromDeck(card, showPreview: false);
        if (p.Deck.Cards.Contains(card)) return false;
        if (hp != 0) await PayLife(p, hp);
        return true;
    }

    // A combat event must be shared from the engine's perspective. This does
    // NOT place it in the globally shuffled shared-event catalogue.
    public sealed override bool IsShared => Scene is 2 or 9;
    protected EventOption Elite(string key, bool aid = false)
    {
        var encounter = Roll(Owner!.RunState.Act.AllEliteEncounters);
        return Choice(key, async p =>
        {
            if (aid) await TrailPacts.Set(p, TrailPacts.LangYaAlly);
            _inBattle = true;
            EnterCombatWithoutExitingEvent(encounter!, [new MegaCrit.Sts2.Core.Rewards.RelicReward(p)],
                shouldResumeAfterCombat: false);
        }, _ => _combatSynchronizer != null && encounter != null);
    }
}
