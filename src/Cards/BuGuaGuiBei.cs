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
/// 卜卦龟背（七转 · 变化道 · 罕见技能 · 2费）
/// 获得 15(20) 点格挡，获得 2(3) 层变化道道痕。
/// 立即将你当前的变化道道痕转化为智道道痕（触发智道留牌留能与转化联动）。
/// </summary>
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class BuGuaGuiBei : ExtensionGuCardBase
{
    public override int Rank => 7;

    public override bool GainsBlock => true;

    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.BianHuaDao];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(15m, ValueProp.Move),
        PowerVarWithTip<BianHuaDaoDaoHenPower>(2m),
        PowerVarWithTip<ZhiDaoDaoHenPower>(0m)
    ];

    public BuGuaGuiBei()
        : base(2, CardType.Skill, CardRarity.Uncommon, TargetType.Self, upgrades: true)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block.BaseValue, DynamicVars.Block.Props, cardPlay);

        await PowerCmd.Apply<BianHuaDaoDaoHenPower>(
            choiceContext,
            Owner.Creature,
            DynamicVars["BianHuaDaoDaoHenPower"].BaseValue,
            Owner.Creature,
            this);

        var bianHuaPower = Owner.Creature.GetPower<BianHuaDaoDaoHenPower>();
        if (bianHuaPower is not null && bianHuaPower.Amount > 0)
        {
            var amount = bianHuaPower.Amount;
            await PowerCmd.Remove(bianHuaPower);
            await PowerCmd.Apply<ZhiDaoDaoHenPower>(
                choiceContext,
                Owner.Creature,
                amount,
                Owner.Creature,
                this);
            await ZhuanYiPower.TriggerConversion(Owner.Creature, Owner.Creature, this);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(5m);
        DynamicVars["BianHuaDaoDaoHenPower"].UpgradeValueBy(1m);
    }
}
