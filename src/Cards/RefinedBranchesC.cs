using GZR_KZB.Powers;
using GZR_KZB.Shazhao;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Interop.AutoRegistration;

namespace GZR_KZB.Cards;

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class MingJingGu() : BranchGu("wisdom", 1, CardType.Skill, TargetType.Self)
{
    public override int Rank => 5;
    public override bool GainsBlock => true;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(9, ValueProp.Move), new CardsVar(1)];
    protected override async Task Resolve(PlayerChoiceContext context, CardPlay play)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, play);
        var extra = Owner.Creature.Powers.OfType<ZhiDaoDaoHenPower>().Any(p => p.Amount > 0);
        var drawn = await CardPileCmd.Draw(context, DynamicVars.Cards.BaseValue + (extra ? 1 : 0), Owner);
        var first = drawn.FirstOrDefault(c => c.Pile?.Type == PileType.Hand);
        if (first != null && !first.ShouldRetainThisTurn) first.GiveSingleTurnRetain();
    }
    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(3);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class TieJiGu() : BranchGu("strength", 1, CardType.Attack, TargetType.AnyEnemy)
{
    public override int Rank => 5;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(5, ValueProp.Move)];
    protected override async Task Resolve(PlayerChoiceContext context, CardPlay play)
    {
        var strong = Owner.Creature.GetPower<StrengthPower>()?.Amount > 0;
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, play).Targeting(play.Target!)
            .WithHitCount(strong ? 3 : 2).Execute(context);
    }
    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(1);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class FeiXueGu() : BranchGu("blood", 1, CardType.Attack, TargetType.AnyEnemy)
{
    public override int Rank => 5;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new DamageVar(13, ValueProp.Move), PowerVarWithTip<XueDaoDaoHenPower>(2)];
    protected override async Task Resolve(PlayerChoiceContext context, CardPlay play)
    {
        var body = Owner.Creature;
        await PowerCmd.Apply<XueDaoDaoHenPower>(context, body, DynamicVars[nameof(XueDaoDaoHenPower)].BaseValue, body, this);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, play).Targeting(play.Target!).Execute(context);
    }
    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(5);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class XinHuoDieGu() : BranchGu("fire", 1, CardType.Attack, TargetType.AllEnemies)
{
    public override int Rank => 5;
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new DamageVar(7, ValueProp.Move), PowerVarWithTip<FenShaoPower>(2)];
    protected override async Task Resolve(PlayerChoiceContext context, CardPlay play)
    {
        var combat = CombatState!;
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, play).TargetingAllOpponents(combat).Execute(context);
        if (combat.HittableEnemies.Any()) await PowerCmd.Apply<FenShaoPower>(context, combat.HittableEnemies.ToArray(),
            DynamicVars[nameof(FenShaoPower)].BaseValue, Owner.Creature, this);
    }
    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(3);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class QueFengGu() : BranchGu("sword", 1, CardType.Attack, TargetType.AnyEnemy)
{
    public override int Rank => 5;
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new DamageVar(10, ValueProp.Move), PowerVarWithTip<JianHenPower>(3)];
    protected override async Task Resolve(PlayerChoiceContext context, CardPlay play)
    {
        var target = play.Target!;
        var marked = target.GetPower<JianHenPower>()?.Amount > 0;
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, play).Targeting(target).Execute(context);
        if (target.IsAlive) await PowerCmd.Apply<JianHenPower>(context, target, DynamicVars[nameof(JianHenPower)].BaseValue, Owner.Creature, this);
        if (marked) await CardPileCmd.Draw(context, 1, Owner);
    }
    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(3);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class MingDengGu() : BranchGu("soul", 1, CardType.Skill, TargetType.Self)
{
    public override int Rank => 5;
    public override bool GainsBlock => true;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(9, ValueProp.Move), new DynamicVar("Souls", 3)];
    protected override async Task Resolve(PlayerChoiceContext context, CardPlay play)
    {
        var body = Owner.Creature;
        var pressure = SoulPower.Pressure(body);
        await CreatureCmd.GainBlock(body, DynamicVars.Block, play);
        await SoulPower.Gain(context, body, DynamicVars["Souls"].IntValue, this);
        if (pressure) await CardPileCmd.Draw(context, 1, Owner);
    }
    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(3);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class YuShouLingGu() : BranchGu("enslavement", 1, CardType.Attack, TargetType.AnyEnemy)
{
    public override int Rank => 5;
    protected override IEnumerable<IHoverTip> AdditionalHoverTips => base.AdditionalHoverTips.Append(CanonTips.Tip("BEASTS"));
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(8, ValueProp.Move), new DynamicVar("PerUnit", 2)];
    protected override async Task Resolve(PlayerChoiceContext context, CardPlay play)
    {
        var army = Math.Min(4, BaiBaShiNu.ArmySize(Owner));
        if (army == 0) await SoulBeastPower.Rally(context, this, 1);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue + army * DynamicVars["PerUnit"].BaseValue)
            .FromCard(this, play).Targeting(play.Target!).Execute(context);
    }
    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(4);
}
