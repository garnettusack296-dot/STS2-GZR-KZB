using GuZhenRen.CardPools;
using GuZhenRen.Powers;
using GuZhenRen.Tags;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Interop.AutoRegistration;

namespace GZR_KZB.Cards;

/// <summary>
/// 龟息蛊（五转 · 变化道 · 普通技能 · 1费）
/// 获得 10(14) 点格挡，选择手牌中最多 1 张牌本回合保留，获得 1(2) 层变化道道痕。
/// （卜卦龟变化五转组件之一）
/// </summary>
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class GuiXiGu : ExtensionGuCardBase
{
    public override int Rank => 5;

    public override bool GainsBlock => true;

    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.BianHuaDao];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(10m, ValueProp.Move),
        PowerVarWithTip<BianHuaDaoDaoHenPower>(1m)
    ];

    public GuiXiGu()
        : base(1, CardType.Skill, CardRarity.Common, TargetType.Self, upgrades: true)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block.BaseValue, DynamicVars.Block.Props, cardPlay);

        var selected = await CardSelectCmd.FromHand(
            choiceContext,
            Owner,
            new CardSelectorPrefs(new LocString("card_selection", "GZR_KZB_SELECT_RETAIN_ONE"), 0, 1),
            static card => !card.ShouldRetainThisTurn,
            this);

        foreach (var card in selected)
        {
            card.GiveSingleTurnRetain();
        }

        await PowerCmd.Apply<BianHuaDaoDaoHenPower>(
            choiceContext,
            Owner.Creature,
            DynamicVars["BianHuaDaoDaoHenPower"].BaseValue,
            Owner.Creature,
            this);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(4m);
        DynamicVars["BianHuaDaoDaoHenPower"].UpgradeValueBy(1m);
    }
}
