using GZR_KZB.Assets;
using GZR_KZB.Core;
using GZR_KZB.Recipes;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using STS2RitsuLib.Scaffolding.Content;

namespace GZR_KZB.Events;

internal static class EncounterPaths
{
    // Rooms for all acts are generated before the player's rank is known. The
    // native cursor checks IsAllowed and VisitedEventIds when it reaches a slot.
    internal static IEnumerable<PathEvent> Candidates(int act)
    {
        if (act is 0 or 1) yield return ModelDb.Event<GzrKzbEventRetreat>();
        if (act is 1 or 2)
        {
            yield return ModelDb.Event<GzrKzbEventBlessedLand>();
            yield return ModelDb.Event<GzrKzbEventTribulation>();
        }
        // Append after the old slot draws. Use the native visited-ID guard so
        // a missed event can return in the following act, but a taken one cannot.
        if (act is 0 or 1) yield return ModelDb.Event<GzrKzbEventQiTide>();
        if (act is 1 or 2) yield return ModelDb.Event<GzrKzbEventQiEcho>();
        // The middle act already has all five early slots reserved. Append the
        // fruit only in acts one and three, keeping the existing slot draws.
        if (act is 0 or 2) yield return ModelDb.Event<GzrKzbEventQiHarvest>();
    }

    internal static void Insert(RoomSet rooms, RunState run, int act)
    {
        var rng = new Rng(run.Rng.Seed, $"GZR_KZB.paths.{act}");
        var events = Candidates(act).ToArray();
        var slots = Enumerable.Range(0, Math.Min(5, rooms.events.Count + events.Length)).ToList();
        var picked = new List<(int Slot, PathEvent Event)>();
        foreach (var ev in events)
        {
            var index = rng.NextInt(slots.Count);
            picked.Add((slots[index], ev));
            slots.RemoveAt(index);
        }
        foreach (var (slot, ev) in picked.OrderBy(item => item.Slot)) rooms.events.Insert(slot, ev);
    }

    // A separate canonical ID: visiting a natural blessed land cannot consume
    // the paid lead, and changing apertures between shop and '?' cannot void it.
    internal static EventModel ForRumor(Player p) => ModelDb.Event<GzrKzbEventTreasureMap>();

    internal static bool Here(Player p) => Pilgrimage.Solo(p) && p.Creature.IsAlive &&
        p.RunState.CurrentActIndex is >= 0 and < 3 && p.RunState.ActFloor >= 2 && !CombatManager.Instance.IsInProgress;

    // Both workshop editions save the same three public properties. Do not
    // synthesize combat wins, replace an aperture, or advance an immortal's XP.
    private const int Gathering = 0, Pending = 1, Countdown = 2;
    private static Parent.Relics.AbstractKongQiaoRelic? Aperture(Player p) =>
        Here(p) && p.GetRelic<Parent.Relics.ShenBuZhi>() == null && p.GetRelic<Parent.Relics.XianTaiGu>() == null
            ? p.GetRelic<Parent.Relics.AbstractKongQiaoRelic>() : null;

    internal static int Remaining(Player p)
    {
        if (Aperture(p) is not { Rank: >= 1 and <= 5, TribulationState: Gathering, BattlesToNextTribulation: 0 } a ||
            a.Xp >= a.Rank) return 0;
        // KongQiao1..5 require 1..5 XP respectively. The last five points
        // only prepare ascension; even a paid retreat stops at that threshold.
        return 15 - a.Rank * (a.Rank - 1) / 2 - a.Xp;
    }

    internal static bool CanTrain(Player p, bool intensive) => Remaining(p) > (intensive ? 2 : 0) &&
        (!intensive || p.Creature.CurrentHp > 6);

    internal static async Task<bool> Train(Player p, bool intensive)
    {
        if (!CanTrain(p, intensive) || Aperture(p) is not { } a) return false;
        a.Xp += Math.Min(Remaining(p), intensive ? 4 : 2);
        // Only the parent's own threshold handler knows how to carry overflow,
        // synchronize Vital Gu and preserve rank perks. No global room hooks.
        if (a.Rank < 5 && a.Xp >= a.Rank)
            await a.AfterRoomEntered(p.RunState.CurrentRoom ?? new EventRoom(ModelDb.Event<GzrKzbEventRetreat>()));
        if (Aperture(p) is { Rank: 5, Xp: 5, TribulationState: Gathering } full)
            full.TribulationState = Pending;
        if (intensive) await CreatureCmd.SetCurrentHp(p.Creature, p.Creature.CurrentHp - 6);
        return true;
    }

    internal static bool CanInvite(Player p)
    {
        if (Aperture(p) is not (Parent.Relics.XianQiao6 or Parent.Relics.XianQiao7 or Parent.Relics.XianQiao8)
            or not { TribulationState: Countdown, BattlesToNextTribulation: 1 or 2, Xp: 0 or 1 }) return false;
        // Never make the optional Heavenly Court fight the only possible target.
        // A natural '?' precedes the act boss; reject post-boss detours as well.
        return p.RunState.CurrentActIndex < 2 || p.RunState.Act.GetRoomsDebug().bossEncountersVisited == 0;
    }

    internal static bool Invite(Player p)
    {
        if (!CanInvite(p) || Aperture(p) is not { } a) return false;
        a.BattlesToNextTribulation = 0;
        a.TribulationState = Pending;
        return true;
    }

    internal static bool Knows(Player p, string path) => ModSettingsPage.ResolvePath(path) is { } tag &&
        (Pilgrimage.Primary(p).Contains(tag) || p.Deck.Cards.Count(c =>
            c is GuZhenRenCardTemplate and not AbstractGuWuCard and not AbstractXuYingCard and not FangWeiGu &&
            MainDaoResonanceSystem.IsStandardDroppableCard(c) && !MainDaoResonanceSystem.IsPermanentMeal(c) &&
            c.Tags.Contains(tag)) >= 2);
}

// Event-local state only. The option instance, not its string key, is the
// capability to advance the current page. Late sibling callbacks do nothing.
public abstract class PathEvent(string portrait) : ModEventTemplate
{
    private bool _resolving;
    private string _page = "INITIAL";
    protected virtual string TextRoot => Id.Entry;
    public sealed override EventAssetProfile AssetProfile => new(InitialPortraitPath: ModAssetPaths.CardArt(portrait));
    public sealed override bool IsAllowed(IRunState runState) => RefinementEvents.Eligible(runState) &&
        runState.CurrentActIndex is >= 0 and < 3 && runState.Players[0].Creature.IsAlive &&
        (this is GzrKzbEventTreasureMap || runState.ActFloor >= 2) && Available(runState.Players[0]);
    protected abstract bool Available(Player p);
    protected abstract IEnumerable<EventOption> Start(Player p);
    protected sealed override IReadOnlyList<EventOption> GenerateInitialOptions() =>
        Owner is { } p && IsAllowed(p.RunState) ? [.. Start(p), Leave()] : [Leave()];

    private LocString Text(string page) => new("events", $"{TextRoot}.pages.{page}.description");
    private EventOption Leave() => Choice("LEAVE", _ => End("LEAVE"));
    private Task End(string key)
    {
        SetEventFinished(Text(key));
        return Task.CompletedTask;
    }

    private EventOption Choice(string key, Func<Player, Task> resolve, Func<Player, bool>? ready = null,
        params IHoverTip[] tips)
    {
        EventOption? option = null;
        bool Ready(Player p) => ready?.Invoke(p) ?? true;
        async Task Choose()
        {
            if (_resolving || IsFinished || !CurrentOptions.Contains(option!)) return;
            _resolving = true;
            try
            {
                if (Owner is not { } p || !IsAllowed(p.RunState) || !Ready(p)) await End("LEAVE");
                else await resolve(p);
            }
            finally { _resolving = false; }
        }
        var page = key == "LEAVE" ? "INITIAL" : _page;
        return option = new EventOption(this, Ready(Owner!) ? Choose : null, $"{TextRoot}.pages.{page}.options.{key}", tips);
    }

    protected EventOption Open(string key, Func<Player, IEnumerable<EventOption>> next, Func<Player, bool>? ready = null) =>
        Choice(key, p =>
        {
            _page = key;
            SetEventState(Text(key), [.. next(p), Leave()]);
            return Task.CompletedTask;
        }, ready);

    protected EventOption Reward(string key, Func<Player, Task<bool>> resolve, Func<Player, bool>? ready = null,
        params IHoverTip[] tips) => Choice(key, async p => await End(await resolve(p) ? key : "LEAVE"), ready, tips);
}

public sealed class GzrKzbEventRetreat() : PathEvent("QingTongSheLiGu")
{
    protected override bool Available(Player p) => EncounterPaths.CanTrain(p, false);

    protected override IEnumerable<EventOption> Start(Player p)
    {
        var remaining = EncounterPaths.Remaining(p);
        var calm = Reward("CALM", player => EncounterPaths.Train(player, false));
        calm.Description.Add("Xp", Math.Min(remaining, 2));
        yield return calm;
        var push = Reward("PUSH", player => EncounterPaths.Train(player, true), player => EncounterPaths.CanTrain(player, true));
        push.Description.Add("Xp", Math.Min(remaining, 4));
        yield return push;
        var pool = Pilgrimage.Pool(p).Where(c => c is GuZhenRenCardTemplate { Rank: > 0 and < 6, Rarity: CardRarity.Common }).ToList();
        if (pool.Count == 0) yield break;
        var card = pool[Rng.NextInt(pool.Count)];
        var take = Reward("TAKE", player => Pilgrimage.Grant(player, card), null, HoverTipFactory.FromCard(card, false));
        take.Description.Add("Gu", card.Title);
        yield return take;
    }
}

public sealed class GzrKzbEventTribulation() : PathEvent("LeiLian")
{
    protected override bool Available(Player p) => EncounterPaths.CanInvite(p);
    protected override IEnumerable<EventOption> Start(Player p)
    {
        var invite = Reward("INVITE", player => Task.FromResult(EncounterPaths.Invite(player)));
        invite.Description.Add("Battles", p.GetRelic<Parent.Relics.AbstractKongQiaoRelic>()!.BattlesToNextTribulation);
        yield return invite;
        yield return Reward("REST", async player =>
        {
            await CreatureCmd.Heal(player.Creature, 10);
            return true;
        }, player => player.Creature.CurrentHp < player.Creature.MaxHp);
    }
}

public sealed class GzrKzbEventBlessedLand() : InheritanceEvent("JiangShanRuGu")
{
    protected override bool Available(Player p) => Pilgrimage.Solo(p) && Pilgrimage.Rank(p) >= 6;
}

public sealed class GzrKzbEventTreasureMap() : InheritanceEvent("JinXiuShiHeGu")
{
    protected override bool Available(Player p) => Pilgrimage.Solo(p);
}

public abstract class InheritanceEvent(string portrait) : PathEvent(portrait)
{
    // The paid and natural entrances have their own ID/title/intro. All the
    // land spirit's dialogue and prices after finding the seal are shared.
    protected sealed override string TextRoot => ModelDb.Event<GzrKzbEventBlessedLand>().Id.Entry;
    private static bool CanBreak(Player p) => p.Creature.CurrentHp > 7;
    private static bool Knows(Player p, string path) => EncounterPaths.Knows(p, path);

    protected sealed override IEnumerable<EventOption> Start(Player p) =>
        [Open("SCOUT", Scout), Open("BREAK", Break, CanBreak)];

    private IEnumerable<EventOption> Scout(Player p) =>
    [
        Reward("CACHE", player => Gold(player, 42)),
        Open("MIND", Mind, player => Knows(player, "wisdom") || Knows(player, "theft")),
        Open("WORK", Work, player => Knows(player, "strength") || Knows(player, "refine") || Knows(player, "enslavement"))
    ];

    private IEnumerable<EventOption> Mind(Player p) =>
    [
        CardsOf(p, "WISDOM", "wisdom"),
        Reward("THEFT", player => Gold(player, 78), player => Knows(player, "theft"))
    ];

    private IEnumerable<EventOption> Work(Player p) =>
    [
        Reward("STRENGTH", async player =>
        {
            await CreatureCmd.GainMaxHp(player.Creature, 4);
            return true;
        }, player => Knows(player, "strength")),
        Reward("REFINE", player => FreeFurnace.TryOpen(player, boost: true),
            player => Knows(player, "refine") && FreeFurnace.CanOffer(player)),
        CardsOf(p, "BEAST", "enslavement")
    ];

    private IEnumerable<EventOption> Break(Player p) =>
    [
        CardsOf(p, "RARE", null),
        Reward("VAULT", async player =>
        {
            await CreatureCmd.SetCurrentHp(player.Creature, player.Creature.CurrentHp - 7);
            return await Gold(player, 95);
        }, CanBreak)
    ];

    private static async Task<bool> Gold(Player player, int amount)
    {
        await PlayerCmd.GainGold(amount, player);
        return true;
    }

    private EventOption CardsOf(Player p, string key, string? path)
    {
        bool Allowed(Player player, CardModel card) =>
            (Pilgrimage.Rank(player) >= 6 || card is GuZhenRenCardTemplate { Rank: < 6 }) &&
            (path == null ? card.Rarity == CardRarity.Rare : ModSettingsPage.ResolvePath(path) is { } tag && card.Tags.Contains(tag));
        var candidates = Pilgrimage.Pool(p).Where(c => Allowed(p, c)).ToList();
        var choices = new List<CardModel>();
        while (choices.Count < 3 && candidates.Count != 0)
        {
            var i = Rng.NextInt(candidates.Count);
            choices.Add(candidates[i]);
            candidates.RemoveAt(i);
        }
        bool Ready(Player player) => choices.Count > 0 && (path == null ? CanBreak(player) : Knows(player, path));
        return Reward(key, async player =>
        {
            var card = await Pilgrimage.Pick(new BlockingPlayerChoiceContext(), player, choices, "GZR_KZB_INHERITANCE");
            if (card == null || !IsAllowed(player.RunState) || !Ready(player) || !Allowed(player, card) ||
                !await Pilgrimage.Grant(player, card)) return false;
            if (path == null) await CreatureCmd.SetCurrentHp(player.Creature, player.Creature.CurrentHp - 7);
            return true;
        }, Ready);
    }
}
