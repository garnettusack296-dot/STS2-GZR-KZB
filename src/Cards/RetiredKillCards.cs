using GZR_KZB.Assets;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Content;

namespace GZR_KZB.Cards;

// Old saves resolve cards by model ID. Keep those four IDs playable, but not as
// Gu: both parents can discover Gu directly, outside the normal reward factory.
public abstract class RetiredKillCard(int cost, CardType type)
    : ModCardTemplate(cost, type, CardRarity.Token,
        type == CardType.Attack ? TargetType.AnyEnemy : TargetType.Self, showInCardLibrary: false)
{
    public sealed override bool CanBeGeneratedInCombat => false;
    public sealed override bool CanBeGeneratedByModifiers => false;
    public sealed override bool IsAllowedInBlitz => false;
    public sealed override CardAssetProfile AssetProfile => new(
        PortraitPath: ModAssetPaths.CardArtOrPlaceholder(GetType().Name));

    protected static bool Wounded(CardPlay play) => play.Target!.CurrentHp * 2 <= play.Target.MaxHp;
    protected Task Strike(PlayerChoiceContext context, CardPlay play, int hits = 1) =>
        DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, play).Targeting(play.Target!)
            .WithHitCount(hits).WithHitFx("vfx/vfx_attack_slash").Execute(context);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class ShaQiGu() : RetiredKillCard(1, CardType.Skill)
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new PowerVar<ShaDaoDaoHenPower>(1), new PowerVar<YiPower>(2)];
    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        await PowerCmd.Apply<ShaDaoDaoHenPower>(context, Owner.Creature, DynamicVars[nameof(ShaDaoDaoHenPower)].BaseValue, Owner.Creature, this);
        await PowerCmd.Apply<YiPower>(context, Owner.Creature, DynamicVars[nameof(YiPower)].BaseValue, Owner.Creature, this);
    }
    protected override void OnUpgrade() => DynamicVars[nameof(ShaDaoDaoHenPower)].UpgradeValueBy(1);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class ZhuiMingGu() : RetiredKillCard(1, CardType.Attack)
{
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(12, ValueProp.Move)];
    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        bool chase = Wounded(play);
        await Strike(context, play);
        if (chase) await CardPileCmd.Draw(context, 2, Owner);
    }
    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(3);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class JueXiGu() : RetiredKillCard(2, CardType.Attack)
{
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(18, ValueProp.Move)];
    protected override Task OnPlay(PlayerChoiceContext context, CardPlay play) => Strike(context, play, Wounded(play) ? 2 : 1);
    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(5);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class ChiXinShaGu() : RetiredKillCard(2, CardType.Attack)
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(20, ValueProp.Move), new PowerVar<ShaDaoDaoHenPower>(1)];
    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        bool execute = Wounded(play);
        await Strike(context, play);
        var marks = DynamicVars[nameof(ShaDaoDaoHenPower)].BaseValue;
        await PowerCmd.Apply<ShaDaoDaoHenPower>(context, Owner.Creature, marks, Owner.Creature, this);
        if (execute) await PowerCmd.Apply<ShaDaoDaoHenPower>(context, Owner.Creature, marks, Owner.Creature, this);
    }
    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(6);
}
