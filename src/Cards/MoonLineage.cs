using GZR_KZB.Powers;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Interop.AutoRegistration;

namespace GZR_KZB.Cards;

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class YueMangGu() : RefinedGu(1, CardType.Attack, TargetType.AnyEnemy)
{
    public override int Rank => 2;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.GuangDao];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(14, ValueProp.Move)];

    protected override Task OnPlay(PlayerChoiceContext context, CardPlay play) =>
        DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, play)
            .Targeting(play.Target!).WithHitFx(VfxCmd.slashPath).Execute(context);

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(4);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class YueNiShang() : RefinedGu(1, CardType.Attack, TargetType.AnyEnemy)
{
    public override int Rank => 2;
    public override bool GainsBlock => true;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.GuangDao];
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new BlockVar(8, ValueProp.Move), new DamageVar(7, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, play);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, play)
            .Targeting(play.Target!).WithHitFx(VfxCmd.slashPath).Execute(context);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(2);
        DynamicVars.Damage.UpgradeValueBy(2);
    }
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class YueXuanGu() : RefinedGu(1, CardType.Attack, TargetType.AnyEnemy)
{
    public override int Rank => 2;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.GuangDao, GuZhenRenTags.FengDao];
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new DamageVar(10, ValueProp.Move | ValueProp.Unblockable)];

    protected override Task OnPlay(PlayerChoiceContext context, CardPlay play) =>
        Shazhao.ExtensionShaZhaoCardBase.PiercingHit(this, context, play, DynamicVars.Damage.BaseValue);

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(3);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class YueHenGu() : RefinedGu(1, CardType.Attack, TargetType.AnyEnemy)
{
    public override int Rank => 2;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.GuangDao];
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new DamageVar(7, ValueProp.Move), PowerVarWithTip<VulnerablePower>(1)];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        var target = play.Target!;
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, play)
            .Targeting(target).WithHitFx(VfxCmd.slashPath).Execute(context);
        if (target.IsAlive)
            await PowerCmd.Apply<VulnerablePower>(context, target,
                DynamicVars["VulnerablePower"].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(2);
        DynamicVars["VulnerablePower"].UpgradeValueBy(1);
    }
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class DouShuaiDengGu() : RefinedGu(0, CardType.Skill, TargetType.Self)
{
    public override int Rank => 4;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.MuDao];
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Retain, CardKeyword.Exhaust];
    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
        base.AdditionalHoverTips.Append(HoverTipFactory.FromPower<HuiChunPower>());
    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar(2), new EnergyVar(1)];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        // 沿用兜率花出牌时的补给判定；灯中只收这次实际抽到、仍在手中的牌。
        var hand = PileType.Hand.GetPile(Owner);
        var supplied = Owner.Creature.HasPower<HuiChunPower>() ||
            hand.Cards.Any(c => c.Tags.Contains(GuZhenRenTags.ShiDao));
        var drawn = await CardPileCmd.Draw(context, DynamicVars.Cards.BaseValue, Owner);
        foreach (var card in drawn)
            if (hand.Cards.Contains(card) && !card.ShouldRetainThisTurn) card.GiveSingleTurnRetain();
        if (supplied) await PlayerCmd.GainEnergy(DynamicVars.Energy.BaseValue, Owner);
    }

    protected override void OnUpgrade() => DynamicVars.Cards.UpgradeValueBy(1);
}
