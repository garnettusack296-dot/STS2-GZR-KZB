using GuZhenRen.CardPools;
using GuZhenRen.Tags;
using GZR_KZB.Core;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Interop.AutoRegistration;

namespace GZR_KZB.Cards;

/// <summary>
/// 蛟鳞蛊（五转 · 变化道 · 普通技能 · 1费）
/// 获得 9(12) 点格挡。本回合你每触发过 1 次道痕转化，额外获得 4(6) 点格挡。
/// （上古剑蛟变高转组件之一）
/// </summary>
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class JiaoLinGu : ExtensionGuCardBase
{
    public override int Rank => 5;

    public override bool GainsBlock => true;

    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.BianHuaDao];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(9m, ValueProp.Move),
        new DynamicVar("ExtraBlock", 4m)
    ];

    public JiaoLinGu()
        : base(1, CardType.Skill, CardRarity.Common, TargetType.Self, upgrades: true)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var conversions = DaoHenConversionTracker.GetConversionsThisTurn(Owner.Creature);
        var totalBlock = DynamicVars.Block.BaseValue + conversions * DynamicVars["ExtraBlock"].BaseValue;
        await CreatureCmd.GainBlock(Owner.Creature, totalBlock, DynamicVars.Block.Props, cardPlay);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(3m);
        DynamicVars["ExtraBlock"].UpgradeValueBy(2m);
    }
}
