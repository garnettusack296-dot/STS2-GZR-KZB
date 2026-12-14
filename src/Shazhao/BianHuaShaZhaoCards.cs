using GuZhenRen.CardPools;
using GuZhenRen.Powers;
using GuZhenRen.Tags;
using GZR_KZB.Powers;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Interop.AutoRegistration;

namespace GZR_KZB.Shazhao;

/// <summary>
/// 奔雷黄鸟变（狂蛮三怪之一 · 1费攻击）
/// 无视格挡对单个敌人造成 12 点伤害 2 次；若你当前没有格挡，追加 1 次 12 点雷击。
/// 激活【黄鸟之势】：每回合首张攻击牌伤害 +6。
/// </summary>
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class BenLeiHuangNiaoBian : ExtensionShaZhaoCardBase
{
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.BianHuaDao];

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(12m, ValueProp.Move | ValueProp.Unblockable),
        PowerVarWithTip<HuangNiaoFormPower>(1m)
    ];

    public BenLeiHuangNiaoBian()
        : base(1, CardType.Attack, TargetType.AnyEnemy)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);

        var hits = Owner.Creature.Block <= 0 ? 3 : 2;
        for (var i = 0; i < hits; i++)
        {
            if (!cardPlay.Target.IsAlive)
            {
                break;
            }

            await PiercingHit(choiceContext, cardPlay, DynamicVars.Damage.BaseValue);
        }

        await PowerCmd.Apply<HuangNiaoFormPower>(
            choiceContext,
            Owner.Creature,
            1m,
            Owner.Creature,
            this);

        await ThreeBeastsCoordinator.NotifyBeastPlayedAsync(Owner, ThreeBeastsMask.HuangNiao);
    }
}

/// <summary>
/// 内息绿鱼变（狂蛮三怪之一 · 2费能力）
/// 进入【绿鱼内息】：每回合结束恢复 4 点生命并获得 8 点格挡；
/// 奇数回合无法打出攻击牌，偶数回合下一张攻击牌造成双倍伤害。
/// </summary>
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class NeiXiLvYuBian : ExtensionShaZhaoCardBase
{
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.BianHuaDao];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        PowerVarWithTip<LvYuFormPower>(1m)
    ];

    public NeiXiLvYuBian()
        : base(2, CardType.Power, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<LvYuFormPower>(
            choiceContext,
            Owner.Creature,
            1m,
            Owner.Creature,
            this);

        await ThreeBeastsCoordinator.NotifyBeastPlayedAsync(Owner, ThreeBeastsMask.LvYu);
    }
}

/// <summary>
/// 囫囵蓝豹变（狂蛮三怪之一 · 2费技能）
/// 偷取目标最多 3 点力量转化为你的变化道道痕；
/// 激活【蓝豹之势】：下次受到攻击伤害减半；下回合抽牌 -1。
/// </summary>
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class HuLunLanBaoBian : ExtensionShaZhaoCardBase
{
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.BianHuaDao];

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar("StealAmount", 3m),
        PowerVarWithTip<LanBaoFormPower>(1m),
        PowerVarWithTip<BianHuaDaoDaoHenPower>(0m)
    ];

    public HuLunLanBaoBian()
        : base(2, CardType.Skill, TargetType.AnyEnemy)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);

        var maxSteal = (int)DynamicVars["StealAmount"].BaseValue;
        var enemyStrength = cardPlay.Target.GetPower<StrengthPower>()?.Amount ?? 0;
        var stolen = Math.Min(maxSteal, Math.Max(0, enemyStrength));
        if (stolen > 0)
        {
            await PowerCmd.Apply<StrengthPower>(choiceContext, cardPlay.Target, -stolen, Owner.Creature, this);
            await PowerCmd.Apply<BianHuaDaoDaoHenPower>(choiceContext, Owner.Creature, stolen, Owner.Creature, this);
        }

        await PowerCmd.Apply<LanBaoFormPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
        if (Owner.Creature.GetPower<ZiYouCanQueFormPower>() is null && Owner.Creature.GetPower<LanBaoBloatPower>() is null)
            await PowerCmd.Apply<LanBaoBloatPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);

        await ThreeBeastsCoordinator.NotifyBeastPlayedAsync(Owner, ThreeBeastsMask.LanBao);
    }
}

/// <summary>
/// 自由残缺变（狂蛮压箱底传奇杀招 · 3费能力）
/// 血战披风：解除三怪全部负面限制；所有攻击伤害 +8；每回合结束回复 5 生命与 12 格挡；
/// 受到伤害减免 40% 且受击获得 2 层变化道道痕。
/// 若本场战斗未曾激活任一三怪就强行催动，先承受 12 点反噬伤害。
/// </summary>
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class ZiYouCanQueBian : ExtensionShaZhaoCardBase
{
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.BianHuaDao];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new HpLossVar(12m),
        PowerVarWithTip<ZiYouCanQueFormPower>(1m)
    ];

    public ZiYouCanQueBian()
        : base(3, CardType.Power, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (!ThreeBeastsCoordinator.HasAnyBeastActivated(Owner.Creature))
        {
            await CreatureCmd.Damage(
                choiceContext,
                Owner.Creature,
                DynamicVars.HpLoss.BaseValue,
                ValueProp.Unblockable | ValueProp.Unpowered,
                this,
                cardPlay);

            if (!Owner.Creature.IsAlive)
            {
                return;
            }
        }

        await PowerCmd.Apply<ZiYouCanQueFormPower>(
            choiceContext,
            Owner.Creature,
            1m,
            Owner.Creature,
            this);
    }
}

/// <summary>
/// 上古剑蛟变（变化道 × 剑道 · 2费能力）
/// 获得 4 层变化道道痕并立即转化为剑道道痕；
/// 此后每打出 1 张变化道或剑道牌，对随机敌人造成 4 点伤害并施加 2 层【剑痕】。
/// </summary>
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class ShangGuJianJiaoBian : ExtensionShaZhaoCardBase
{
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.BianHuaDao, GuZhenRenTags.JianDao];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        PowerVarWithTip<JianDaoDaoHenPower>(4m),
        PowerVarWithTip<JianJiaoFormPower>(1m)
    ];

    public ShangGuJianJiaoBian()
        : base(2, CardType.Power, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<BianHuaDaoDaoHenPower>(choiceContext, Owner.Creature, 4m, Owner.Creature, this);
        var bianHua = Owner.Creature.GetPower<BianHuaDaoDaoHenPower>();
        if (bianHua is not null && bianHua.Amount > 0)
        {
            var amount = bianHua.Amount;
            await PowerCmd.Remove(bianHua);
            await PowerCmd.Apply<JianDaoDaoHenPower>(choiceContext, Owner.Creature, amount, Owner.Creature, this);
            await ZhuanYiPower.TriggerConversion(Owner.Creature, Owner.Creature, this);
        }

        await PowerCmd.Apply<JianJiaoFormPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
    }
}

/// <summary>
/// 卜卦龟变化（变化道 × 智道 · 2费能力）
/// 获得 3 层变化道道痕并立即转化为智道道痕；
/// 每回合开始时获得 8 点格挡并额外抽 1 张牌。
/// </summary>
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class BuGuaGuiBianHua : ExtensionShaZhaoCardBase
{
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.BianHuaDao, GuZhenRenTags.ZhiDao];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        PowerVarWithTip<ZhiDaoDaoHenPower>(3m),
        PowerVarWithTip<BuGuaGuiFormPower>(1m)
    ];

    public BuGuaGuiBianHua()
        : base(2, CardType.Power, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<BianHuaDaoDaoHenPower>(choiceContext, Owner.Creature, 3m, Owner.Creature, this);
        var bianHua = Owner.Creature.GetPower<BianHuaDaoDaoHenPower>();
        if (bianHua is not null && bianHua.Amount > 0)
        {
            var amount = bianHua.Amount;
            await PowerCmd.Remove(bianHua);
            await PowerCmd.Apply<ZhiDaoDaoHenPower>(choiceContext, Owner.Creature, amount, Owner.Creature, this);
            await ZhuanYiPower.TriggerConversion(Owner.Creature, Owner.Creature, this);
        }

        await PowerCmd.Apply<BuGuaGuiFormPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
    }
}
