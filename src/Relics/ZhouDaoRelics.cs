using GuZhenRen.CardPools;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using STS2RitsuLib.Interop.AutoRegistration;

namespace GZR_KZB.Relics;

/// <summary>
/// 红莲石岛残片（稀有遗物）：每回合首次触发延迟效果时，获得 1 点能量并抽 1 张牌。
/// </summary>
[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class HongLianShiDao : ExtensionRelicBase
{
    private bool _triggeredThisTurn;

    public override RelicRarity Rarity => RelicRarity.Rare;

    public override Task AfterSideTurnStart(CombatSide side, IReadOnlyList<Creature> participants, ICombatState combatState)
    {
        if (side == CombatSide.Player)
        {
            _triggeredThisTurn = false;
        }

        return Task.CompletedTask;
    }

    public async Task OnDelayTriggeredAsync(PlayerChoiceContext choiceContext)
    {
        if (_triggeredThisTurn || Owner?.Creature.IsAlive != true)
        {
            return;
        }

        _triggeredThisTurn = true;
        Flash();
        await PlayerCmd.GainEnergy(1m, Owner);
        await CardPileCmd.Draw(choiceContext, 1m, Owner);
    }
}

/// <summary>
/// 光阴沙漏（普通遗物）：你给敌人埋下的所有延迟倒计时自动 -1 回合（最少 1 回合）。
/// </summary>
[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class GuangYinShaLou : ExtensionRelicBase
{
    public override RelicRarity Rarity => RelicRarity.Common;
}
