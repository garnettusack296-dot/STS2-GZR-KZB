using GZR_KZB.Assets;
using GZR_KZB.Cards;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Content;

namespace GZR_KZB.Powers;

[RegisterPower]
public sealed class ZouYunPower : ModPowerTemplate
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override PowerAssetProfile AssetProfile => new(
        ModAssetPaths.PowerIcon(nameof(ZouYunPower)), ModAssetPaths.PowerIcon("ZouYunPower_p"));

    // 每笔成功支付的牌效结算完再触发一次，不按花费层数或命中次数触发。
    internal static async Task Trigger(PlayerChoiceContext context, CardPlay play)
    {
        var owner = play.Player.Creature;
        if (!owner.IsAlive || CombatManager.Instance.IsOverOrEnding || owner.CombatState is not { } combat ||
            owner.GetPower<ZouYunPower>() is not { Amount: > 0 } power) return;
        var targets = combat.HittableEnemies.ToArray();
        if (targets.Length == 0) return;
        power.Flash();
        await CreatureCmd.Damage(context, targets, power.Amount, ValueProp.Unpowered, owner);
    }
}

[RegisterPower]
public sealed class ShiYunPower : ModPowerTemplate
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override PowerAssetProfile AssetProfile => new(
        ModAssetPaths.PowerIcon(nameof(ShiYunPower)), ModAssetPaths.PowerIcon("ShiYunPower_p"));

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext context, Player player)
    {
        if (player.Creature != Owner || !Owner.IsAlive || Owner.CombatState == null ||
            CombatManager.Instance.IsOverOrEnding || LuckRoll.Stock(player) != 0) return;
        Flash();
        await PowerCmd.Apply<StoredLuckPower>(context, Owner, Amount, Owner, null);
        LuckRoll.RefreshHand(Owner.Player!);
    }
}
