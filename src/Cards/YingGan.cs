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
/// 硬肝（八转 · 变化道 · 稀有技能 · 0费 · 消耗）
/// 失去 4(2) 点生命。获得 2 点能量、抽 2(3) 张牌、获得 2 层变化道道痕。
/// </summary>
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class YingGan : ExtensionGuCardBase
{
    public override int Rank => 8;

    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.BianHuaDao];

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new HpLossVar(4m),
        new EnergyVar(2),
        new CardsVar(2),
        PowerVarWithTip<BianHuaDaoDaoHenPower>(2m)
    ];

    public YingGan()
        : base(0, CardType.Skill, CardRarity.Rare, TargetType.Self, upgrades: true)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.Damage(
            choiceContext,
            Owner.Creature,
            DynamicVars.HpLoss.BaseValue,
            ValueProp.Unblockable | ValueProp.Unpowered,
            this,
            cardPlay);

        if (!Owner.Creature.IsAlive)
        {
            return;
        }

        await PlayerCmd.GainEnergy(DynamicVars.Energy.BaseValue, Owner);
        await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.BaseValue, Owner);
        await PowerCmd.Apply<BianHuaDaoDaoHenPower>(
            choiceContext,
            Owner.Creature,
            DynamicVars["BianHuaDaoDaoHenPower"].BaseValue,
            Owner.Creature,
            this);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.HpLoss.UpgradeValueBy(-2m);
        DynamicVars.Cards.UpgradeValueBy(1m);
    }
}
