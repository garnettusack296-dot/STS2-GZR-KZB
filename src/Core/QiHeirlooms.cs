using System.Runtime.CompilerServices;
using GZR_KZB.Relics;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;

namespace GZR_KZB.Core;

internal static class QiHeirlooms
{
    private sealed class Ledger
    {
        internal int IronTurn, InhaleTurn, HideTurn;
        internal bool Bloomed;
        internal CardModel? Hidden;
    }

    private static readonly ConditionalWeakTable<PlayerCombatState, Ledger> Accounts = new();

    private static bool Live(Player p) => p.PlayerCombatState != null && p.Creature.IsAlive &&
        CombatManager.Instance is { IsInProgress: true, IsOverOrEnding: false };

    internal static async Task Arrive(PlayerChoiceContext ctx, Player player, IReadOnlyList<CardModel> cards)
    {
        if (!Live(player) || cards.Count == 0) return;
        var state = player.PlayerCombatState!;
        var book = Accounts.GetOrCreateValue(state);
        // Record both triggers before the first command can cause nested movement.
        var iron = player.GetRelic<QiIron>();
        var orchid = player.GetRelic<QiOrchid>();
        bool block = iron is { IsMelted: false } && book.IronTurn != state.TurnNumber && cards.Any(c => c.Type == CardType.Skill);
        bool bloom = orchid is { IsMelted: false } && !book.Bloomed && QiSea.Count(player) >= 8;
        if (block) book.IronTurn = state.TurnNumber;
        if (bloom) book.Bloomed = true;
        if (block)
        {
            iron!.Flash();
            await CreatureCmd.GainBlock(player.Creature, 4, ValueProp.Unpowered, null);
        }
        if (bloom && Live(player) && player.PlayerCombatState == state && player.Creature.CurrentHp < player.Creature.MaxHp)
        {
            orchid!.Flash();
            await CreatureCmd.Heal(player.Creature, 3);
        }
    }

    internal static void Inhaled(Player player, int count)
    {
        if (!Live(player) || player.GetRelic<QiDragon>() is not { IsMelted: false } dragon) return;
        var state = player.PlayerCombatState!;
        var book = Accounts.GetOrCreateValue(state);
        if (book.InhaleTurn == state.TurnNumber) return;
        book.InhaleTurn = state.TurnNumber;
        if (count != 0) return;
        QiSea.Grant(player, 1);
        dragon.Flash();
    }

    internal static async Task Vent(PlayerChoiceContext ctx, Player player, int count)
    {
        if (count < 5 || !Live(player) || player.GetRelic<QiLion>() is not { IsMelted: false } lion) return;
        lion.Flash();
        await PowerCmd.Apply<StrengthPower>(ctx, player.Creature, 1, player.Creature, null);
    }

    internal static async Task<CardModel?> Choose(PlayerChoiceContext ctx, Player p, IReadOnlyList<CardModel> cards, string key)
    {
        var prefs = new CardSelectorPrefs(new LocString("card_selection", "GZR_KZB_QI_" + key), 0, 1) { Cancelable = true };
        var result = (await CardSelectCmd.FromSimpleGrid(ctx, cards, p, prefs)).ToArray();
        return result is [var card] && card.Owner == p && cards.Contains(card) ? card : null;
    }

    internal static bool CanHide(Player p) => Live(p) && p.GetRelic<QiScale>() is { IsMelted: false } &&
        p.Creature.CombatState?.CurrentSide == CombatSide.Player &&
        p.PlayerCombatState is { Phase: PlayerTurnPhase.Play, Hand.IsEmpty: false } s &&
        (!Accounts.TryGetValue(s, out var book) || book.HideTurn != s.TurnNumber);

    internal static async Task Hide(PlayerChoiceContext ctx, Player p)
    {
        if (!CanHide(p)) return;
        var s = p.PlayerCombatState!;
        int turn = s.TurnNumber;
        var card = await Choose(ctx, p, s.Hand.Cards.ToArray(), "HIDE");
        if (card == null || card.Pile != s.Hand || p.PlayerCombatState != s || turn != s.TurnNumber || !CanHide(p)) return;
        var book = Accounts.GetOrCreateValue(s);
        book.HideTurn = turn;
        book.Hidden = card;
        p.GetRelic<QiScale>()!.Flash();
        await QiSea.Swallow(ctx, p, [card]);
    }

    // A card that left and re-entered during the same turn is no longer hidden.
    internal static void Moved(Player p, CardModel card)
    {
        if (p.PlayerCombatState is { } s && Accounts.TryGetValue(s, out var book) &&
            book.Hidden == card && !QiSea.Held(p).Contains(card)) book.Hidden = null;
    }

    internal static void ForgetHidden(Player p)
    {
        if (p.PlayerCombatState is { } s && Accounts.TryGetValue(s, out var book)) book.Hidden = null;
    }

    internal static async Task Retrieve(Player p)
    {
        if (!Live(p) || p.PlayerCombatState is not { } s || !Accounts.TryGetValue(s, out var book) ||
            book.Hidden is not { } card || s.TurnNumber <= book.HideTurn) return;
        book.Hidden = null;
        if (s.TurnNumber != book.HideTurn + 1 || s.Hand.Cards.Count >= CardPile.MaxCardsInHand ||
            !QiSea.Held(p).Contains(card) || p.GetRelic<QiScale>() is not { IsMelted: false } scale) return;
        await CardPileCmd.Add(card, PileType.Hand);
        if (card.Pile != s.Hand) return;
        if (Discountable(card)) card.EnergyCost.SetThisTurnOrUntilPlayed(0, reduceOnly: true);
        scale.Flash();
    }

    internal static bool Discountable(CardModel card) => card.Type is CardType.Attack or CardType.Skill &&
        card is not (AbstractShaZhaoCard or AbstractBenMingGuCard) && !card.EnergyCost.CostsX &&
        card.EnergyCost.Canonical is >= 0 and <= 2 && card.EnergyCost.GetResolved() is >= 0 and <= 2;
}
