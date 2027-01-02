using GZR_KZB.Core;
using GZR_KZB.Recipes;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Runs;
using STS2RitsuLib.Scaffolding.Content;

namespace GZR_KZB.Events;

public abstract class TrailEvent(int scene) : ModEventTemplate
{
    public int Scene { get; } = scene;
    private bool _resolving;
    public sealed override EventAssetProfile AssetProfile => new(InitialPortraitPath:
        $"res://GZR_KZB/images/events/Journey{Scene}.png");

    internal static TrailEvent[] Catalog() =>
    [
        ModelDb.Event<GzrKzbEventQingMaoWine>(), ModelDb.Event<GzrKzbEventCaravan>(),
        ModelDb.Event<GzrKzbEventAcademy>(), ModelDb.Event<GzrKzbEventStoneHeap>(),
        ModelDb.Event<GzrKzbEventBroker>(), ModelDb.Event<GzrKzbEventLastWish>(),
        ModelDb.Event<GzrKzbEventFlashSale>(), ModelDb.Event<GzrKzbEventTornRecipe>(),
        ModelDb.Event<GzrKzbEventLifespan>(), ModelDb.Event<GzrKzbEventRealmShard>(),
        ModelDb.Event<GzrKzbEventRuinedAperture>(), ModelDb.Event<GzrKzbEventStrangeGu>(),
        ModelDb.Event<GzrKzbEventWealthGu>(), ModelDb.Event<GzrKzbEventTimeBranch>(),
        ModelDb.Event<GzrKzbEventHairyContest>(), ModelDb.Event<GzrKzbEventGreatLove>()
    ];

    public sealed override bool IsAllowed(IRunState runState) => RefinementEvents.Eligible(runState) &&
        runState.CurrentActIndex is >= 0 and < 3 && runState.ActFloor >= 2 && runState.Players[0].Creature.IsAlive;

    protected sealed override IReadOnlyList<EventOption> GenerateInitialOptions()
    {
        var leave = Choice("LEAVE", _ => Task.FromResult(true));
        return Owner is { } p && IsAllowed(p.RunState) ? [.. Offers(p), leave] : [leave];
    }

    protected abstract IEnumerable<EventOption> Offers(Player p);

    // The option is a one-shot capability. Check actual funds and inventory again
    // on click, and never charge for a cancelled picker or a rejected reward.
    protected EventOption Choice(string key, Func<Player, Task<bool>> grant, Func<Player, bool>? ready = null,
        int gold = 0, int hp = 0, string? page = null, params IHoverTip[] tips)
    {
        EventOption? option = null;
        bool Ready(Player p) => (gold == 0 || p.Gold >= gold) && (hp == 0 || p.Creature.CurrentHp > hp) &&
            (ready == null || ready(p));
        async Task Choose()
        {
            if (_resolving || IsFinished || !CurrentOptions.Contains(option!)) return;
            _resolving = true;
            try
            {
                if (Owner is not { } p || !IsAllowed(p.RunState) || !Ready(p) || !await grant(p))
                {
                    SetEventFinished(PageDescription("LEAVE"));
                    return;
                }
                if (gold > 0) await PlayerCmd.LoseGold(gold, p);
                if (hp > 0) await CreatureCmd.SetCurrentHp(p.Creature, p.Creature.CurrentHp - hp);
                SetEventFinished(PageDescription(page ?? key));
            }
            finally { _resolving = false; }
        }
        return option = new EventOption(this, key == "LEAVE" || Owner is { } owner && Ready(owner) ? Choose : null,
            InitialOptionKey(key), tips);
    }

    protected EventOption Coins(string key, int amount, int hp = 0) => Choice(key, async p =>
    {
        await PlayerCmd.GainGold(amount, p);
        return true;
    }, hp: hp);

    // Reading another option or returning to the room must not advance any
    // stream (including the merchant, ordinary rewards and the other options).
    protected Rng Stream(Player p, string salt) => new(p.RunState.Rng.Seed,
        $"GZR_KZB.trail.{Scene}.{p.RunState.CurrentActIndex}.{p.RunState.ActFloor}.{salt}");

    protected T? Draw<T>(Player p, string salt, IEnumerable<T> choices) where T : class
    {
        var items = choices.ToArray();
        return items.Length == 0 ? null : items[Stream(p, salt).NextInt(items.Length)];
    }

    protected static IEnumerable<CardModel> Mortal(Player p) => Pilgrimage.Pool(p)
        .Where(c => c is GuZhenRenCardTemplate { Rank: > 0 and < 6 });
    protected static IEnumerable<CardModel> Immortal(Player p) => Pilgrimage.Pool(p)
        .Where(c => c is GuZhenRenCardTemplate { Rank: >= 6 });

    protected static IEnumerable<ExtensionRecipeRelicBase> Recipes(Player p) => ExtensionRecipeRegistry.ResolveAll()
        .OfType<ExtensionRecipeRelicBase>().Where(r => r.MeetsRequirements(p) && !YellowMarket.IsSpent(p, r) &&
            p.Relics.All(owned => owned.Id != r.Id)).OrderBy(r => r.Id.Entry, StringComparer.Ordinal);

    protected static async Task<bool> Receive(Player p, RelicModel model)
    {
        if (p.Relics.Any(r => r.Id == model.Id)) return false;
        var gained = await RelicCmd.Obtain(model.ToMutable(), p);
        return gained != null && p.Relics.Contains(gained);
    }

    protected static async Task<CardModel?> Submit(Player p, Func<CardModel, bool> filter)
    {
        var card = (await CardSelectCmd.FromDeckGeneric(p,
            new CardSelectorPrefs(CardSelectorPrefs.UpgradeSelectionPrompt, 1)
                { Cancelable = true, RequireManualConfirmation = true }, filter)).FirstOrDefault();
        return card != null && p.Deck.Cards.Contains(card) && filter(card) ? card : null;
    }

    protected static bool Upgrade(CardModel card)
    {
        CardCmd.Upgrade(card, CardPreviewStyle.EventLayout);
        return card.IsUpgraded;
    }

    // The normal curse path lets curse prevention relics intervene. Never
    // bypass such a refusal and never give slag for a rejected Gu.
    protected static async Task Slag(Player p)
    {
        var curse = p.RunState.CreateCard<Cards.SpentGuMaterial>(p);
        curse.FloorAddedToDeck = p.RunState.TotalFloor;
        var result = await CardPileCmd.Add(curse, PileType.Deck);
        if (curse.Pile == null && p.RunState.ContainsCard(curse)) p.RunState.RemoveCard(curse);
        if (result.success) CardCmd.PreviewCardPileAdd(result, style: CardPreviewStyle.EventLayout);
    }
}
