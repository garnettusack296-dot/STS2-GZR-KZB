#if !MY_GUZHENREN
using GZR_KZB.Assets;
using GZR_KZB.Cards;
using GZR_KZB.Core;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Combat.HealthBars;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Content;

namespace GZR_KZB.Powers;

[RegisterPower]
public sealed class BindMarkPower : ModPowerTemplate, IHealthBarForecastSource
{
    public override PowerType Type => PowerType.Debuff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override PowerInstanceType InstanceType => PowerInstanceType.InstancedPerApplier;
    public override PowerAssetProfile AssetProfile => new(
        ModAssetPaths.PowerIcon(nameof(BindMarkPower)), ModAssetPaths.PowerIcon("BindMarkPower_p"));

    public IEnumerable<HealthBarForecastSegment> GetHealthBarForecastSegments(HealthBarForecastContext context)
    {
        if (Amount > 0 && Retinue.CanBind(context.Creature))
            yield return new HealthBarForecastSegment(Amount, new Godot.Color("ffca54"),
                HealthBarForecastGrowthDirection.FromLeft, HealthBarForecastOrder.ForSideTurnStart(context.Creature, CombatSide.Enemy),
                null, null, HealthBarForecastLeftOriginLayout.OverlapFromOrigin, 0, false);
    }

    public override Task AfterSideTurnStart(CombatSide side, IReadOnlyList<Creature> participants, ICombatState combat) =>
        side == CombatSide.Enemy && Owner.CombatState == combat && participants.Contains(Owner) &&
        Owner.CurrentHp <= Amount && Applier?.Player is { } player
            ? Retinue.Capture(Owner, player) : Task.CompletedTask;

    // Only these two controlled attacks spare a target. In particular this is
    // not a generic death-prevention effect, and never turns a kill into a meal.
    public override decimal ModifyHpLostAfterOstyLate(Creature target, decimal amount, ValueProp props,
        Creature? dealer, CardModel? cardSource, DamagePreviewTiming timing)
    {
        if (target != Owner || amount < target.CurrentHp || dealer != Applier || dealer?.Player is not { } player ||
            cardSource is not (YuLangGu or StartHunt) || cardSource.Owner != player || !props.IsPoweredAttack() ||
            Amount <= 0 || Retinue.Book(player) == null || !Retinue.CanBind(target)) return amount;
        return target.CurrentHp - 1m;
    }
}

[RegisterPower]
public sealed class RetainerPower : ModPowerTemplate
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override PowerAssetProfile AssetProfile => new(
        ModAssetPaths.PowerIcon(nameof(RetainerPower)), ModAssetPaths.PowerIcon("RetainerPower_p"));

    public override Creature ModifyUnblockedDamageTarget(Creature target, decimal amount, ValueProp props, Creature? dealer)
    {
        // The engine has already applied the master's Block, and sends any
        // overkill back to the original target. No self-loss or ally redirection.
        if (amount > 0 && Owner.PetOwner is { } player && target == player.Creature && dealer is { IsEnemy: true } &&
            props.IsPoweredAttack() && Retinue.Team(player).FirstOrDefault() == Owner) return Owner;
        return target;
    }

    public override Task AfterPlayerTurnStart(PlayerChoiceContext context, Player player) =>
        Owner.PetOwner == player && player.Creature.IsAlive && Owner.IsAlive
            ? Retinue.Attack(context, Owner, Amount) : Task.CompletedTask;

    public override Task AfterDeath(PlayerChoiceContext context, Creature creature, CardModel? source,
        bool wasRemovalPrevented, float deathAnimLength) =>
        !wasRemovalPrevented && creature == Owner && creature.IsDead && creature.PetOwner is { } player
            ? DominionBurden.Sync(player, Retinue.Team(player)) : Task.CompletedTask;
}
#endif
