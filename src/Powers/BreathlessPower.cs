using GZR_KZB.Assets;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Content;

namespace GZR_KZB.Powers;

[RegisterPower]
public sealed class BreathlessPower : ModPowerTemplate
{
    public override PowerType Type => PowerType.Debuff;
    public override PowerStackType StackType => PowerStackType.Single;
    public override PowerAssetProfile AssetProfile => new(
        ModAssetPaths.PowerIcon(nameof(BreathlessPower)), ModAssetPaths.PowerIcon("BreathlessPower_p"));

    // Once per enemy side start, before old Block expires. A player's extra turn
    // or an ally's action does not advance it; cleanse removes the actual hook.
    public override Task BeforeSideTurnStart(PlayerChoiceContext context, CombatSide side,
        IReadOnlyList<Creature> participants, ICombatState combatState)
    {
        if (side != CombatSide.Enemy || !participants.Contains(Owner) || Owner.CombatState != combatState ||
            !Owner.IsEnemy || !Owner.IsHittable || Owner.GetPower<BreathlessPower>() != this ||
            CombatManager.Instance.IsOverOrEnding) return Task.CompletedTask;
        Flash();
        // A slain caster must not negate a lasting debuff or transfer credit to a teammate.
        var dealer = Applier is { IsAlive: true } caster && caster.CombatState == combatState ? caster : null;
        return CreatureCmd.Damage(context, Owner, 10, ValueProp.Unpowered, dealer, null, null);
    }
}
