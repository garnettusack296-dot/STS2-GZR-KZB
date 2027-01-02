using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Commands.Builders;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Interop.AutoRegistration;

namespace GZR_KZB.Relics;

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class AzureOxHorn : FieldRelic
{
    protected override string IconFileName => "Wonder01";
    public override RelicRarity Rarity => RelicRarity.Common;
    public override Task AfterPlayerTurnStart(PlayerChoiceContext context, Player player) =>
        player == Owner && Turn == 1 && FirstInFight() ? Grant<OxHornPower>(context, 2) : Task.CompletedTask;
}

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class StonePadlock : TallyFind
{
    protected override string IconFileName => "Wonder02";
    public override RelicRarity Rarity => RelicRarity.Uncommon;
    public override Task AfterCardPlayed(PlayerChoiceContext context, CardPlay play)
    {
        if (play.Player != Owner || !play.IsFirstInSeries || play.Card.Type != CardType.Attack ||
            play.Resources.EnergySpent < 2 || !Active || CountPayments(1, 5) == 0) return Task.CompletedTask;
        Flash();
        return Grant<StrengthPower>(context, 1);
    }
}

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class TyrantBracer : FieldRelic
{
    protected override string IconFileName => "Wonder03";
    public override RelicRarity Rarity => RelicRarity.Rare;
    private int _armed = -1;
    protected override void ResetFight() => _armed = -1;

    // Count resolved waves, not targets or card text. A separate, unpowered follow-up
    // cannot multiply Strength again or be mistaken for another multi-hit card.
    public override async Task AfterAttack(PlayerChoiceContext context, AttackCommand command)
    {
        if (command.Attacker != Owner.Creature || command.ModelSource is not CardModel { Type: CardType.Attack } card ||
            card.Owner != Owner || !MyTurn) return;
        var waves = command.Results.Take(2).Count();
        if (waves > 1 && GuZhenRenTagRules.HasEffectiveTag(card, GuZhenRenTags.LiDao) && FirstInTurn())
            _armed = Turn;
        if (_armed != Turn || waves != 1 || command.SingleTarget is not { IsEnemy: true } target) return;
        _armed = -1;
        var damage = Math.Min(20, Owner.Creature.GetPowerAmount<StrengthPower>());
        if (damage <= 0 || !target.IsAlive) return;
        Flash();
        await CreatureCmd.Damage(context, target, damage, ValueProp.Unpowered, Owner.Creature);
    }
}

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class SwordHone : FieldRelic
{
    protected override string IconFileName => "Wonder04";
    public override RelicRarity Rarity => RelicRarity.Common;

    public override Task AfterPowerAmountChanged(PlayerChoiceContext context, PowerModel power, decimal amount,
        Creature? applier, CardModel? cardSource) => power is JianHenPower && amount > 0 && applier == Owner.Creature &&
        power.Owner is { IsEnemy: true, IsAlive: true } target && FirstInFight()
            ? PowerCmd.Apply<JianHenPower>(context, target, 2, Owner.Creature, null) : Task.CompletedTask;
}

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class HiddenSwordCase : FieldRelic
{
    protected override string IconFileName => "Wonder05";
    public override RelicRarity Rarity => RelicRarity.Uncommon;

    public override Task BeforeSideTurnEnd(PlayerChoiceContext context, CombatSide side, IEnumerable<Creature> participants)
    {
        if (side == CombatSide.Player && participants.Contains(Owner.Creature) && Active &&
            Owner.PlayerCombatState!.Hand.Cards.FirstOrDefault(c => c.Type == CardType.Attack &&
                GuZhenRenTagRules.HasEffectiveTag(c, GuZhenRenTags.JianDao)) is { ShouldRetainThisTurn: false } sword)
        {
            sword.GiveSingleTurnRetain();
            Flash();
        }
        return Task.CompletedTask;
    }
}

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class BoQingShard : FieldRelic
{
    protected override string IconFileName => "Wonder06";
    public override RelicRarity Rarity => RelicRarity.Shop;

    public override async Task AfterDeath(PlayerChoiceContext context, Creature creature, CardModel? source,
        bool wasRemovalPrevented, float deathAnimLength)
    {
        if (!Fallen(creature, wasRemovalPrevented) || !Active) return;
        var marks = Math.Min(5, creature.GetPowerAmount<JianHenPower>());
        if (marks <= 0 || RandomEnemy() is not { } target) return;
        Flash();
        await PowerCmd.Apply<JianHenPower>(context, target, marks, Owner.Creature, null);
    }
}

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class SparkFlint : FieldRelic
{
    protected override string IconFileName => "Wonder07";
    public override RelicRarity Rarity => RelicRarity.Common;

    public override async Task BeforeCombatStartLate()
    {
        if (!FirstInFight() || RandomEnemy() is not { } enemy) return;
        await PowerCmd.Apply<FenShaoPower>(new BlockingPlayerChoiceContext(), enemy, 2, Owner.Creature, null);
    }
}

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class EverlitWick : FieldRelic
{
    protected override string IconFileName => "Wonder08";
    public override RelicRarity Rarity => RelicRarity.Uncommon;
    private HashSet<CardModel>? _fromHand;
    protected override void ResetFight() => _fromHand = null;

    public override Task AfterCardChangedPiles(CardModel card, PileType oldPileType, AbstractModel? clonedBy)
    {
        if (card.Owner == Owner && oldPileType == PileType.Hand && card.Pile?.Type == PileType.Exhaust && MyTurn)
            (_fromHand ??= []).Add(card);
        else _fromHand?.Remove(card);
        return Task.CompletedTask;
    }

    public override Task AfterCardExhausted(PlayerChoiceContext context, CardModel card, bool causedByEthereal) =>
        _fromHand?.Remove(card) == true && !causedByEthereal && MyTurn &&
        context.ModelStack?.ElementAtOrDefault(1) is CardModel source && source != card && source.Owner == Owner && FirstInTurn()
            ? Block(3) : Task.CompletedTask;
}

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class InfernoCore : FieldRelic
{
    protected override string IconFileName => "Wonder09";
    public override RelicRarity Rarity => RelicRarity.Rare;

    public override async Task AfterDeath(PlayerChoiceContext context, Creature creature, CardModel? source,
        bool wasRemovalPrevented, float deathAnimLength)
    {
        if (!Fallen(creature, wasRemovalPrevented) || !Active) return;
        var embers = Math.Min(6, creature.GetPowerAmount<FenShaoPower>());
        if (embers <= 0 || !FirstInTurn()) return;
        foreach (var enemy in Owner.Creature.CombatState!.HittableEnemies.ToArray())
            if (enemy.IsAlive && Active) await PowerCmd.Apply<FenShaoPower>(context, enemy, embers, Owner.Creature, null);
    }
}
