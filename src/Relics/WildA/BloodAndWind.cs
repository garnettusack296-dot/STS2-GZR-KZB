using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Interop.AutoRegistration;

namespace GZR_KZB.Relics;

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class DriedBloodPearl : FieldRelic
{
    protected override string IconFileName => "Wonder10";
    public override RelicRarity Rarity => RelicRarity.Common;

    public override async Task AfterObtained()
    {
        var body = Owner.Creature;
        if (IsMelted || !body.IsAlive) return;
        if (body.CurrentHp > 1)
            await CreatureCmd.Damage(new BlockingPlayerChoiceContext(), body, Math.Min(3, body.CurrentHp - 1),
                ValueProp.Unblockable | ValueProp.Unpowered, body);
        if (body.IsAlive) await CreatureCmd.GainMaxHp(body, 8);
    }
}

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class BloodPoolBrick : FieldRelic
{
    protected override string IconFileName => "Wonder11";
    public override RelicRarity Rarity => RelicRarity.Uncommon;

    public override Task AfterDamageReceived(PlayerChoiceContext context, Creature target, DamageResult result,
        ValueProp props, Creature? dealer, CardModel? cardSource) =>
        PaidBlood(target, result, props, dealer, cardSource) && FirstInTurn() ? Block(4) : Task.CompletedTask;
}

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class BloodSeaUrn : TallyFind
{
    protected override string IconFileName => "Wonder12";
    public override RelicRarity Rarity => RelicRarity.Rare;
    public override async Task AfterDamageReceived(PlayerChoiceContext context, Creature target, DamageResult result,
        ValueProp props, Creature? dealer, CardModel? cardSource)
    {
        if (!PaidBlood(target, result, props, dealer, cardSource)) return;
        var payments = CountPayments(result.UnblockedDamage, 6);
        if (payments <= 0) return;
        Flash();
        await CreatureCmd.Heal(target, 2 * payments);
        if (Active) await Grant<VigorPower>(context, 5 * payments);
    }
}

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class StainedHempCord : FieldRelic
{
    protected override string IconFileName => "Wonder13";
    public override RelicRarity Rarity => RelicRarity.Common;
    private HashSet<Creature>? _kills;
    protected override void ResetFight() => _kills = null;

    // Death can be prevented after a lethal hit, and several targets can die together.
    public override Task AfterDamageGiven(PlayerChoiceContext context, Creature? dealer, DamageResult result,
        ValueProp props, Creature target, CardModel? cardSource)
    {
        if (dealer == Owner.Creature && result.WasTargetKilled && result.Receiver.IsEnemy && Active)
            (_kills ??= []).Add(result.Receiver);
        return Task.CompletedTask;
    }

    public override Task AfterDeath(PlayerChoiceContext context, Creature creature, CardModel? source,
        bool wasRemovalPrevented, float deathAnimLength) => (_kills?.Remove(creature) == true || source?.Owner == Owner) &&
        Fallen(creature, wasRemovalPrevented) && FirstInFight() ? Block(6) : Task.CompletedTask;
}

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class NamelessGrave : FieldRelic
{
    protected override string IconFileName => "Wonder14";
    public override RelicRarity Rarity => RelicRarity.Shop;

    public override Task AfterCombatVictory(CombatRoom room)
    {
        // Both parents persist this field on the permanent Sha Gu. Combat cards
        // have already been cleared by the time the victory callback is sent.
        if (!IsMelted && Owner.Creature.IsAlive && room.RoomType == RoomType.Elite &&
            Owner.Deck.Cards.OfType<ShaGu>().FirstOrDefault() is { } kill)
        {
            kill.PermanentDamageBonus++;
            Flash();
        }
        return Task.CompletedTask;
    }
}

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class KillingStele : FieldRelic
{
    protected override string IconFileName => "Wonder15";
    public override RelicRarity Rarity => RelicRarity.Uncommon;

    public override async Task AfterDeath(PlayerChoiceContext context, Creature creature, CardModel? source,
        bool wasRemovalPrevented, float deathAnimLength)
    {
        if (!Fallen(creature, wasRemovalPrevented) || creature.IsSecondaryEnemy || creature.HasPower<MinionPower>() ||
            !FirstInFight() || Owner.PlayerCombatState is not { } state || state.Hand.Cards.Count >= CardPile.MaxCardsInHand) return;
        var kill = state.DrawPile.Cards.Concat(state.DiscardPile.Cards).OfType<ShaGu>().FirstOrDefault();
        if (kill == null) return;
        await CardPileCmd.Add(kill, PileType.Hand);
        if (kill.Pile == state.Hand) kill.EnergyCost.SetThisTurnOrUntilPlayed(0, reduceOnly: true);
    }
}

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class ReedChime : FieldRelic
{
    protected override string IconFileName => "Wonder16";
    public override RelicRarity Rarity => RelicRarity.Common;

    public override Task AfterShuffle(PlayerChoiceContext context, Player shuffler) =>
        shuffler == Owner && Owner.PlayerCombatState is { DrawPile.IsEmpty: false } && FirstInFight()
            ? CardPileCmd.Draw(context, 1, Owner) : Task.CompletedTask;
}

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class VerdantPlume : FieldRelic
{
    protected override string IconFileName => "Wonder17";
    public override RelicRarity Rarity => RelicRarity.Uncommon;

    public override Task AfterCardDiscarded(PlayerChoiceContext context, CardModel card) =>
        card.Owner == Owner && MyTurn && FirstInTurn() && RandomEnemy() is { } target
            ? CreatureCmd.Damage(context, target, 4, ValueProp.Unpowered, Owner.Creature) : Task.CompletedTask;
}

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class GaleCanopy : FieldRelic
{
    protected override string IconFileName => "Wonder18";
    public override RelicRarity Rarity => RelicRarity.Rare;
    private int _round = -1;
    private int _discarded;
    protected override void ResetFight() => _round = -1;

    public override async Task AfterCardDiscarded(PlayerChoiceContext context, CardModel card)
    {
        if (card.Owner != Owner || !MyTurn) return;
        if (Turn != _round)
        {
            _round = Turn;
            _discarded = 0;
        }
        if (++_discarded != 3) return;
        Flash();
        await PlayerCmd.GainEnergy(1, Owner);
        await Block(5);
    }
}
