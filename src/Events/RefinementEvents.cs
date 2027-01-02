using GZR_KZB.Assets;
using GZR_KZB.Core;
using GZR_KZB.Recipes;
using HarmonyLib;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Runs;
using STS2RitsuLib.Scaffolding.Content;

namespace GZR_KZB.Events;

internal static class RefinementEvents
{
    // ModelDb.Init discovers concrete EventModels in the selected mod assembly. Do NOT
    // use RegisterSharedEvent: GenerateRooms shuffles those before checking IsAllowed,
    // which would change even other characters' seeded encounters and bosses.
    internal static void Initialize()
    {
        var harmony = new Harmony(Entry.ModId + ".RefinementEvents");
        try
        {
            harmony.Patch(AccessTools.Method(typeof(ActModel), nameof(ActModel.GenerateRooms), [typeof(RunState)]),
                postfix: new HarmonyMethod(typeof(RefinementEvents), nameof(Insert)));
        }
        catch (Exception ex)
        {
            Entry.Logger.Warn($"Refinement events disabled: {ex.Message}");
        }
    }

    internal static bool Eligible(IRunState run) => run.GameMode == GameMode.Standard && !run.IsCustomGame &&
        run.Players is [{ Character: FangYuanCharacter }] &&
        RunManager.Instance.NetService?.Type is null or NetGameType.Singleplayer;

    // Each act gets one of two independent events, not an extra map node. Keep all
    // existing events in order; RoomSet.ToSave already saves the resulting Id list.
    private static void Insert(ActModel __instance, RunState __0)
    {
        if (!Eligible(__0)) return;
        int act = __0.Acts.Take(3).ToList().IndexOf(__instance);
        if (act < 0) return;
        var rooms = __instance.GetRoomsDebug();
        if (rooms.eventsVisited != 0 || rooms.events.Count == 0 || rooms.events.Any(e => e is RefinementEvent or PathEvent or RealmEvent or TrailEvent)) return;

        var rng = new Rng(__0.Rng.Seed, $"GZR_KZB.refinement.{act}");
        var pair = Pair(act);
        // Keep the original pair draw AND its absolute slot. All new choices use a
        // different stream; no UpFront or Rewards rolls and no replacement of rooms.
        var slot = rng.NextInt(Math.Min(8, rooms.events.Count + 1));
        EncounterPaths.Insert(rooms, __0, act);
        JourneyDeck.Insert(rooms, __0, act);
        rooms.events.Insert(slot, pair[rng.NextInt(2)]);
    }

    internal static RefinementEvent[] Pair(int act) => act switch
    {
        0 => [ModelDb.Event<GzrKzbEventTwinKiln>(), ModelDb.Event<GzrKzbEventWineJar>()],
        1 => [ModelDb.Event<GzrKzbEventColdSpring>(), ModelDb.Event<GzrKzbEventSlag>()],
        2 => [ModelDb.Event<GzrKzbEventWindMill>(), ModelDb.Event<GzrKzbEventDew>()],
        _ => []
    };
}

// The class names are the native slugged save and localization keys, not RitsuLib
// shared-pool entries. There is no persistent state beyond the game's own event ID.
public abstract class RefinementEvent(int act, string portrait, string fallback) : ModEventTemplate
{
    public sealed override EventAssetProfile AssetProfile => new(InitialPortraitPath:
        ModAssetPaths.CardArtOrPlaceholder(portrait) ?? ModAssetPaths.CardArt(fallback));

    public override bool IsAllowed(IRunState runState) => RefinementEvents.Eligible(runState) &&
        runState.CurrentActIndex == act && runState.ActFloor >= 2 && !runState.Players[0].Creature.IsDead;

    protected sealed override IReadOnlyList<EventOption> GenerateInitialOptions()
    {
        var leave = new EventOption(this, Leave, InitialOptionKey("LEAVE"));
        return Owner is { } p && IsAllowed(p.RunState) ? [.. Offers(p), leave] : [leave];
    }

    protected abstract IEnumerable<EventOption> Offers(Player player);

    private Task Leave()
    {
        if (!IsFinished) SetEventFinished(PageDescription("LEAVE"));
        return Task.CompletedTask;
    }

    protected EventOption Offer(string key, Func<Player, Task<bool>> resolve, int cost = 0,
        Func<Player, bool>? available = null, params IHoverTip[] tips)
    {
        bool Ready(Player p) => p.Gold >= cost && (available?.Invoke(p) ?? true);
        async Task Choose()
        {
            if (IsFinished) return;
            if (Owner is not { } p || !IsAllowed(p.RunState) || !Ready(p) || !await resolve(p))
            {
                await Leave();
                return;
            }
            // Cancellation, refusal by ShouldAddToDeck or a stale target must be free.
            if (cost > 0) await PlayerCmd.LoseGold(cost, p);
            SetEventFinished(PageDescription(key));
        }
        return new EventOption(this, Ready(Owner!) ? Choose : null, InitialOptionKey(key), tips);
    }

    protected EventOption Take<T>(string key, int cost = 0, bool upgraded = false) where T : GuZhenRenCardTemplate
    {
        var model = ModelDb.Card<T>();
        bool Available(Player p) => MainDaoResonanceSystem.IsStandardDroppableCard(model) &&
            model.Rank is > 0 and < 6 && model.IsAllowedInRun(p.RunState) && (!upgraded || model.IsUpgradable);
        async Task<bool> Add(Player p)
        {
            var card = p.RunState.CreateCard(model, p);
            if (upgraded)
            {
                card.UpgradeInternal(silent: true);
                card.FinalizeUpgradeInternal();
                if (card is not GuZhenRenCardTemplate { Rank: > 0 and < 6 }) return false;
            }
            var result = await CardPileCmd.Add(card, PileType.Deck);
            if (!result.success) return false;
            CardCmd.PreviewCardPileAdd(result, style: CardPreviewStyle.EventLayout);
            return true;
        }
        return Offer(key, Add, cost, Available, HoverTipFactory.FromCard(model, upgraded));
    }

    protected EventOption Gold(string key, int amount) => Offer(key, async p =>
    {
        await PlayerCmd.GainGold(amount, p);
        return true;
    });

    protected EventOption Furnace() => Offer("FURNACE", p => FreeFurnace.TryOpen(p), available: FreeFurnace.CanOffer);

    // No vital Gu, killer moves, tokens, special rewards or mortal-to-immortal
    // promotions. Preview a detached clone, then use the parent's normal upgrade path.
    internal static bool CanTemper(CardModel card)
    {
        if (card is not GuZhenRenCardTemplate { Rank: > 0 and < 6 } || !card.IsUpgradable ||
            !MainDaoResonanceSystem.IsStandardDroppableCard(card)) return false;
        var preview = card.CanonicalInstance.ToMutable();
        if (card.IsUpgraded || !preview.IsUpgradable) return false;
        preview.UpgradeInternal(silent: true);
        preview.FinalizeUpgradeInternal();
        return preview is GuZhenRenCardTemplate { Rank: > 0 and < 6 };
    }
}

public sealed class GzrKzbEventTwinKiln() : RefinementEvent(0, "CuiHuoGu", "XiaGu")
{
    protected override IEnumerable<EventOption> Offers(Player player) =>
        [Take<Cards.CuiHuoGu>("FAN"), Take<Cards.WenLuGu>("BANK"), Furnace()];
}

public sealed class GzrKzbEventWineJar() : RefinementEvent(0, "SiWeiJiuChong", "JiuChong")
{
    protected override IEnumerable<EventOption> Offers(Player player) =>
        [Take<Cards.JiuChong>("KEEP"), Take<Cards.SiWeiJiuChong>("BLEND", 25)];
}

public sealed class GzrKzbEventColdSpring() : RefinementEvent(1, "LengCuiGu", "DongGu")
{
    protected override IEnumerable<EventOption> Offers(Player player) =>
    [
        Take<Cards.LengCuiGu>("QUENCH", 20, upgraded: true),
        Offer("SOAK", async p =>
        {
            await CreatureCmd.Heal(p.Creature, 10);
            return true;
        }, available: p => p.Creature.CurrentHp < p.Creature.MaxHp)
    ];

    public override bool IsAllowed(IRunState runState) => base.IsAllowed(runState) &&
        (runState.Players[0].Gold >= 20 || runState.Players[0].Creature.CurrentHp < runState.Players[0].Creature.MaxHp);
}

public sealed class GzrKzbEventSlag() : RefinementEvent(1, "RongCaiGu", "HuangJinSheLiGu")
{
    private static CardModel? Waste(Player p) => p.Deck.Cards.FirstOrDefault(c => c is Cards.SpentGuMaterial && c.IsRemovable);

    protected override IEnumerable<EventOption> Offers(Player player)
    {
        yield return Take<Cards.RongCaiGu>("MELT");
        yield return Gold("SIFT", 42);
        if (Waste(player) != null)
            yield return Offer("CLEAR", async p =>
            {
                if (Waste(p) is not { } card) return false;
                await CardPileCmd.RemoveFromDeck(card, showPreview: false);
                return !p.Deck.Cards.Contains(card);
            }, available: p => Waste(p) != null);
        yield return Furnace();
    }
}

public sealed class GzrKzbEventWindMill() : RefinementEvent(2, "FengMo", "FengHuaGu")
{
    private static bool CanGrind(CardModel card) => card is GuZhenRenCardTemplate { Rank: > 0 and < 6 } &&
        card is not (AbstractBenMingGuCard or AbstractShaZhaoCard) && card.Rarity == CardRarity.Basic &&
        !card.IsUpgraded && card.IsRemovable;

    protected override IEnumerable<EventOption> Offers(Player player) =>
        [Offer("GRIND", Grind, 32, p => p.Deck.Cards.Any(CanGrind)), Gold("GATHER", 35)];

    private static async Task<bool> Grind(Player p)
    {
        var target = (await CardSelectCmd.FromDeckForRemoval(p,
            new CardSelectorPrefs(CardSelectorPrefs.RemoveSelectionPrompt, 1)
            { Cancelable = true, RequireManualConfirmation = true }, CanGrind)).FirstOrDefault();
        if (target == null || p.Gold < 32 || !p.Deck.Cards.Contains(target) || !CanGrind(target)) return false;
        await CardPileCmd.RemoveFromDeck(target, showPreview: false);
        return !p.Deck.Cards.Contains(target);
    }
}

public sealed class GzrKzbEventDew() : RefinementEvent(2, "NingCuiGu", "ChaGu")
{
    protected override IEnumerable<EventOption> Offers(Player player) =>
        [Offer("TEMPER", Temper, 28, p => p.Deck.Cards.Any(CanTemper)), Take<Cards.NingCuiGu>("BOTTLE")];

    private static async Task<bool> Temper(Player p)
    {
        var target = (await CardSelectCmd.FromDeckGeneric(p,
            new CardSelectorPrefs(CardSelectorPrefs.UpgradeSelectionPrompt, 1)
            { Cancelable = true, RequireManualConfirmation = true }, CanTemper)).FirstOrDefault();
        if (target == null || p.Gold < 28 || !p.Deck.Cards.Contains(target) || !CanTemper(target)) return false;
        CardCmd.Upgrade(target, CardPreviewStyle.EventLayout);
        return target.IsUpgraded;
    }
}
