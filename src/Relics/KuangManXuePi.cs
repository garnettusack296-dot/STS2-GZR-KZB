using GuZhenRen.CardPools;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using STS2RitsuLib.Interop.AutoRegistration;

namespace GZR_KZB.Relics;

/// <summary>
/// 狂蛮血皮残片（稀有 · 变化道专属遗物）
/// 每场战斗中，你的道痕首次发生转化时，获得 1 点能量并抽 1 张牌。
/// （第 3 批实装三怪杀招后，还将追加：三怪费用 -1 且集齐三怪自动将 0 费【自由残缺变】加入手牌）
/// </summary>
[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class KuangManXuePi : ExtensionRelicBase
{
    public override RelicRarity Rarity => RelicRarity.Rare;

    internal static async Task OnDaoHenConvertedAsync(Creature owner, int turnCount, int combatCount)
    {
        if (combatCount != 1 || owner.Player is null)
        {
            return;
        }

        var relic = owner.Player.GetRelic<KuangManXuePi>();
        if (relic is null)
        {
            return;
        }

        relic.Flash();
        await PlayerCmd.GainEnergy(1m, owner.Player);
        await CardPileCmd.Draw(new ThrowingPlayerChoiceContext(), 1m, owner.Player);
    }
}
