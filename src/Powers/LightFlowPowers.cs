using GZR_KZB.Assets;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Content;

namespace GZR_KZB.Powers;

[RegisterPower]
public sealed class RefractionPower : ModPowerTemplate
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override PowerAssetProfile AssetProfile => new(
        ModAssetPaths.PowerIcon(nameof(RefractionPower)), ModAssetPaths.PowerIcon("RefractionPower_p"));

    // Reserve a charge on play, before any of the attack's effects can play
    // another card. A kill must not turn a multi-enemy shot into a shield.
    private sealed class Shot(CardPlay play, bool solo)
    {
        internal readonly CardPlay Play = play;
        internal readonly bool Solo = solo;
        internal long Damage;
    }

    private List<Shot>? _shots;

    public override Task BeforeCardPlayed(CardPlay play)
    {
        if (play.Player.Creature == Owner && play.IsFirstInSeries && play.Card.Type == CardType.Attack &&
            play.Card.TargetType == TargetType.AnyEnemy && play.Target is { IsEnemy: true, IsAlive: true } &&
            Amount > (_shots?.Count ?? 0) && Owner.CombatState is { } combat)
        {
            var solo = !combat.HittableEnemies.Any(e => e != play.Target && e.IsAlive);
            (_shots ??= []).Add(new Shot(play, solo));
        }
        return Task.CompletedTask;
    }

    public override Task AfterDamageGiven(PlayerChoiceContext context, Creature? dealer, DamageResult result,
        ValueProp props, Creature target, CardModel? cardSource)
    {
        if (dealer != Owner || cardSource == null || !props.IsPoweredAttack() || _shots == null) return Task.CompletedTask;
        for (var i = _shots.Count - 1; i >= 0; i--)
        {
            var shot = _shots[i];
            if (shot.Play.Card != cardSource || shot.Play.Target != target || result.Receiver != target) continue;
            // TotalDamage includes Block but excludes overkill. Round only after
            // adding all hits, not once per hit or once per AttackCommand.
            shot.Damage += result.TotalDamage;
            break;
        }
        return Task.CompletedTask;
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext context, CardPlay play)
    {
        if (_shots is not { Count: > 0 } || _shots[^1].Play != play) return;
        var shot = _shots[^1];
        _shots.RemoveAt(_shots.Count - 1);
        var owner = Owner;
        if (!owner.IsAlive || CombatManager.Instance.IsOverOrEnding || owner.GetPower<RefractionPower>() != this) return;
        var amount = shot.Damage / (shot.Solo ? 4 : 2);
        await PowerCmd.Decrement(this);
        if (amount == 0 || !owner.IsAlive || CombatManager.Instance.IsOverOrEnding) return;
        if (shot.Solo)
            await CreatureCmd.GainBlock(owner, amount, ValueProp.Unpowered, null);
        else if (owner.CombatState?.HittableEnemies.Where(e => e.IsAlive && e != play.Target)
            .MinBy(e => e.CurrentHp) is { } other)
            await CreatureCmd.Damage(context, other, amount, ValueProp.Unpowered, owner);
    }
}

[RegisterPower]
public sealed class RainbowStepPower : ModPowerTemplate
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override PowerAssetProfile AssetProfile => new(
        ModAssetPaths.PowerIcon(nameof(RainbowStepPower)), ModAssetPaths.PowerIcon("RainbowStepPower_p"));

    private bool _pricingWithoutStep;
    private bool Eligible(CardModel card) => card.Type == CardType.Skill && !card.EnergyCost.CostsX &&
        card.Owner.Creature == Owner && Amount > 0;

    public override bool TryModifyEnergyCostInCombatLate(CardModel card, decimal originalCost, out decimal modifiedCost)
    {
        modifiedCost = originalCost;
        if (_pricingWithoutStep || originalCost <= 0 || !Eligible(card)) return false;
        modifiedCost = Math.Max(0, originalCost - 1);
        return true;
    }

    // Price queries (including previews) are pure. Consume only on payment and
    // only if this power, rather than the aperture or a local waiver, saved energy.
    public override Task AfterEnergySpent(CardModel card, int amount)
    {
        if (!Eligible(card)) return Task.CompletedTask;
        int price;
        _pricingWithoutStep = true;
        try { price = card.EnergyCost.GetResolved(); }
        finally { _pricingWithoutStep = false; }
        return price == amount + 1 ? PowerCmd.Decrement(this) : Task.CompletedTask;
    }

    public override Task AfterSideTurnEnd(PlayerChoiceContext context, CombatSide side, IEnumerable<Creature> participants) =>
        side == CombatSide.Player && participants.Contains(Owner) ? PowerCmd.Remove(this) : Task.CompletedTask;
}
