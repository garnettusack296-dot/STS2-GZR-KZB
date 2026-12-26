using GZR_KZB.Core;
using GZR_KZB.Powers;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Interop.AutoRegistration;

namespace GZR_KZB.Cards;

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class JinLinGu() : BranchGu("metal", 1, CardType.Skill, TargetType.Self)
{
    public override int Rank => 5;
    public override bool GainsBlock => true;
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new BlockVar(9, ValueProp.Move), PowerVarWithTip<JinDaoDaoHenPower>(1)];

    protected override async Task Resolve(PlayerChoiceContext context, CardPlay play)
    {
        var body = Owner.Creature;
        var guarded = body.Block > 0;
        await CreatureCmd.GainBlock(body, DynamicVars.Block, play);
        await PowerCmd.Apply<JinDaoDaoHenPower>(context, body, DynamicVars[nameof(JinDaoDaoHenPower)].BaseValue, body, this);
        if (guarded) await CardPileCmd.Draw(context, 1, Owner);
    }

    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(3);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class LingYaGu() : BranchGu("wood", 1, CardType.Skill, TargetType.Self)
{
    public override int Rank => 5;
    public override bool GainsBlock => true;
    // Like other Renewal sources, this must not recharge healing on each reshuffle.
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new BlockVar(9, ValueProp.Move), PowerVarWithTip<HuiChunPower>(2)];

    protected override async Task Resolve(PlayerChoiceContext context, CardPlay play)
    {
        var body = Owner.Creature;
        await CreatureCmd.GainBlock(body, DynamicVars.Block, play);
        await PowerCmd.Apply<HuiChunPower>(context, body, DynamicVars[nameof(HuiChunPower)].BaseValue, body, this);
    }

    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(3);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class CengLuanGu() : BranchGu("earth", 1, CardType.Attack, TargetType.AnyEnemy)
{
    public override int Rank => 5;
    public override bool GainsBlock => true;
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [PowerVarWithTip<JiTuPower>(5), new BlockVar(6, ValueProp.Move), new DamageVar(10, ValueProp.Move)];

    protected override async Task Resolve(PlayerChoiceContext context, CardPlay play)
    {
        var body = Owner.Creature;
        var fortified = body.GetPower<JiTuPower>() is { Amount: > 0 };
        await PowerCmd.Apply<JiTuPower>(context, body, DynamicVars[nameof(JiTuPower)].BaseValue, body, this);
        if (fortified) await CreatureCmd.GainBlock(body, DynamicVars.Block, play);
        if (body.IsAlive && play.Target is { IsAlive: true } target)
            await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, play).Targeting(target).Execute(context);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(2);
        DynamicVars.Damage.UpgradeValueBy(3);
    }
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class BaiGuZhenGu() : BranchGu("bone", 1, CardType.Attack, TargetType.AnyEnemy)
{
    public override int Rank => 5;
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [PowerVarWithTip<GuDaoDaoHenPower>(1), new DamageVar(10, ValueProp.Move), new DynamicVar("Bonus", 8)];

    protected override async Task Resolve(PlayerChoiceContext context, CardPlay play)
    {
        var body = Owner.Creature;
        if (body.GetPower<GuDaoDaoHenPower>() is not { Amount: > 0 })
            await PowerCmd.Apply<GuDaoDaoHenPower>(context, body, DynamicVars[nameof(GuDaoDaoHenPower)].BaseValue, body, this);

        // Read actual Thorns after the parent grants them; never grant them a second time here.
        if (!body.IsAlive || play.Target is not { IsAlive: true } target) return;
        var bonus = Math.Clamp(body.GetPower<ThornsPower>()?.Amount ?? 0, 0, DynamicVars["Bonus"].IntValue);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue + bonus).FromCard(this, play).Targeting(target).Execute(context);
    }

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(4);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class LiuCaiGu() : BranchGu("light", 1, CardType.Skill, TargetType.Self)
{
    public override int Rank => 5;
    public override bool GainsBlock => true;
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new BlockVar(9, ValueProp.Move), PowerVarWithTip<ShanYaoPower>(1)];

    protected override async Task Resolve(PlayerChoiceContext context, CardPlay play)
    {
        var body = Owner.Creature;
        await CreatureCmd.GainBlock(body, DynamicVars.Block, play);
        await ShanYaoPower.Apply(context, body, DynamicVars[nameof(ShanYaoPower)].BaseValue, body, this);
        var attack = PileType.Draw.GetPile(Owner).Cards.FirstOrDefault(card =>
            card.Type == CardType.Attack && GuZhenRenTagRules.HasEffectiveTag(card, GuZhenRenTags.GuangDao));
        if (attack != null) await CardPileCmd.Add(attack, PileType.Hand);
    }

    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(3);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class DongShiGu() : BranchGu("time", 1, CardType.Skill, TargetType.Self)
{
    public override int Rank => 5;
    public override bool GainsBlock => true;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Retain];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(9, ValueProp.Move)];

    protected override async Task Resolve(PlayerChoiceContext context, CardPlay play)
    {
        var body = Owner.Creature;
        await CreatureCmd.GainBlock(body, DynamicVars.Block, play);
        foreach (var backlash in body.Powers.OfType<HouHuanSelfDelayPower>().ToArray())
            await PowerCmd.ModifyAmount(context, backlash, 1, body, this);
        await ZhouDaoDelayHelper.AdvanceAllDelaysAsync(context, body, 1, includePlayer: false);
    }

    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(3);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class HuanLinGu() : BranchGu("change", 1, CardType.Attack, TargetType.AnyEnemy)
{
    public override int Rank => 5;
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [PowerVarWithTip<BianHuaDaoDaoHenPower>(2), PowerVarWithTip<JinDaoDaoHenPower>(0), new DamageVar(10, ValueProp.Move)];

    protected override async Task Resolve(PlayerChoiceContext context, CardPlay play)
    {
        var body = Owner.Creature;
        var guarded = body.Block > 0;
        await PowerCmd.Apply<BianHuaDaoDaoHenPower>(context, body, DynamicVars[nameof(BianHuaDaoDaoHenPower)].BaseValue, body, this);
        if (guarded) await DaoHenRestoration.ConvertAll<JinDaoDaoHenPower>(context, this);
        if (body.IsAlive && play.Target is { IsAlive: true } target)
            await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, play).Targeting(target).Execute(context);
    }

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(4);
}
