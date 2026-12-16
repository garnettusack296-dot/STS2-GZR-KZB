using GuZhenRen.CardPools;
using GuZhenRen.Powers;
using GuZhenRen.Tags;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Interop.AutoRegistration;

namespace GZR_KZB.Cards;

/// <summary>
/// 蛟爪蛊（五转 · 变化道 · 普通攻击 · 1费）
/// 造成 12(16) 点伤害。获得 2(3) 层变化道道痕。
/// （上古剑蛟变高转组件之一）
/// </summary>
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class JiaoZhuaGu : ExtensionGuCardBase
{
    public override int Rank => 5;

    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.BianHuaDao];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(12m, ValueProp.Move),
        PowerVarWithTip<BianHuaDaoDaoHenPower>(2m)
    ];

    public JiaoZhuaGu()
        : base(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy, upgrades: true)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);

        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);

        await PowerCmd.Apply<BianHuaDaoDaoHenPower>(
            choiceContext,
            Owner.Creature,
            DynamicVars["BianHuaDaoDaoHenPower"].BaseValue,
            Owner.Creature,
            this);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(4m);
        DynamicVars["BianHuaDaoDaoHenPower"].UpgradeValueBy(1m);
    }
}
