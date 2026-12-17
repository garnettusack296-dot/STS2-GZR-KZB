using GZR_KZB.Core;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Interop.AutoRegistration;

namespace GZR_KZB.Cards;

/// <summary>
/// 卜卦龟背（七转 · 变化道 · 罕见技能 · 2费）
/// 获得 21(26) 点格挡，获得 2(3) 层变化道道痕。
/// 单用护背，配合龟类组件才模拟整龟变化、转化临时智道道痕。
/// </summary>
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class BuGuaGuiBei : ExtensionGuCardBase
{
    public override int Rank => 7;

    public override bool GainsBlock => true;

    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.BianHuaDao];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(21m, ValueProp.Move),
        PowerVarWithTip<BianHuaDaoDaoHenPower>(2m),
        PowerVarWithTip<ZhiDaoDaoHenPower>(0m)
    ];

    public BuGuaGuiBei()
        : base(2, CardType.Skill, CardRarity.Uncommon, TargetType.Self, upgrades: true)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var paired = PileType.Hand.GetPile(Owner).Cards.Any(c => c is GuiXiGu or LingJiaGu);
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block.BaseValue, DynamicVars.Block.Props, cardPlay);

        await PowerCmd.Apply<BianHuaDaoDaoHenPower>(
            choiceContext,
            Owner.Creature,
            DynamicVars["BianHuaDaoDaoHenPower"].BaseValue,
            Owner.Creature,
            this);

        if (paired) await DaoHenRestoration.ConvertAll<ConvertedWisdom>(choiceContext, this);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(5m);
        DynamicVars["BianHuaDaoDaoHenPower"].UpgradeValueBy(1m);
    }
}
