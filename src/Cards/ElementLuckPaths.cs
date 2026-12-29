using GZR_KZB.Powers;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using STS2RitsuLib.Interop.AutoRegistration;

namespace GZR_KZB.Cards;

public abstract class ElementLuckCard : LuckRollCard
{
    protected ElementLuckCard(int cost, CardRarity rarity) : base(cost, CardType.Power, rarity, TargetType.Self) { }
    public sealed override int Rank => 6;

    protected Task Grant<T>(PlayerChoiceContext context) where T : ElementLuckPower =>
        PowerCmd.Apply<T>(context, Owner.Creature, 1m, Owner.Creature, this);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class JinYunGu : ElementLuckCard
{
    public JinYunGu() : base(2, CardRarity.Rare) { }
    protected override IEnumerable<DynamicVar> CanonicalVars => [new LuckChance(30m), new EnergyVar(1)];
    protected override Task OnPlay(PlayerChoiceContext context, CardPlay play) => Grant<JinYunPower>(context);
    protected override void OnUpgrade() => DynamicVars["Chance"].UpgradeValueBy(20m);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class MuYunGu : ElementLuckCard
{
    public MuYunGu() : base(1, CardRarity.Uncommon) { }
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new LuckChance(30m), new HealVar(1m), new DynamicVar("Limit", MuYunPower.Limit)];
    protected override Task OnPlay(PlayerChoiceContext context, CardPlay play) => Grant<MuYunPower>(context);
    protected override void OnUpgrade() => DynamicVars["Chance"].UpgradeValueBy(20m);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class ShuiYunGu : ElementLuckCard
{
    public ShuiYunGu() : base(1, CardRarity.Uncommon) { }
    protected override IEnumerable<DynamicVar> CanonicalVars => [new LuckChance(50m), new CardsVar(1)];
    protected override Task OnPlay(PlayerChoiceContext context, CardPlay play) => Grant<ShuiYunPower>(context);
    protected override void OnUpgrade() => DynamicVars["Chance"].UpgradeValueBy(20m);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class HuoYunGu : ElementLuckCard
{
    public HuoYunGu() : base(2, CardRarity.Rare) { }
    protected override IEnumerable<DynamicVar> CanonicalVars => [new LuckChance(30m), PowerVarWithTip<StrengthPower>(1)];
    protected override Task OnPlay(PlayerChoiceContext context, CardPlay play) => Grant<HuoYunPower>(context);
    protected override void OnUpgrade() => DynamicVars["Chance"].UpgradeValueBy(20m);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class TuYunGu : ElementLuckCard
{
    public TuYunGu() : base(2, CardRarity.Rare) { }
    protected override IEnumerable<DynamicVar> CanonicalVars => [new LuckChance(30m), PowerVarWithTip<DexterityPower>(1)];
    protected override Task OnPlay(PlayerChoiceContext context, CardPlay play) => Grant<TuYunPower>(context);
    protected override void OnUpgrade() => DynamicVars["Chance"].UpgradeValueBy(20m);
}
