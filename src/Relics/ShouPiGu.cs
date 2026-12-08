using GuZhenRen.CardPools;
using GuZhenRen.Powers;
using GZR_KZB.Core;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Interop.AutoRegistration;

namespace GZR_KZB.Relics;

/// <summary>
/// 兽皮蛊（普通 · 变化道专属遗物）
/// 每场战斗开始时获得 1 层变化道道痕。
/// 每回合你的道痕首次发生转化时，获得 4 点格挡。
/// </summary>
[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class ShouPiGu : ExtensionRelicBase
{
    private const int StartingDaoHen = 1;
    private const int ConversionBlock = 4;

    public override RelicRarity Rarity => RelicRarity.Common;

    public override async Task BeforeCombatStart()
    {
        Flash();
        await PowerCmd.Apply<BianHuaDaoDaoHenPower>(
            new ThrowingPlayerChoiceContext(),
            Owner.Creature,
            StartingDaoHen,
            Owner.Creature,
            null);
    }

    internal static async Task OnDaoHenConvertedAsync(Creature owner, int turnCount, int combatCount)
    {
        if (turnCount != 1 || owner.Player is null)
        {
            return;
        }

        var relic = owner.Player.GetRelic<ShouPiGu>();
        if (relic is null)
        {
            return;
        }

        relic.Flash();
        await CreatureCmd.GainBlock(owner, ConversionBlock, ValueProp.Unpowered, null);
    }
}
