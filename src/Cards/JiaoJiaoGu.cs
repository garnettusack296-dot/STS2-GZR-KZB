using GuZhenRen.CardPools;
using GuZhenRen.Powers;
using GuZhenRen.Tags;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Interop.AutoRegistration;

namespace GZR_KZB.Cards;

/// <summary>
/// 蛟角蛊（五转 · 变化道 · 罕见攻击 · 1费）
/// 造成 10(14) 点伤害，给予目标 3(4) 层剑痕；若目标已有剑痕或易伤，获得 1 点能量。
/// （上古剑蛟变高转组件之一）
/// </summary>
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class JiaoJiaoGu : ExtensionGuCardBase
{
    public override int Rank => 5;

    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.BianHuaDao];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(10m, ValueProp.Move),
        PowerVarWithTip<JianHenPower>(3m),
        new EnergyVar(1)
    ];

    public JiaoJiaoGu()
        : base(1, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy, upgrades: true)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);

        var hadMarkOrVuln = cardPlay.Target.GetPower<JianHenPower>() is not null
            || cardPlay.Target.GetPower<VulnerablePower>() is not null;

        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);

        if (cardPlay.Target.IsAlive)
        {
            await PowerCmd.Apply<JianHenPower>(
                choiceContext,
                cardPlay.Target,
                DynamicVars["JianHenPower"].BaseValue,
                Owner.Creature,
                this);
        }

        if (hadMarkOrVuln)
        {
            await PlayerCmd.GainEnergy(DynamicVars.Energy.IntValue, Owner);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(4m);
        DynamicVars["JianHenPower"].UpgradeValueBy(1m);
    }
}
