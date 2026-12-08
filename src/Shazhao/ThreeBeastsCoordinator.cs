using System.Collections.Concurrent;
using GZR_KZB.Core;
using GZR_KZB.Relics;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using STS2RitsuLib;

namespace GZR_KZB.Shazhao;

[Flags]
public enum ThreeBeastsMask
{
    None = 0,
    HuangNiao = 1 << 0,
    LvYu = 1 << 1,
    LanBao = 1 << 2,
    All = HuangNiao | LvYu | LanBao
}

/// <summary>
/// Tracks which of the Three Beasts (黄鸟 / 绿鱼 / 蓝豹) have been activated in the current combat.
/// When all three are activated in one combat, automatically generates a 0-cost 自由残缺变 into hand!
/// Also handles 狂蛮血皮残片 energy refund (-1 cost feel) on Three Beasts plays.
/// </summary>
public static class ThreeBeastsCoordinator
{
    private static readonly ConcurrentDictionary<Creature, ThreeBeastsMask> Activated = new();
    private static readonly ConcurrentDictionary<Creature, bool> RewardedThisCombat = new();
    private static readonly List<IDisposable> Subscriptions = [];
    private static bool _initialized;

    public static void Initialize()
    {
        if (_initialized)
        {
            return;
        }

        _initialized = true;
        Subscriptions.Add(RitsuLibFramework.SubscribeLifecycle<CombatStartingEvent>(
            static _ => ResetAll(),
            replayCurrentState: false));
        Subscriptions.Add(RitsuLibFramework.SubscribeLifecycle<CombatEndedEvent>(
            static _ => ResetAll(),
            replayCurrentState: false));
    }

    public static bool HasAnyBeastActivated(Creature creature) =>
        Activated.TryGetValue(creature, out var mask) && mask != ThreeBeastsMask.None;

    public static async Task NotifyBeastPlayedAsync(Player owner, ThreeBeastsMask beast)
    {
        var creature = owner.Creature;

        // 狂蛮血皮残片 synergy: refund 1 energy when playing any of the Three Beasts.
        var relic = owner.GetRelic<KuangManXuePi>();
        if (relic is not null)
        {
            relic.Flash();
            await PlayerCmd.GainEnergy(1m, owner);
        }

        var updated = Activated.AddOrUpdate(creature, beast, (_, old) => old | beast);
        if ((updated & ThreeBeastsMask.All) == ThreeBeastsMask.All
            && RewardedThisCombat.TryAdd(creature, true))
        {
            var combatState = creature.CombatState;
            if (combatState is null)
            {
                return;
            }

            var freeCard = combatState.CreateCard(ModelDb.Card<ZiYouCanQueBian>(), owner);
            freeCard.EnergyCost.SetThisCombat(0);
            await CardPileCmd.AddGeneratedCardToCombat(
                freeCard,
                PileType.Hand,
                owner,
                CardPilePosition.Bottom);
        }
    }

    private static void ResetAll()
    {
        Activated.Clear();
        RewardedThisCombat.Clear();
    }
}
