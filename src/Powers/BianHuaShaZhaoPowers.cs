using GuZhenRen.Powers;
using GuZhenRen.Tags;
using GZR_KZB.Assets;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Content;

namespace GZR_KZB.Powers;

/// <summary>
/// 黄鸟之势：每回合你的首张攻击牌伤害 +6（每层 +6）。
/// </summary>
[RegisterPower]
public sealed class HuangNiaoFormPower : ModPowerTemplate
{
    private bool _usedThisTurn;

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override bool AllowNegative => false;

    public override PowerAssetProfile AssetProfile => new(
        ModAssetPaths.PowerIcon("HuangNiaoFormPower"),
        ModAssetPaths.PowerIcon("HuangNiaoFormPower_p"));

    public override Task AfterSideTurnStart(CombatSide side, IReadOnlyList<Creature> participants, ICombatState combatState)
    {
        if (side == CombatSide.Player)
        {
            _usedThisTurn = false;
        }

        return Task.CompletedTask;
    }

    public override decimal ModifyDamageAdditive(
        Creature? target,
        decimal amount,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource,
        CardPlay? cardPlay)
    {
        if (_usedThisTurn
            || dealer != Owner
            || !props.HasFlag(ValueProp.Move)
            || cardSource?.Type != CardType.Attack)
        {
            return 0m;
        }

        return 6m * Math.Max(1, Amount);
    }

    public override Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (!_usedThisTurn
            && cardPlay.Card.Owner.Creature == Owner
            && cardPlay.Card.Type == CardType.Attack)
        {
            _usedThisTurn = true;
            Flash();
        }

        return Task.CompletedTask;
    }
}

/// <summary>
/// 绿鱼内息：每回合结束恢复 4 点生命并获得 8 点格挡；
/// 奇数回合无法打出攻击牌（若有【自由残缺变】则解除限制），偶数回合下一张攻击牌造成双倍伤害。
/// </summary>
[RegisterPower]
public sealed class LvYuFormPower : ModPowerTemplate
{
    private bool _doubleAttackReady;

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override bool AllowNegative => false;

    public override PowerAssetProfile AssetProfile => new(
        ModAssetPaths.PowerIcon("LvYuFormPower"),
        ModAssetPaths.PowerIcon("LvYuFormPower_p"));

    private bool IsOddRound => (Owner.CombatState?.RoundNumber ?? 1) % 2 == 1;
    private bool HasFreedomForm => Owner.GetPower<ZiYouCanQueFormPower>() is not null;

    public override Task AfterSideTurnStart(CombatSide side, IReadOnlyList<Creature> participants, ICombatState combatState)
    {
        if (side == CombatSide.Player)
        {
            _doubleAttackReady = !IsOddRound;
        }

        return Task.CompletedTask;
    }

    public override bool ShouldPlay(CardModel card, AutoPlayType autoPlayType)
    {
        if (card.Owner.Creature == Owner
            && card.Type == CardType.Attack
            && IsOddRound
            && !HasFreedomForm)
        {
            return false;
        }

        return true;
    }

    public override decimal ModifyDamageMultiplicative(
        Creature? target,
        decimal amount,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource,
        CardPlay? cardPlay)
    {
        if (_doubleAttackReady
            && dealer == Owner
            && props.HasFlag(ValueProp.Move)
            && cardSource?.Type == CardType.Attack)
        {
            return 2m;
        }

        return 1m;
    }

    public override Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (_doubleAttackReady
            && cardPlay.Card.Owner.Creature == Owner
            && cardPlay.Card.Type == CardType.Attack)
        {
            _doubleAttackReady = false;
            Flash();
        }

        return Task.CompletedTask;
    }

    public override async Task BeforeFlushLate(PlayerChoiceContext choiceContext, Player player)
    {
        if (player.Creature != Owner || Amount <= 0)
        {
            return;
        }

        Flash();
        await CreatureCmd.Heal(Owner, 4m * Amount);
        await CreatureCmd.GainBlock(Owner, 8m * Amount, ValueProp.Unpowered, null);
    }
}

/// <summary>
/// 蓝豹之势：下次受到的敌方攻击伤害减半（每层可抵挡 1 次）。
/// </summary>
[RegisterPower]
public sealed class LanBaoFormPower : ModPowerTemplate
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override bool AllowNegative => false;

    public override PowerAssetProfile AssetProfile => new(
        ModAssetPaths.PowerIcon("LanBaoFormPower"),
        ModAssetPaths.PowerIcon("LanBaoFormPower_p"));

    public override decimal ModifyDamageMultiplicative(
        Creature? target,
        decimal amount,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource,
        CardPlay? cardPlay)
    {
        if (target == Owner && dealer?.IsEnemy == true && props.HasFlag(ValueProp.Move) && Amount > 0)
        {
            return 0.5m;
        }

        return 1m;
    }

    public override async Task AfterDamageReceived(
        PlayerChoiceContext choiceContext,
        Creature target,
        DamageResult result,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource)
    {
        if (target == Owner && dealer?.IsEnemy == true && props.HasFlag(ValueProp.Move) && Amount > 0)
        {
            Flash();
            await PowerCmd.Decrement(this);
        }
    }
}

// Spending the last damage reduction charge must not cancel next turn's draw penalty.
[RegisterPower]
public sealed class LanBaoBloatPower : ModPowerTemplate
{
    public override PowerType Type => PowerType.Debuff;
    public override PowerStackType StackType => PowerStackType.Single;
    public override bool AllowNegative => false;
    public override PowerAssetProfile AssetProfile => new(
        ModAssetPaths.PowerIcon("LanBaoFormPower"), ModAssetPaths.PowerIcon("LanBaoFormPower_p"));

    public override decimal ModifyHandDraw(Player player, decimal count) =>
        player.Creature == Owner && Owner.GetPower<ZiYouCanQueFormPower>() is null
            ? Math.Max(0m, count - 1m) : count;

    public override Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player) =>
        player.Creature == Owner ? PowerCmd.Remove(this) : Task.CompletedTask;
}

/// <summary>
/// 自由残缺变（血战披风）：
/// ① 所有攻击伤害 +8；
/// ② 每回合结束回复 5 生命与 12 格挡；
/// ③ 受到伤害减免 40%，受击时获得 2 层变化道道痕；
/// ④ 自动解除三怪的全部负面限制。
/// </summary>
[RegisterPower]
public sealed class ZiYouCanQueFormPower : ModPowerTemplate
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override bool AllowNegative => false;

    public override PowerAssetProfile AssetProfile => new(
        ModAssetPaths.PowerIcon("ZiYouCanQueFormPower"),
        ModAssetPaths.PowerIcon("ZiYouCanQueFormPower_p"));

    public override decimal ModifyDamageAdditive(
        Creature? target,
        decimal amount,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource,
        CardPlay? cardPlay)
    {
        if (dealer == Owner && props.HasFlag(ValueProp.Move))
        {
            return 8m * Math.Max(1, Amount);
        }

        return 0m;
    }

    public override decimal ModifyDamageMultiplicative(
        Creature? target,
        decimal amount,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource,
        CardPlay? cardPlay)
    {
        if (target == Owner && amount > 0m)
        {
            return 0.6m;
        }

        return 1m;
    }

    public override async Task AfterDamageReceived(
        PlayerChoiceContext choiceContext,
        Creature target,
        DamageResult result,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource)
    {
        if (target == Owner && result.TotalDamage > 0 && Amount > 0)
        {
            Flash();
            await PowerCmd.Apply<BianHuaDaoDaoHenPower>(
                choiceContext,
                Owner,
                2m * Amount,
                Owner,
                null);
        }
    }

    public override async Task BeforeFlushLate(PlayerChoiceContext choiceContext, Player player)
    {
        if (player.Creature != Owner || Amount <= 0)
        {
            return;
        }

        Flash();
        await CreatureCmd.Heal(Owner, 5m * Amount);
        await CreatureCmd.GainBlock(Owner, 12m * Amount, ValueProp.Unpowered, null);
    }
}

/// <summary>
/// 上古剑蛟变：你每打出 1 张变化道或剑道牌，对随机敌人造成 4 点伤害并施加 2 层【剑痕】。
/// </summary>
[RegisterPower]
public sealed class JianJiaoFormPower : ModPowerTemplate
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override bool AllowNegative => false;

    public override PowerAssetProfile AssetProfile => new(
        ModAssetPaths.PowerIcon("JianJiaoFormPower"),
        ModAssetPaths.PowerIcon("JianJiaoFormPower_p"));

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Card.Owner.Creature != Owner || Amount <= 0)
        {
            return;
        }

        var isMatch = GuZhenRenTagRules.HasEffectiveTag(cardPlay.Card, GuZhenRenTags.BianHuaDao)
            || GuZhenRenTagRules.HasEffectiveTag(cardPlay.Card, GuZhenRenTags.JianDao);
        if (!isMatch)
        {
            return;
        }

        var enemies = Owner.CombatState?.HittableEnemies.ToList();
        if (enemies is null || enemies.Count == 0 || Owner.Player is null)
        {
            return;
        }

        var target = enemies[Owner.Player.PlayerRng.NonCombatGeneration.NextInt(enemies.Count)];
        Flash();
        await CreatureCmd.Damage(choiceContext, target, 4m * Amount, ValueProp.Unpowered, Owner);
        if (target.IsAlive)
        {
            await PowerCmd.Apply<JianHenPower>(choiceContext, target, 2m * Amount, Owner, null);
        }
    }
}

/// <summary>
/// 卜卦龟变化：每回合开始时获得 8 点格挡并额外抽 1 张牌。
/// </summary>
[RegisterPower]
public sealed class BuGuaGuiFormPower : ModPowerTemplate
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override bool AllowNegative => false;

    public override PowerAssetProfile AssetProfile => new(
        ModAssetPaths.PowerIcon("BuGuaGuiFormPower"),
        ModAssetPaths.PowerIcon("BuGuaGuiFormPower_p"));

    public override async Task AfterSideTurnStart(CombatSide side, IReadOnlyList<Creature> participants, ICombatState combatState)
    {
        if (side != CombatSide.Player || Amount <= 0 || Owner.Player is null)
        {
            return;
        }

        Flash();
        await CreatureCmd.GainBlock(Owner, 8m * Amount, ValueProp.Unpowered, null);
        await CardPileCmd.Draw(new ThrowingPlayerChoiceContext(), Amount, Owner.Player);
    }
}
