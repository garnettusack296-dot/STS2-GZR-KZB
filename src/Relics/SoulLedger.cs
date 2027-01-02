using GZR_KZB.Powers;
using GZR_KZB.Cards;
using GZR_KZB.Recipes;
using GZR_KZB.Shazhao;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves.Runs;
using STS2RitsuLib.Interop.AutoRegistration;

namespace GZR_KZB.Relics;

// Player-owned progression, never part of a shuffled or duplicated combat card.
[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class SoulLedger : ExtensionRelicBase
{
    public override RelicRarity Rarity => RelicRarity.Event;
    public override bool IsAllowedInShops => false;
    protected override bool IsAllowedInternal(IRunState runState) => false;
    public override bool ShowCounter => true;
    public override int DisplayAmount => Sessions;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar(nameof(Sessions), 0), new PathVar()];

    // Read the already-saved choices when the player hovers the ledger, even
    // outside combat. No redundant copy of the selected path in the save.
    private sealed class PathVar() : DynamicVar("ChosenPath", 0)
    {
        public override string ToString()
        {
            if (_owner is not SoulLedger { IsMutable: true } ledger) return "";
            var route = ledger.Legacy switch
            {
                1 => ModelDb.Card<BoQingFenHun>().Title,
                2 => ModelDb.Card<ZiShanFenHun>().Title,
                3 => ModelDb.Card<QinBaiShengFenHun>().Title,
                _ => ""
            };
            var form = ledger.SoulForm switch
            {
                1 => ModelDb.Card<RenHunGuShou>().Title,
                2 => ModelDb.Card<HuangHunTuPo>().Title,
                _ => ""
            };
            return route.Length == 0 ? "" : "\n[gold]" + route + (form.Length == 0 ? "" : " / " + form) + "[/gold]";
        }
    }

    [SavedProperty]
    public int Sessions
    {
        get => DynamicVars[nameof(Sessions)].IntValue;
        set { AssertMutable(); DynamicVars[nameof(Sessions)].BaseValue = Math.Clamp(value, 0, 15); InvokeDisplayAmountChanged(); }
    }

    [SavedProperty] public bool Pending { get; set; }
    [SavedProperty] public bool SettledThisCombat { get; set; }
    [SavedProperty] public bool Inherited { get; set; }
    [SavedProperty] public int Legacy { get; set; } // 1: Bo Qing, 2: Purple Mountain, 3: Qin Bai Sheng
    [SavedProperty] public int SoulForm { get; set; } // 0: unchosen, 1: human, 2: desolate

    public override async Task AfterRoomEntered(AbstractRoom room)
    {
        if (room is not CombatRoom || IsMelted) return;
        Pending = SettledThisCombat = false;
        var opening = Sessions switch { >= 15 => 5, >= 10 => 4, >= 6 => 3, >= 3 => 2, >= 1 => 1, _ => 0 };
        var context = new ThrowingPlayerChoiceContext();
        if (Sessions >= 10) await SoulMarkPower.Gain(context, Owner.Creature, Sessions >= 15 ? 2 : 1, null);
        await SoulPower.Gain(context, Owner.Creature, opening, null);
        if (Sessions >= 10) await GrantLegacy(context);
        if (Sessions == 15) await GrantForm(context);
    }

    public override async Task AfterPlayerTurnStartLate(PlayerChoiceContext context, Player player)
    {
        if (player != Owner || IsMelted || !Owner.Creature.IsAlive || Sessions < 6) return;
        // The engine supplies a synchronized, interactive choice context here, not
        // at room entry or in the victory callback. Preview cards never enter a pile.
        if (!Inherited)
        {
            var available = ExtensionRecipeRegistry.ResolveAll().OfType<ExtensionRecipeRelicBase>()
                .Where(r => r.RewardCard.Tags.Contains(ExpansionDaoTags.HunDao) && !Owner.Relics.Any(old => old.Id == r.Id) &&
                    !Core.YellowMarket.IsSpent(Owner, r))
                .OrderByDescending(r => ExtensionRecipeCraftSystem.CanMatchIngredients(r.Ingredients, Owner.Deck.Cards.ToList(), 0))
                .ThenByDescending(r => Owner.Deck.Cards.Any(r.Ingredients[0].Matches)).ToArray();
            ExtensionRecipeRelicBase? chosen = null;
            if (available.Length > 0)
            {
                var picked = await Choose(context, available.Select(r => r.RewardCard).ToArray(), "INHERIT");
                chosen = available.FirstOrDefault(r => r.RewardCard.Id == picked?.Id);
                if (chosen == null) return;
            }
            Inherited = true;
            if (chosen != null) await RelicCmd.Obtain(chosen.ToMutable(), Owner);
            if (Owner.GetRelic<YouHunZhenChuan>() == null) await RelicCmd.Obtain<YouHunZhenChuan>(Owner);
            if (chosen != null) await OfferTrial(chosen.RewardCard);
        }
        if (Sessions >= 10 && Legacy == 0)
        {
            var spirit = await Choose(context, [ModelDb.Card<BoQingFenHun>(), ModelDb.Card<ZiShanFenHun>(),
                ModelDb.Card<QinBaiShengFenHun>()], "LEGACY");
            Legacy = spirit switch { BoQingFenHun => 1, ZiShanFenHun => 2, QinBaiShengFenHun => 3, _ => 0 };
            if (Legacy == 0) return;
            await GrantLegacy(context);
            // Settlement can itself unlock the choice. The first settlement
            // then preceded the choice and could not yet find a legacy card.
            if (SettledThisCombat) await Teach(context);
        }
        if (Sessions < 15 || SoulForm != 0) return;
        var form = await Choose(context, [ModelDb.Card<RenHunGuShou>(), ModelDb.Card<HuangHunTuPo>()], "BREAKTHROUGH");
        SoulForm = form switch { RenHunGuShou => 1, HuangHunTuPo => 2, _ => 0 };
        await GrantForm(context);
    }

    private async Task OfferTrial(CardModel move)
    {
        if (Owner.Creature.CombatState is not { } combat || Owner.PlayerCombatState is not { } state ||
            CombatManager.Instance.IsOverOrEnding || !Owner.Creature.IsAlive) return;
        // No clone, free play, permanent card or crafted flag. Even a Power goes
        // to Exhaust after its normal effect. Preserve a full opening hand.
        var trial = (ExtensionShaZhaoCardBase)combat.CreateCard(move, Owner);
        trial.IsSoulTrial = true;
        ExhaustingCopy.Mark(trial);
        var full = state.Hand.Cards.Count >= CardPile.MaxCardsInHand;
        await CardPileCmd.AddGeneratedCardToCombat(trial, full ? PileType.Draw : PileType.Hand, Owner,
            full ? CardPilePosition.Top : CardPilePosition.Bottom);
    }

    // A first settlement matters even after cultivation has reached its cap.
    // This is not GrantLegacy: neither rank-nine reunion nor room entry tutors a card.
    internal async Task Teach(PlayerChoiceContext context)
    {
        if (IsMelted || Sessions < 10 || Legacy is < 1 or > 3 || Owner.PlayerCombatState is not { } state ||
            state.Hand.Cards.Count >= CardPile.MaxCardsInHand || !Owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding) return;
        var tag = Legacy switch { 1 => GuZhenRenTags.JianDao, 2 => GuZhenRenTags.ZhiDao, _ => GuZhenRenTags.JinDao };
        var found = state.DrawPile.Cards.FirstOrDefault(c => GuZhenRenTagRules.HasEffectiveTag(c, tag));
        if (found == null)
        {
            await CardPileCmd.Draw(context, 1, Owner);
            return;
        }
        // Taking the real card is not a draw. No shuffling, no X-cost edits.
        await CardPileCmd.Add(found, PileType.Hand);
        if (found.Pile == state.Hand && !found.EnergyCost.CostsX && found.EnergyCost.GetResolved() > 0)
            found.EnergyCost.AddThisTurnOrUntilPlayed(-1, reduceOnly: true);
    }

    internal async Task GrantLegacy(PlayerChoiceContext context)
    {
        if (IsMelted || Sessions < 10) return;
        var owner = Owner.Creature;
        switch (Legacy)
        {
            case 1: await PowerCmd.Apply<JianDaoDaoHenPower>(context, owner, 2, owner, null); break;
            case 2: await PowerCmd.Apply<ZhiDaoDaoHenPower>(context, owner, 1, owner, null); break;
            case 3: await PowerCmd.Apply<JinDaoDaoHenPower>(context, owner, 2, owner, null); break;
        }
    }

    private async Task<CardModel?> Choose(PlayerChoiceContext context, IReadOnlyList<CardModel> cards, string prompt)
    {
        if (Owner.Creature.CombatState is not { } combat || cards.Count == 0) return null;
        // Confirming nothing leaves this milestone pending until the next turn.
        var prefs = new CardSelectorPrefs(new LocString("card_selection", "GZR_KZB_SOUL_" + prompt), 0, 1)
            { RequireManualConfirmation = true, Cancelable = true };
        // The in-combat grid binds its pile widgets to the first card's owner.
        // Canonical recipe/destiny models have no owner. Keep the synchronized
        // ordering, and never put the temporary display cards in any pile.
        var previews = new List<CardModel>(cards.Count);
        try
        {
            foreach (var card in cards) previews.Add(combat.CreateCard(card, Owner));
            var picked = (await CardSelectCmd.FromSimpleGrid(context, previews, Owner, prefs)).FirstOrDefault();
            var index = picked == null ? -1 : previews.IndexOf(picked);
            return index < 0 ? null : cards[index];
        }
        finally
        {
            foreach (var card in previews) combat.RemoveCard(card);
        }
    }

    private async Task GrantForm(PlayerChoiceContext context)
    {
        var body = Owner.Creature;
        if (SoulForm == 1 && !body.HasPower<HumanSoulPower>())
            await PowerCmd.Apply<HumanSoulPower>(context, body, 1, body, null);
        if (SoulForm == 2 && !body.HasPower<DesolateSoulPower>())
            await PowerCmd.Apply<DesolateSoulPower>(context, body, 1, body, null);
    }

    internal bool Settle(CombatRoom? victory = null)
    {
        if (!Pending || IsMelted) return false;
        Pending = false;
        if (SettledThisCombat) return false;
        SettledThisCombat = true;
        var room = victory?.CombatState.Encounter?.RoomType ?? Owner.Creature.CombatState?.Encounter?.RoomType;
        if (Sessions < 15) Sessions += Sessions >= 6 && room is RoomType.Elite or RoomType.Boss ? 2 : 1;
        Flash();
        return true;
    }

    public override Task AfterCombatVictory(CombatRoom room)
    {
        // Finishing a fight before your next turn must not punish the player.
        if (Owner.Creature.IsAlive) Settle(room);
        return Task.CompletedTask;
    }
}
