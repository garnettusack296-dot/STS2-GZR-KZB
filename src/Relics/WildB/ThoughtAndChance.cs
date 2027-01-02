using GZR_KZB.Cards;
using GZR_KZB.Powers;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using STS2RitsuLib.Interop.AutoRegistration;

namespace GZR_KZB.Relics;

// Use the first deal rather than room entry: the combat piles, followers and
// current player must all exist. Extra turns or a second deal cannot pay twice.
public abstract class OpeningFind : FieldRelic
{
    public sealed override Task BeforeHandDraw(Player player, PlayerChoiceContext context, ICombatState combat) =>
        player == Owner && Turn == 1 && Owner.Creature.CombatState == combat && Ready && FirstInFight()
            ? Open(context) : Task.CompletedTask;

    protected virtual bool Ready => true;
    protected abstract Task Open(PlayerChoiceContext context);
}

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class BlankBambooSlip : OpeningFind
{
    protected override string IconFileName => "Wonder31";
    public override RelicRarity Rarity => RelicRarity.Common;
    protected override Task Open(PlayerChoiceContext context) => Grant<NianPower>(context, 2);
}

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class PurpleMountainRecord : FieldRelic
{
    protected override string IconFileName => "Wonder32";
    public override RelicRarity Rarity => RelicRarity.Uncommon;
    private int _turn;
    private CardType? _last;

    protected override void ResetFight() => _last = null;

    public override Task AfterCardPlayed(PlayerChoiceContext context, CardPlay play)
    {
        if (!MyTurn || play.Player != Owner) return Task.CompletedTask;
        var previous = _turn == Turn ? _last : null;
        _turn = Turn;
        _last = play.Card.Type is CardType.Attack or CardType.Skill &&
            GuZhenRenTagRules.HasEffectiveTag(play.Card, GuZhenRenTags.ZhiDao) ? play.Card.Type : null;
        return previous != null && _last != null && previous != _last && FirstInTurn()
            ? Grant<YiPower>(context, 1) : Task.CompletedTask;
    }
}

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class ConstellationBoard : FieldRelic
{
    protected override string IconFileName => "Wonder33";
    public override RelicRarity Rarity => RelicRarity.Rare;
    private int _turn, _skills;
    protected override void ResetFight() => _skills = 0;

    public override async Task AfterCardPlayed(PlayerChoiceContext context, CardPlay play)
    {
        if (!MyTurn || play.Player != Owner || play.Card.Type != CardType.Skill) return;
        if (_turn != Turn) { _skills = 0; _turn = Turn; }
        if (++_skills != 3 || Owner.PlayerCombatState is not { } state || state.Hand.Cards.Count >= CardPile.MaxCardsInHand) return;
        var options = state.DrawPile.Cards.Take(3).ToArray();
        if (options.Length == 0) return;
        Flash();
        var prefs = new CardSelectorPrefs(new LocString("relics", Id.Entry + ".title"), 1);
        var pick = options.Length == 1 ? options[0] :
            (await CardSelectCmd.FromSimpleGrid(context, options, Owner, prefs)).FirstOrDefault();
        if (pick != null && options.Contains(pick) && MyTurn && Owner.PlayerCombatState == state &&
            state.DrawPile.Cards.Take(3).SequenceEqual(options) && state.Hand.Cards.Count < CardPile.MaxCardsInHand)
            await CardPileCmd.Add(pick, PileType.Hand);
    }
}

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class FrayedPurse : FieldRelic
{
    protected override string IconFileName => "Wonder34";
    public override RelicRarity Rarity => RelicRarity.Common;
    public override bool HasUponPickupEffect => true;
    public override Task AfterObtained() => PlayerCmd.GainGold(23, Owner);
}

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class CutpurseGlove : FieldRelic
{
    protected override string IconFileName => "Wonder35";
    public override RelicRarity Rarity => RelicRarity.Common;
    internal Task AfterTheft() => FirstInFight() ? Block(5) : Task.CompletedTask;
}

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class InvisiblePocket : FieldRelic
{
    protected override string IconFileName => "Wonder36";
    public override RelicRarity Rarity => RelicRarity.Shop;

    // Add another move, not another Snatch. Do not alter the victim's intent twice.
    public override async Task AfterCardGeneratedForCombat(CardModel card, Player? creator)
    {
        if (creator != Owner || card is not StolenMove || card.Owner != Owner ||
            Owner.Creature.CombatState is not { } combat || !FirstInFight()) return;
        CardModel other = card switch
        {
            StolenGuard => combat.CreateCard<StolenEdge>(Owner),
            StolenEdge => combat.CreateCard<StolenStrike>(Owner),
            _ => combat.CreateCard<StolenGuard>(Owner)
        };
        await CardPileCmd.AddGeneratedCardToCombat(other, PileType.Hand, Owner);
    }
}

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class HalfRedThread : OpeningFind
{
    protected override string IconFileName => "Wonder37";
    public override RelicRarity Rarity => RelicRarity.Common;
    protected override Task Open(PlayerChoiceContext context) => Owner.RunState.Rng.CombatCardSelection.NextFloat() < .5f
        ? Grant<StoredLuckPower>(context, 1) : Task.CompletedTask;
}

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class FoxtailGrass : FieldRelic
{
    protected override string IconFileName => "Wonder38";
    public override RelicRarity Rarity => RelicRarity.Uncommon;
    private int _misses;
    protected override void ResetFight() => _misses = 0;

    internal async Task Miss(PlayerChoiceContext context)
    {
        if (!Active || _misses >= 2) return;
        _misses++;
        Flash();
        await Grant<StoredLuckPower>(context, 1);
        LuckRoll.RefreshHand(Owner);
    }
}

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class GiantSunDiceCup : FieldRelic
{
    protected override string IconFileName => "Wonder39";
    public override RelicRarity Rarity => RelicRarity.Rare;
    internal Task Jackpot() => FirstInTurn() ? PlayerCmd.GainEnergy(1, Owner) : Task.CompletedTask;
}
