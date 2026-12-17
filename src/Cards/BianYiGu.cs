using GZR_KZB.Powers;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using STS2RitsuLib.Interop.AutoRegistration;

namespace GZR_KZB.Cards;

/// <summary>
/// 变异蛊（八转 · 变化道 · 稀有技能 · 1费）
/// 令目标肢体反叛，下次攻击后反咬本体。囫囵蓝豹变的游戏合炼材料。
/// </summary>
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class BianYiGu : ExtensionGuCardBase
{
    public override int Rank => 8;

    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.BianHuaDao];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        PowerVarWithTip<MutationBitePower>(18m),
        PowerVarWithTip<BianHuaDaoDaoHenPower>(2m)
    ];

    public BianYiGu()
        : base(1, CardType.Skill, CardRarity.Rare, TargetType.AnyEnemy, upgrades: true)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);

        await PowerCmd.Apply<MutationBitePower>(choiceContext, cardPlay.Target,
            DynamicVars["MutationBitePower"].BaseValue, Owner.Creature, this);

        await PowerCmd.Apply<BianHuaDaoDaoHenPower>(
            choiceContext,
            Owner.Creature,
            DynamicVars["BianHuaDaoDaoHenPower"].BaseValue,
            Owner.Creature,
            this);
    }

    protected override void OnUpgrade()
    {
        DynamicVars["MutationBitePower"].UpgradeValueBy(7m);
    }
}
