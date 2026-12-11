using GZR_KZB.Assets;
using GZR_KZB.Cards;
using GZR_KZB.Relics;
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

public interface IZhouDaoDelayPower
{
    bool IsEnemyDelay { get; }
    Task AdvanceCountdownAsync(PlayerChoiceContext choiceContext, int turns, decimal extraMultiplier = 0m);
}

public static class ZhouDaoDelayHelper
{
    public static int GetEffectiveDelayTurns(Creature playerCreature, bool isEnemyTarget, int baseTurns)
    {
        var turns = Math.Max(1, baseTurns);
        var player = playerCreature.Player;
        if (isEnemyTarget && player?.Relics.OfType<GuangYinShaLou>().Any() == true)
        {
            turns = Math.Max(1, turns - 1);
        }

        if (playerCreature.GetPower<SanXiHouXianPower>() is { } sanXi && sanXi.TryConsumeFirstDelayReduction())
        {
            turns = Math.Max(1, turns - 1);
        }

        return turns;
    }

    public static decimal GetDelayMultiplier(Creature? playerCreature, decimal extraMultiplier = 0m)
    {
        var mult = 1m + extraMultiplier;
        if (playerCreature == null)
        {
            return mult;
        }

        if (playerCreature.GetPower<GuangYinBenMingPower>() is { } guangYin)
        {
            mult += guangYin.GetDelayDamageBonus();
        }

        if (playerCreature.GetPower<SiShuiLiuNianPower>() is { } siShui)
        {
            mult += 0.5m * Math.Max(1, siShui.Amount);
        }

        if (playerCreature.GetPower<ZhouDaoDelayBoostPower>() is { } boost)
        {
            mult += boost.Amount / 100m;
        }

        return mult;
    }

    public static async Task NotifyDelayTriggeredAsync(PlayerChoiceContext choiceContext, Creature? playerCreature)
    {
        if (playerCreature == null || !playerCreature.IsAlive)
        {
            return;
        }

        if (playerCreature.GetPower<GuangYinBenMingPower>() is { } guangYin)
        {
            await guangYin.OnDelayTriggeredAsync(choiceContext);
        }

        var player = playerCreature.Player;
        if (player != null)
        {
            foreach (var relic in player.Relics.OfType<HongLianShiDao>())
            {
                await relic.OnDelayTriggeredAsync(choiceContext);
            }
        }
    }

    public static async Task<int> AdvanceAllDelaysAsync(
        PlayerChoiceContext choiceContext,
        Creature playerCreature,
        int turns,
        bool includePlayer = true,
        bool includeEnemies = true,
        decimal extraMultiplier = 0m)
    {
        var combatState = playerCreature.CombatState;
        if (combatState == null || turns <= 0)
        {
            return 0;
        }

        var triggered = 0;
        if (includePlayer && playerCreature.IsAlive)
        {
            var playerDelays = playerCreature.Powers.OfType<IZhouDaoDelayPower>().ToList();
            foreach (var delay in playerDelays)
            {
                var before = ((PowerModel)delay).Amount;
                await delay.AdvanceCountdownAsync(choiceContext, turns, extraMultiplier);
                if (before <= turns)
                {
                    triggered++;
                }
            }
        }

        if (includeEnemies)
        {
            var enemies = combatState.HittableEnemies.Where(e => e.IsAlive).ToList();
            foreach (var enemy in enemies)
            {
                var enemyDelays = enemy.Powers.OfType<IZhouDaoDelayPower>().ToList();
                foreach (var delay in enemyDelays)
                {
                    var before = ((PowerModel)delay).Amount;
                    await delay.AdvanceCountdownAsync(choiceContext, turns, extraMultiplier);
                    if (before <= turns)
                    {
                        triggered++;
                    }
                }
            }
        }

        return triggered;
    }

    public static Creature? FindPlayerCreature(Creature owner)
    {
        if (owner.Player != null)
        {
            return owner;
        }

        return owner.CombatState?.Players.FirstOrDefault()?.Creature;
    }
}

public abstract class ZhouDaoDelayPowerBase : ModPowerTemplate, IZhouDaoDelayPower
{
    public override PowerStackType StackType => PowerStackType.Counter;
    public override bool AllowNegative => false;
    public abstract bool IsEnemyDelay { get; }

    public override PowerAssetProfile AssetProfile => IsEnemyDelay
        ? new(ModAssetPaths.PowerIcon("ZhouDaoEnemyDelayIcon"), ModAssetPaths.PowerIcon("ZhouDaoEnemyDelayIcon_p"))
        : new(ModAssetPaths.PowerIcon("ZhouDaoSelfDelayIcon"), ModAssetPaths.PowerIcon("ZhouDaoSelfDelayIcon_p"));

    protected abstract Task TriggerEffectAsync(PlayerChoiceContext choiceContext, decimal extraMultiplier);

    public async Task AdvanceCountdownAsync(PlayerChoiceContext choiceContext, int turns, decimal extraMultiplier = 0m)
    {
        if (Amount <= 0 || !Owner.IsAlive)
        {
            return;
        }

        var remaining = Amount - turns;
        if (remaining <= 0)
        {
            Flash();
            await PowerCmd.Remove(this);
            await TriggerEffectAsync(choiceContext, extraMultiplier);
            await ZhouDaoDelayHelper.NotifyDelayTriggeredAsync(choiceContext, ZhouDaoDelayHelper.FindPlayerCreature(Owner));
        }
        else
        {
            await PowerCmd.ModifyAmount(choiceContext, this, -turns, Owner, null);
        }
    }

    public override async Task AfterSideTurnStart(CombatSide side, IReadOnlyList<Creature> participants, ICombatState combatState)
    {
        if (side != CombatSide.Player || !Owner.IsAlive)
        {
            return;
        }

        await AdvanceCountdownAsync(new BlockingPlayerChoiceContext(), 1);
    }
}

[RegisterPower]
public sealed class KeHenDelayPower : ZhouDaoDelayPowerBase
{
    public decimal StoredDamage { get; set; } = 12m;
    public override PowerType Type => PowerType.Debuff;
    public override bool IsEnemyDelay => true;

    protected override async Task TriggerEffectAsync(PlayerChoiceContext choiceContext, decimal extraMultiplier)
    {
        var player = ZhouDaoDelayHelper.FindPlayerCreature(Owner);
        var mult = ZhouDaoDelayHelper.GetDelayMultiplier(player, extraMultiplier);
        var dmg = Math.Max(1m, Math.Floor(StoredDamage * mult));
        await CreatureCmd.Damage(choiceContext, Owner, dmg, ValueProp.Unpowered, player ?? Owner);
    }
}

[RegisterPower]
public sealed class YueShiDelayPower : ZhouDaoDelayPowerBase
{
    public decimal StoredDamage { get; set; } = 10m;
    public override PowerType Type => PowerType.Debuff;
    public override bool IsEnemyDelay => true;

    protected override async Task TriggerEffectAsync(PlayerChoiceContext choiceContext, decimal extraMultiplier)
    {
        var player = ZhouDaoDelayHelper.FindPlayerCreature(Owner);
        var mult = ZhouDaoDelayHelper.GetDelayMultiplier(player, extraMultiplier);
        var dmg = Math.Max(1m, Math.Floor(StoredDamage * mult));
        await CreatureCmd.Damage(choiceContext, Owner, dmg, ValueProp.Unpowered, player ?? Owner);
        if (Owner.IsAlive)
        {
            await PowerCmd.Apply<VulnerablePower>(choiceContext, Owner, 2m, player, null);
        }
    }
}

[RegisterPower]
public sealed class JiangLiuDelayPower : ZhouDaoDelayPowerBase
{
    public decimal StoredBlock { get; set; } = 10m;
    public override PowerType Type => PowerType.Buff;
    public override bool IsEnemyDelay => false;

    protected override async Task TriggerEffectAsync(PlayerChoiceContext choiceContext, decimal extraMultiplier)
    {
        var mult = ZhouDaoDelayHelper.GetDelayMultiplier(Owner, extraMultiplier);
        var block = Math.Max(1m, Math.Floor(StoredBlock * mult));
        await CreatureCmd.GainBlock(Owner, block, ValueProp.Unpowered, null);
        if (Owner.Player != null)
        {
            await CardPileCmd.Draw(choiceContext, 1m, Owner.Player);
        }
    }
}

[RegisterPower]
public sealed class ChunYiDelayPower : ZhouDaoDelayPowerBase
{
    public override PowerType Type => PowerType.Buff;
    public override bool IsEnemyDelay => false;

    protected override async Task TriggerEffectAsync(PlayerChoiceContext choiceContext, decimal extraMultiplier)
    {
        var mult = ZhouDaoDelayHelper.GetDelayMultiplier(Owner, extraMultiplier);
        var heal = Math.Max(1m, Math.Floor(10m * mult));
        await CreatureCmd.Heal(Owner, heal);
        if (Owner.Player != null)
        {
            await PlayerCmd.GainEnergy(2m, Owner.Player);
        }
    }
}

[RegisterPower]
public sealed class HouHuanEnemyDelayPower : ZhouDaoDelayPowerBase
{
    public decimal StoredDamage { get; set; } = 18m;
    public override PowerType Type => PowerType.Debuff;
    public override bool IsEnemyDelay => true;

    protected override async Task TriggerEffectAsync(PlayerChoiceContext choiceContext, decimal extraMultiplier)
    {
        var player = ZhouDaoDelayHelper.FindPlayerCreature(Owner);
        var mult = ZhouDaoDelayHelper.GetDelayMultiplier(player, extraMultiplier);
        var dmg = Math.Max(1m, Math.Floor(StoredDamage * mult));
        await CreatureCmd.Damage(choiceContext, Owner, dmg, ValueProp.Unpowered, player ?? Owner);
    }
}

[RegisterPower]
public sealed class HouHuanSelfDelayPower : ZhouDaoDelayPowerBase
{
    public decimal StoredDamage { get; set; } = 10m;
    public override PowerType Type => PowerType.Debuff;
    public override bool IsEnemyDelay => false;

    protected override async Task TriggerEffectAsync(PlayerChoiceContext choiceContext, decimal extraMultiplier)
    {
        await CreatureCmd.Damage(choiceContext, Owner, Math.Max(1m, StoredDamage), ValueProp.Unpowered, Owner);
    }
}

[RegisterPower]
public sealed class LiuNianBuLiDelayPower : ModPowerTemplate, IZhouDaoDelayPower
{
    public bool IsUpgradedEffect { get; set; }
    public override PowerType Type => PowerType.Debuff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override bool AllowNegative => false;
    public bool IsEnemyDelay => true;

    public override PowerAssetProfile AssetProfile => new(
        ModAssetPaths.PowerIcon("ZhouDaoLiuNianIcon"),
        ModAssetPaths.PowerIcon("ZhouDaoLiuNianIcon_p"));

    public async Task AdvanceCountdownAsync(PlayerChoiceContext choiceContext, int turns, decimal extraMultiplier = 0m)
    {
        var player = ZhouDaoDelayHelper.FindPlayerCreature(Owner);
        var mult = ZhouDaoDelayHelper.GetDelayMultiplier(player, extraMultiplier);
        var steps = Math.Min(turns, Amount);

        for (var i = 0; i < steps && Owner.IsAlive && Amount > 0; i++)
        {
            var stage = Amount;
            Flash();
            if (stage >= 3)
            {
                await PowerCmd.Apply<WeakPower>(choiceContext, Owner, 2m, player, null);
                await PowerCmd.Apply<VulnerablePower>(choiceContext, Owner, 2m, player, null);
            }
            else if (stage == 2)
            {
                var dmg = Math.Floor((IsUpgradedEffect ? 26m : 20m) * mult);
                await CreatureCmd.Damage(choiceContext, Owner, dmg, ValueProp.Unpowered, player ?? Owner);
            }
            else
            {
                var dmg = Math.Floor((IsUpgradedEffect ? 45m : 35m) * mult);
                await CreatureCmd.Damage(choiceContext, Owner, dmg, ValueProp.Unpowered, player ?? Owner);
            }

            await ZhouDaoDelayHelper.NotifyDelayTriggeredAsync(choiceContext, player ?? Owner);
            if (Amount <= 1)
            {
                await PowerCmd.Remove(this);
                break;
            }

            await PowerCmd.ModifyAmount(choiceContext, this, -1m, Owner, null);
        }
    }

    public override async Task AfterSideTurnStart(CombatSide side, IReadOnlyList<Creature> participants, ICombatState combatState)
    {
        if (side != CombatSide.Player || !Owner.IsAlive)
        {
            return;
        }

        await AdvanceCountdownAsync(new BlockingPlayerChoiceContext(), 1);
    }
}

/// <summary>
/// 临时增幅本回合延迟效果威力（Amount 为百分比，如 50 表示 +50%，100 表示翻倍）。
/// </summary>
[RegisterPower]
public sealed class ZhouDaoDelayBoostPower : ModPowerTemplate
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override bool AllowNegative => false;

    public override PowerAssetProfile AssetProfile => new(
        ModAssetPaths.PowerIcon("ZhouDaoSpeedIcon"),
        ModAssetPaths.PowerIcon("ZhouDaoSpeedIcon_p"));

    public override async Task BeforeSideTurnEnd(PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
    {
        if (side == CombatSide.Player)
        {
            await PowerCmd.Remove(this);
        }
    }
}
