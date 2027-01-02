using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json;
using GZR_KZB.Cards;
using GZR_KZB.Powers;
using GZR_KZB.Shazhao;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Nodes.Cards.Holders;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Runs;
using STS2RitsuLib.Networking.ManagedActions;

namespace GZR_KZB.Core;

// Targeting lives before the regular CanPlay/SpendResources/OnPlayWrapper sequence.
// Neither opening a pile nor cancelling a drag counts as playing a card.
internal static class UnravelCast
{
    internal readonly record struct Request(uint Source, UnravelKind Kind, uint? Creature, uint? Card, string? Move, int Ceiling);
    private sealed record Cast(UnravelTarget Aim);
    private static readonly ConditionalWeakTable<CardModel, Cast> Active = new();
    private static readonly RitsuLibManagedNetActionDescriptor<Request> Action = new(
        Entry.ModId, "unravel_direct_v1", static x => JsonSerializer.SerializeToUtf8Bytes(x),
        static bytes => JsonSerializer.Deserialize<Request>(bytes), Execute, GameActionType.CombatPlayPhaseOnly);
    private static readonly FieldInfo? BaseCost = AccessTools.Field(typeof(CardEnergyCost), "_base");
    internal static bool Ready { get; private set; }

    internal static void Initialize()
    {
        var patch = new Harmony(Entry.ModId + ".Unravel");
        try
        {
            if (BaseCost?.FieldType != typeof(int)) throw new MissingFieldException("CardEnergyCost._base");
            var start = AccessTools.DeclaredMethod(typeof(NPlayerHand), "StartCardPlay", [typeof(NHandCardHolder), typeof(bool)]);
            if (start?.ReturnType != typeof(void)) throw new MissingMethodException("NPlayerHand.StartCardPlay");
            RitsuLibManagedNetActions.Register(Action);
            patch.Patch(start, prefix: new HarmonyMethod(typeof(UnravelCast), nameof(Begin)));
            Ready = true;
        }
        catch (Exception e)
        {
            patch.UnpatchAll(patch.Id);
            Entry.Logger.Warn($"Unravel targeting unavailable: {e.Message}");
        }
        QianJieSealPower.Install();
    }

    private static bool Begin(NHandCardHolder __0, bool __1)
    {
        if (!UnravelRules.Spell(__0.CardModel)) return true;
        var source = __0.CardModel;
        if (source != null && LocalContext.IsMe(source.Owner) && CanStart(source))
            UnravelSight.Start(source, __1);
        return false;
    }

    private static bool CanCommit(CardModel card) => Ready && UnravelRules.Live(card) &&
        card.Pile?.Type == PileType.Hand && !Active.TryGetValue(card, out _) &&
        card.Owner.PlayerCombatState?.Phase == PlayerTurnPhase.Play;

    internal static bool CanStart(CardModel card) => CanCommit(card) && !CombatManager.Instance.PlayerActionsDisabled;

    internal static bool Healing(SanQiGuiLai card) => Active.TryGetValue(card, out var cast) &&
        cast.Aim.Kind == UnravelKind.QiHeal && cast.Aim.Unit == card.Owner.Creature;

    // Quote the chosen base through the very same local and
    // global modifiers (One, Bellows, free copies). Do not add/remove modifiers or fire
    // EnergyCostChanged while hovering. This scope never crosses an await.
    private static T WithTier<T>(CardModel card, int tier, Func<T> query)
    {
        if (!(card is QianJie && tier < 3 || card is SanQiGuiLai && tier == 4)) return query();
        var cost = card.EnergyCost;
        if (BaseCost?.GetValue(cost) is not int original) throw new MissingFieldException("CardEnergyCost._base");
        BaseCost.SetValue(cost, card is SanQiGuiLai ? original + 1 : Math.Min(original, tier));
        try { return query(); }
        finally { BaseCost.SetValue(cost, original); }
    }

    internal static (int Cost, bool Payable) Quote(CardModel source, int tier) =>
        WithTier(source, tier, () => (RulePricing.Signed(source), source.CanPlay()));

    private static string? MoveId(UnravelTarget aim) => aim.Kind == UnravelKind.Intent ? aim.Unit?.Monster?.NextMove.Id : null;

    internal static bool Submit(CardModel source, UnravelTarget aim)
    {
        var db = NetCombatCardDb.Instance;
        if (!CanStart(source) || !db.TryGetCardId(source, out var id) || !Quote(source, aim.Tier).Payable ||
            !UnravelRules.Options(source).Contains(aim)) return false;
        uint? item = null;
        if (aim.Item != null)
        {
            if (!db.TryGetCardId(aim.Item, out var cardId)) return false;
            item = cardId;
        }
        return RitsuLibManagedNetActions.Request(RunManager.Instance, Action,
            new Request(id, aim.Kind, aim.Unit?.CombatId, item, MoveId(aim), Quote(source, aim.Tier).Cost), source.Owner.NetId);
    }

    private static async Task Execute(RitsuLibManagedNetActionContext<Request> action)
    {
        var db = NetCombatCardDb.Instance;
        var msg = action.Message;
        if (!db.TryGetCard(msg.Source, out var source) || source == null || !UnravelRules.Spell(source) ||
            source.Owner != action.Player || !CanCommit(source)) return;
        CardModel? item = null;
        if (msg.Card is { } id && (!db.TryGetCard(id, out item) || item == null)) return;
        var aim = UnravelRules.Options(source).FirstOrDefault(x => x.Kind == msg.Kind && x.Item == item &&
            x.Unit?.CombatId == msg.Creature && MoveId(x) == msg.Move);
        if (aim == null) return;
        var quote = Quote(source, aim.Tier);
        if (!quote.Payable || quote.Cost > msg.Ceiling) return;
        var choice = await UnravelRules.PickCard(action.PlayerChoiceContext, action.Player, aim);
        if (choice == null || !CanCommit(source) || !UnravelRules.Valid(source, choice) ||
            Quote(source, choice.Tier).Cost > msg.Ceiling || MoveId(choice) != msg.Move) return;
        await Play(action.PlayerChoiceContext, source, choice);
    }

    internal static async Task Play(PlayerChoiceContext context, CardModel source, UnravelTarget aim)
    {
        if (!CanCommit(source) || !UnravelRules.Valid(source, aim) || !Quote(source, aim.Tier).Payable ||
            !Active.TryAdd(source, new Cast(aim))) return;
        try
        {
            // SpendResources reads its amount synchronously, before firing AfterEnergySpent.
            var (energy, stars) = await WithTier(source, aim.Tier, () => source.SpendResources());
            var paid = new ResourceInfo { EnergySpent = energy, EnergyValue = energy, StarsSpent = stars, StarValue = stars };
            await source.OnPlayWrapper(context, aim.Unit, false, paid);
        }
        finally { Active.Remove(source); }
    }

    internal static async Task Resolve(PlayerChoiceContext context, CardPlay play)
    {
        var card = play.Card;
        if (!UnravelRules.Live(card)) return;
        UnravelTarget? aim;
        if (!play.IsAutoPlay && Active.TryGetValue(card, out var cast))
        {
            aim = play.IsFirstInSeries ? cast.Aim : await ReAim(context, card, cast.Aim.Tier);
        }
        else
        {
            // Forced plays cannot choose a hand card, reveal a pile, or wait for local input.
            var options = UnravelRules.Options(card).ToArray();
            aim = options.FirstOrDefault(x => x.Kind == UnravelKind.Intent)
                ?? options.FirstOrDefault(x => x.Kind == UnravelKind.Self && play.Player.Creature.Powers.Any(p => UnravelRules.CanDispel(p, true)))
                ?? options.FirstOrDefault(x => x.Kind == UnravelKind.Enemy);
        }
        if (aim != null) await UnravelRules.Apply(context, play, aim);
    }

    // Replay is free, but an inexpensive first choice must not unlock a higher tier.
    // The snapshot uses combat order, never pixel order or the local client's character.
    private static async Task<UnravelTarget?> ReAim(PlayerChoiceContext context, CardModel source, int tier)
    {
        var player = source.Owner;
        var options = UnravelRules.Options(source).Where(a => source is JieXianGu || a.Tier <= tier).ToArray();
        if (options.Length == 0) return null;
        var sync = RunManager.Instance.PlayerChoiceSynchronizer;
        var id = sync.ReserveChoiceId(player);
        await context.SignalPlayerChoiceBegun(player, PlayerChoiceOptions.None);
        int? index;
        try
        {
            if (LocalContext.IsMe(player) && RunManager.Instance.NetService.Type != NetGameType.Replay)
            {
                index = null;
                try { index = await UnravelSight.Replay(source, options); }
                catch (Exception ex) { Entry.Logger.Warn("Unravel replay cancelled: " + ex.Message); }
                sync.SyncLocalChoice(player, id, PlayerChoiceResult.FromIndex(index));
            }
            else index = (await sync.WaitForRemoteChoice(player, id)).AsIndexOrNull();
        }
        finally { await context.SignalPlayerChoiceEnded(); }
        if (index is not { } selected || selected < 0 || selected >= options.Length || !UnravelRules.Live(source)) return null;
        return await UnravelRules.PickCard(context, player, options[selected]);
    }
}
