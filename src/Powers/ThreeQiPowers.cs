using GZR_KZB.Assets;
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

public abstract class ThreeQiImbalancePower : ModPowerTemplate
{
    public override PowerType Type => PowerType.Debuff;
    public override PowerStackType StackType => PowerStackType.Single;
    public override PowerAssetProfile AssetProfile => new(
        ModAssetPaths.PowerIcon(GetType().Name), ModAssetPaths.PowerIcon(GetType().Name + "_p"));

    public override bool TryModifyPowerAmountReceived(PowerModel power, Creature target, decimal amount,
        Creature? applier, out decimal modifiedAmount)
    {
        bool duplicate = target == Owner && power.GetType() == GetType() && amount > 0;
        modifiedAmount = duplicate ? 0m : amount;
        return duplicate;
    }
}

[RegisterPower]
public sealed class TianQiShiHengPower : ThreeQiImbalancePower
{
    public override decimal ModifyDamageMultiplicative(Creature? target, decimal amount, ValueProp props,
        Creature? dealer, CardModel? cardSource, CardPlay? cardPlay) =>
        dealer == Owner && props.IsPoweredAttack() ? 0.70m : 1m;
}

[RegisterPower]
public sealed class DiQiShiHengPower : ThreeQiImbalancePower
{
    public override Task AfterPowerAmountChanged(PlayerChoiceContext context, PowerModel power, decimal amount,
        Creature? applier, CardModel? cardSource) => power == this && amount > 0 && Owner.Block > 0
        ? CreatureCmd.LoseBlock(context, Owner, Owner.Block, applier) : Task.CompletedTask;

    public override decimal ModifyBlockMultiplicative(Creature target, decimal block, ValueProp props,
        CardModel? cardSource, CardPlay? cardPlay) => target == Owner ? 0m : 1m;
}

[RegisterPower]
public sealed class RenQiShiHengPower : ThreeQiImbalancePower
{
    public override decimal ModifyDamageMultiplicative(Creature? target, decimal amount, ValueProp props,
        Creature? dealer, CardModel? cardSource, CardPlay? cardPlay) =>
        target == Owner && props.IsPoweredAttack() ? 1.25m : 1m;
}
