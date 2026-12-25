#if !MY_GUZHENREN
using GZR_KZB.Assets;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Content;

namespace GZR_KZB.Powers;

[RegisterPower]
public sealed class WolfPackPower : ModPowerTemplate
{
    private const int Limit = 5;
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override PowerAssetProfile AssetProfile => new(
        ModAssetPaths.PowerIcon(nameof(WolfPackPower)), ModAssetPaths.PowerIcon("WolfPackPower_p"));

    internal static async Task Rally(PlayerChoiceContext context, CardModel card, int amount)
    {
        var owner = card.Owner.Creature;
        var gain = Math.Min(amount, Limit - (owner.GetPower<WolfPackPower>()?.Amount ?? 0));
        if (gain > 0 && owner.IsAlive) await PowerCmd.Apply<WolfPackPower>(context, owner, gain, owner, card);
    }

    // An order and an automatic hunt each deal one blockable hit, never another card play.
    internal async Task Strike(PlayerChoiceContext context, Creature target)
    {
        if (!Owner.IsAlive || Amount <= 0 || !target.IsAlive || Owner.CombatState?.HittableEnemies.Contains(target) != true) return;
        Flash();
        await CreatureCmd.Damage(context, target, 2m * Amount, ValueProp.Unpowered, Owner);
    }

    public override async Task BeforeSideTurnEnd(PlayerChoiceContext context, CombatSide side, IEnumerable<Creature> participants)
    {
        if (side != CombatSide.Player || !participants.Contains(Owner) || !Owner.IsAlive || Amount <= 0) return;
        // Combat order breaks ties deterministically, including in multiplayer.
        var target = Owner.CombatState?.HittableEnemies.Where(e => e.IsAlive).MinBy(e => e.CurrentHp);
        if (target == null) return;
        await Strike(context, target);
        if (Owner.GetPower<WolfPackPower>() == this) await PowerCmd.Decrement(this);
    }
}
#endif
