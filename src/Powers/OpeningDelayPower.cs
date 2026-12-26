using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Interop.AutoRegistration;

namespace GZR_KZB.Powers;

[RegisterPower]
public sealed class OpeningDelayPower : ZhouDaoDelayPowerBase
{
    public override PowerType Type => PowerType.Debuff;
    public override bool IsEnemyDelay => true;

    // Compare application order, not enemy slots or remaining turns. Only
    // outstanding blades from the same caster need a relative sequence.
    private int _order;

    private static IEnumerable<OpeningDelayPower> Pending(Creature caster) =>
        caster.CombatState?.Enemies.Where(e => e.IsAlive).SelectMany(e => e.Powers)
            .OfType<OpeningDelayPower>().Where(p => p.Applier == caster && p.Amount > 0) ?? [];

    internal static OpeningDelayPower? Earliest(Creature caster) => Pending(caster).MinBy(p => p._order);

    public override Task BeforeApplied(Creature target, decimal amount, Creature? applier, CardModel? cardSource)
    {
        if (applier != null) _order = (Pending(applier).Max(p => (int?)p._order) ?? 0) + 1;
        return base.BeforeApplied(target, amount, applier, cardSource);
    }

    protected override async Task TriggerEffectAsync(PlayerChoiceContext choiceContext, decimal extraMultiplier)
    {
        var damage = Math.Max(1m, Math.Floor(3m * ZhouDaoDelayHelper.GetDelayMultiplier(Caster, extraMultiplier)));
        await CreatureCmd.Damage(choiceContext, Owner, damage, ValueProp.Unpowered, Caster ?? Owner);
    }
}
