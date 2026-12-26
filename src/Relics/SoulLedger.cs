using GZR_KZB.Powers;
using GZR_KZB.Cards;
using GZR_KZB.Recipes;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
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
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar(nameof(Sessions), 0)];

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
        // at room entry or in the victory callback. Keep both rewards out of the deck.
        if (!Inherited)
        {
            var available = ExtensionRecipeRegistry.ResolveAll().OfType<ExtensionRecipeRelicBase>()
                .Where(r => r.RewardCard.Tags.Contains(ExpansionDaoTags.HunDao) && !Owner.Relics.Any(old => old.Id == r.Id))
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
        }
        if (Sessions >= 10 && Legacy == 0)
        {
            var spirit = await Choose(context, [ModelDb.Card<BoQingFenHun>(), ModelDb.Card<ZiShanFenHun>(),
                ModelDb.Card<QinBaiShengFenHun>()], "LEGACY");
            Legacy = spirit switch { BoQingFenHun => 1, ZiShanFenHun => 2, QinBaiShengFenHun => 3, _ => 0 };
            if (Legacy == 0) return;
            await GrantLegacy(context);
        }
        if (Sessions < 15 || SoulForm != 0) return;
        var form = await Choose(context, [ModelDb.Card<RenHunGuShou>(), ModelDb.Card<HuangHunTuPo>()], "BREAKTHROUGH");
        SoulForm = form switch { RenHunGuShou => 1, HuangHunTuPo => 2, _ => 0 };
        await GrantForm(context);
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

    internal void Settle(CombatRoom? victory = null)
    {
        if (!Pending || IsMelted) return;
        Pending = false;
        if (SettledThisCombat || Sessions >= 15) return;
        SettledThisCombat = true;
        var room = victory?.CombatState.Encounter?.RoomType ?? Owner.Creature.CombatState?.Encounter?.RoomType;
        Sessions += Sessions >= 6 && room is RoomType.Elite or RoomType.Boss ? 2 : 1;
        Flash();
    }

    public override Task AfterCombatVictory(CombatRoom room)
    {
        // Finishing a fight before your next turn must not punish the player.
        if (Owner.Creature.IsAlive) Settle(room);
        return Task.CompletedTask;
    }
}
