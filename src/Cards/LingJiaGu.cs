using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Interop.AutoRegistration;

namespace GZR_KZB.Cards;

/// <summary>
/// 龟甲蛊（五转 · 变化道 · 罕见技能 · 1费）
/// 获得 9(12) 点格挡，抽 1 张牌。每有 1 层智道或变化道道痕，额外获得 2(3) 点格挡。
/// （卜卦龟变化五转组件之一）
/// </summary>
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class LingJiaGu : ExtensionGuCardBase
{
    public override int Rank => 5;

    public override bool GainsBlock => true;

    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.BianHuaDao];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(9m, ValueProp.Move),
        new CardsVar(1),
        new DynamicVar("ExtraBlock", 2m)
    ];

    public LingJiaGu()
        : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self, upgrades: true)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var bianHua = Owner.Creature.GetPower<BianHuaDaoDaoHenPower>()?.Amount ?? 0;
        // Kai keeps temporary wisdom in a separate subclass; GetPower<T> only returns the first.
        var zhiDao = Owner.Creature.Powers.OfType<ZhiDaoDaoHenPower>().Sum(p => Math.Max(0, p.Amount));
        var totalStacks = Math.Max(0, bianHua) + zhiDao;

        var totalBlock = DynamicVars.Block.BaseValue + totalStacks * DynamicVars["ExtraBlock"].BaseValue;
        await CreatureCmd.GainBlock(Owner.Creature, totalBlock, DynamicVars.Block.Props, cardPlay);
        await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.BaseValue, Owner);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(3m);
        DynamicVars["ExtraBlock"].UpgradeValueBy(1m);
    }
}
