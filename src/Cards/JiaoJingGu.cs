using GuZhenRen.CardPools;
using GuZhenRen.Powers;
using GuZhenRen.Tags;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using STS2RitsuLib.Interop.AutoRegistration;

namespace GZR_KZB.Cards;

/// <summary>
/// 蛟睛蛊（五转 · 变化道 · 普通技能 · 1费）
/// 抽 2(3) 张牌，给予目标 2(3) 层易伤，并获得 1 层变化道道痕。
/// （上古剑蛟变高转组件之一）
/// </summary>
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class JiaoJingGu : ExtensionGuCardBase
{
    public override int Rank => 5;

    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.BianHuaDao];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CardsVar(2),
        new PowerVar<VulnerablePower>(2m),
        PowerVarWithTip<BianHuaDaoDaoHenPower>(1m)
    ];

    public JiaoJingGu()
        : base(1, CardType.Skill, CardRarity.Common, TargetType.AnyEnemy, upgrades: true)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);

        await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.IntValue, Owner);
        await PowerCmd.Apply<VulnerablePower>(
            choiceContext,
            cardPlay.Target,
            DynamicVars["VulnerablePower"].BaseValue,
            Owner.Creature,
            this);
        await PowerCmd.Apply<BianHuaDaoDaoHenPower>(
            choiceContext,
            Owner.Creature,
            DynamicVars["BianHuaDaoDaoHenPower"].BaseValue,
            Owner.Creature,
            this);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Cards.UpgradeValueBy(1m);
        DynamicVars["VulnerablePower"].UpgradeValueBy(1m);
    }
}
