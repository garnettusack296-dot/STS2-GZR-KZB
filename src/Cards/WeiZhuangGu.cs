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
/// 伪装蛊（三转 · 变化道 · 普通技能 · 1费）
/// 获得 5(8) 点格挡，抽 1 张牌。若你当前拥有任意非变化道道痕，再获得 1(2) 层变化道道痕并多抽 1 张牌。
/// </summary>
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class WeiZhuangGu : ExtensionGuCardBase
{
    public override int Rank => 3;

    public override bool GainsBlock => true;

    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.BianHuaDao];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(5m, ValueProp.Move),
        new CardsVar(1),
        PowerVarWithTip<BianHuaDaoDaoHenPower>(1m)
    ];

    public WeiZhuangGu()
        : base(1, CardType.Skill, CardRarity.Common, TargetType.Self, upgrades: true)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var hasOtherDaoHen = Owner.Creature.Powers
            .OfType<AbstractDaoHenPower>()
            .Any(static p => p.Amount > 0);

        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block.BaseValue, DynamicVars.Block.Props, cardPlay);
        await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.BaseValue, Owner);

        if (hasOtherDaoHen)
        {
            await PowerCmd.Apply<BianHuaDaoDaoHenPower>(
                choiceContext,
                Owner.Creature,
                DynamicVars["BianHuaDaoDaoHenPower"].BaseValue,
                Owner.Creature,
                this);
            await CardPileCmd.Draw(choiceContext, 1m, Owner);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(3m);
        DynamicVars["BianHuaDaoDaoHenPower"].UpgradeValueBy(1m);
    }
}
