using GZR_KZB.Powers;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Interop.AutoRegistration;

namespace GZR_KZB.Cards;

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class FeiQian : LuckRollCard
{
    public FeiQian() : base(0, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy) { }
    public override int Rank => 0;
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new DamageVar(8m, ValueProp.Move), new LuckChance(80m)];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        if (play.Target is not { IsAlive: true } target || target.CombatState != CombatState) return;
        var hits = await LuckRoll.Times(context, play);
        if (hits > 0 && target.IsAlive && Owner.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
            await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, play)
                .Targeting(target).WithHitCount(hits).Execute(context);
    }

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(3m);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class BiHuo : LuckRollCard
{
    public BiHuo() : base(0, CardType.Skill, CardRarity.Common, TargetType.Self) { }
    public override int Rank => 0;
    public override bool GainsBlock => true;
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new BlockVar(6m, ValueProp.Move), new LuckChance(80m)];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        var times = await LuckRoll.Times(context, play);
        for (var i = 0; i < times && Owner.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding; i++)
            await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, play);
    }

    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(2m);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class NaYun : ExtensionGuCardBase
{
    public NaYun() : base(1, CardType.Skill, CardRarity.Common, TargetType.Self) { }
    public override int Rank => 0;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.YunDao];
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    public override bool GainsBlock => true;
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new BlockVar(8m, ValueProp.Move), new DynamicVar("Luck", 1m)];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, play);
        await LuckRoll.Gain(context, play, DynamicVars["Luck"].IntValue);
    }

    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(3m);
}

// 手动出牌查 IsPlayable，自动打出只走 ShouldPlay。实际结算仍须逐次支付，不能复用前一次的检查。
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class SanYun : ExtensionGuCardBase
{
    public SanYun() : base(0, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy) { }
    public override int Rank => 0;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.YunDao];
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new DamageVar(9m, ValueProp.Move), new DynamicVar("Luck", 1m)];
    protected override bool IsPlayable => IsInCombat && LuckRoll.Stock(Owner) >= DynamicVars["Luck"].IntValue;
    public override bool ShouldPlay(CardModel card, AutoPlayType autoPlayType) =>
        card != this || autoPlayType == AutoPlayType.None || IsPlayable;

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        if (play.Target is not { IsAlive: true } target || target.CombatState != CombatState ||
            !await LuckRoll.Spend(context, play, DynamicVars["Luck"].IntValue)) return;
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, play).Targeting(target).Execute(context);
        await CardPileCmd.Draw(context, 1m, Owner);
        await ZouYunPower.Trigger(context, play);
    }

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(3m);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class XiaoZai : ExtensionGuCardBase
{
    public XiaoZai() : base(0, CardType.Skill, CardRarity.Common, TargetType.Self) { }
    public override int Rank => 0;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.YunDao];
    public override bool GainsBlock => true;
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new BlockVar(10m, ValueProp.Move), new DynamicVar("Luck", 1m)];
    protected override bool IsPlayable => IsInCombat && LuckRoll.Stock(Owner) >= DynamicVars["Luck"].IntValue;
    public override bool ShouldPlay(CardModel card, AutoPlayType autoPlayType) =>
        card != this || autoPlayType == AutoPlayType.None || IsPlayable;

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        if (!await LuckRoll.Spend(context, play, DynamicVars["Luck"].IntValue)) return;
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, play);
        await ZouYunPower.Trigger(context, play);
    }

    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(4m);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class PoYun : ExtensionGuCardBase
{
    public PoYun() : base(1, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy) { }
    public override int Rank => 0;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.YunDao];
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new DamageVar(32m, ValueProp.Move), new DynamicVar("Luck", 3m)];
    protected override bool IsPlayable => IsInCombat && LuckRoll.Stock(Owner) >= DynamicVars["Luck"].IntValue;
    public override bool ShouldPlay(CardModel card, AutoPlayType autoPlayType) =>
        card != this || autoPlayType == AutoPlayType.None || IsPlayable;

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        if (play.Target is not { IsAlive: true } target || target.CombatState != CombatState ||
            !await LuckRoll.Spend(context, play, DynamicVars["Luck"].IntValue)) return;
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, play).Targeting(target).Execute(context);
        await ZouYunPower.Trigger(context, play);
    }

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(10m);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class ZouYunGu : ExtensionGuCardBase
{
    public ZouYunGu() : base(1, CardType.Power, CardRarity.Uncommon, TargetType.Self) { }
    public override int Rank => 6;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.YunDao];
    protected override IEnumerable<DynamicVar> CanonicalVars => [PowerVarWithTip<ZouYunPower>(3m)];

    protected override Task OnPlay(PlayerChoiceContext context, CardPlay play) =>
        PowerCmd.Apply<ZouYunPower>(context, Owner.Creature, DynamicVars["ZouYunPower"].BaseValue, Owner.Creature, this);

    protected override void OnUpgrade() => DynamicVars["ZouYunPower"].UpgradeValueBy(2m);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class ShiYunGu : ExtensionGuCardBase
{
    public ShiYunGu() : base(1, CardType.Power, CardRarity.Uncommon, TargetType.Self) { }
    public override int Rank => 6;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.YunDao];
    protected override IEnumerable<DynamicVar> CanonicalVars => [PowerVarWithTip<ShiYunPower>(2m)];

    protected override Task OnPlay(PlayerChoiceContext context, CardPlay play) =>
        PowerCmd.Apply<ShiYunPower>(context, Owner.Creature, DynamicVars["ShiYunPower"].BaseValue, Owner.Creature, this);

    protected override void OnUpgrade() => DynamicVars["ShiYunPower"].UpgradeValueBy(1m);
}
