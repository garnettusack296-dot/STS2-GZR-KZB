using GZR_KZB.Assets;
using GZR_KZB.Cards;
using GZR_KZB.Core;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Content;

namespace GZR_KZB.Powers;

public abstract class QiCardPower : ModPowerTemplate
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override PowerAssetProfile AssetProfile => new(
        ModAssetPaths.PowerIcon(GetType().Name), ModAssetPaths.PowerIcon(GetType().Name + "_p"));
}

[RegisterPower]
public sealed class ZhaoQiPower : QiCardPower
{
    private int _lastTurn = -1;

    public override Task AfterApplied(Creature? applier, CardModel? cardSource)
    {
        // The upgraded card grants its immediate extra use separately.
        _lastTurn = Owner.Player?.PlayerCombatState?.TurnNumber ?? -1;
        return Task.CompletedTask;
    }

    public override Task BeforeHandDraw(Player player, PlayerChoiceContext choiceContext, ICombatState combatState)
    {
        if (player.Creature != Owner || !Owner.IsAlive || Amount <= 0 || player.PlayerCombatState is not { } state ||
            state.TurnNumber == _lastTurn) return Task.CompletedTask;
        _lastTurn = state.TurnNumber;
        Flash();
        QiSea.Grant(player, Amount);
        return Task.CompletedTask;
    }
}

// QiSea snapshots this damage per qi type after the first successful Inhale.
[RegisterPower]
public sealed class DaQiPower : QiCardPower { }

[RegisterPower]
public sealed class YingQiPower : QiCardPower
{
    public override async Task AfterCardPlayed(PlayerChoiceContext context, CardPlay play)
    {
        if (play.Player.Creature != Owner || play.Card is not (AbstractShaZhaoCard or BaoQiGu) ||
            Amount <= 0 || !MetalForge.Live(play)) return;
        var block = Amount;
        Flash();
        await PowerCmd.Remove(this);
        if (MetalForge.Live(play)) await CreatureCmd.GainBlock(Owner, block, ValueProp.Unpowered, null);
    }

    public override Task AfterSideTurnEnd(PlayerChoiceContext context, CombatSide side, IEnumerable<Creature> participants) =>
        side == CombatSide.Player && participants.Contains(Owner) ? PowerCmd.Remove(this) : Task.CompletedTask;
}

[RegisterPower]
public sealed class FengQiPower : QiCardPower
{
    public override PowerStackType StackType => PowerStackType.Single;
    private int _spreadTurn = -1;

    public override async Task AfterPowerAmountChanged(PlayerChoiceContext context, PowerModel power, decimal amount,
        Creature? applier, CardModel? cardSource)
    {
        if (power is not WeakPower || amount <= 0 || applier != Owner || !Owner.IsAlive || !power.Owner.IsEnemy ||
            Owner.Player?.PlayerCombatState is not { } state || _spreadTurn == state.TurnNumber ||
            Owner.CombatState is not { } combat || power.Owner.CombatState != combat) return;
        // Commit before applying Weak: those applications enter this same hook.
        _spreadTurn = state.TurnNumber;
        var others = combat.HittableEnemies.Where(e => e != power.Owner).ToArray();
        if (others.Length == 0) return;
        Flash();
        foreach (var enemy in others)
        {
            if (!Owner.IsAlive || CombatManager.Instance.IsOverOrEnding) break;
            if (enemy.IsAlive && enemy.IsHittable && enemy.CombatState == combat)
                await PowerCmd.Apply<WeakPower>(context, enemy, 1, Owner, null);
        }
    }
}
