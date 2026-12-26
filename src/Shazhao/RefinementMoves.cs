using GZR_KZB.Cards;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Interop.AutoRegistration;

namespace GZR_KZB.Shazhao;

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class JingMianDianMang() : ExtensionShaZhaoCardBase(1, CardType.Attack, TargetType.AnyEnemy, true)
{
    public override IEnumerable<CardTag> Tags => [ExpansionDaoTags.LianDao];
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new DynamicVar("Grind", 12), new DamageVar(5, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        var target = play.Target!;
        await Refine.Add(context, this, 1);
        if (!target.IsAlive) return;
        var grind = Math.Min(target.Block, DynamicVars["Grind"].IntValue);
        if (grind > 0) await CreatureCmd.LoseBlock(context, target, grind, Owner.Creature);
        if (target.IsAlive)
            await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, play).Targeting(target).WithHitCount(3).Execute(context);
    }

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(1);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class LongXingBingXue() : ExtensionShaZhaoCardBase(1, CardType.Skill, TargetType.Self, true)
{
    public override IEnumerable<CardTag> Tags => [ExpansionDaoTags.LianDao];
    public override bool GainsBlock => true;
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new BlockVar(12, ValueProp.Move), new PowerVar<BlockNextTurnPower>(8)];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        var body = Owner.Creature;
        await CreatureCmd.GainBlock(body, DynamicVars.Block, play);
        await PowerCmd.Apply<BlockNextTurnPower>(context, body, DynamicVars[nameof(BlockNextTurnPower)].BaseValue, body, this);
        await Refine.Add(context, this, 1);
    }

    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(4);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class MenLeiShiGu() : ExtensionShaZhaoCardBase(2, CardType.Attack, TargetType.AllEnemies, true)
{
    public override IEnumerable<CardTag> Tags => [ExpansionDaoTags.LianDao];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(7, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        // Opening the furnace spends Heat; count the beats before adding the last point.
        var hits = Refine.Heat(Owner.Creature) >= 2 ? 4 : 3;
        var combat = CombatState!;
        await Refine.Add(context, this, 1);
        if (combat.HittableEnemies.Any())
            await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, play)
                .TargetingAllOpponents(combat).WithHitCount(hits).Execute(context);
    }

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(1);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class SiHaiJieZhun() : ExtensionShaZhaoCardBase(1, CardType.Skill, TargetType.AllEnemies, true)
{
    public override IEnumerable<CardTag> Tags => [ExpansionDaoTags.LianDao];
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new PowerVar<WeakPower>(2), new PowerVar<VulnerablePower>(2), new PowerVar<StrengthPower>(2)];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        var combat = CombatState!;
        var body = Owner.Creature;
        var empowered = Refine.Marks(body) >= 4;
        await PowerCmd.Apply<WeakPower>(context, combat.HittableEnemies.ToArray(), DynamicVars[nameof(WeakPower)].BaseValue, body, this);
        await PowerCmd.Apply<VulnerablePower>(context, combat.HittableEnemies.ToArray(), DynamicVars[nameof(VulnerablePower)].BaseValue, body, this);
        if (empowered) await PowerCmd.Apply<StrengthPower>(context, body, DynamicVars[nameof(StrengthPower)].BaseValue, body, this);
    }

    protected override void OnUpgrade()
    {
        DynamicVars[nameof(WeakPower)].UpgradeValueBy(1);
        DynamicVars[nameof(VulnerablePower)].UpgradeValueBy(1);
    }
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class YingXue() : ExtensionShaZhaoCardBase(0, CardType.Skill, TargetType.Self, true)
{
    public override IEnumerable<CardTag> Tags => [ExpansionDaoTags.LianDao];
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar(2)];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        var card = PileType.Discard.GetPile(Owner).Cards.LastOrDefault(c =>
            c is not YingXue && GuZhenRenTagRules.HasEffectiveTag(c, ExpansionDaoTags.LianDao));
        if (card != null)
        {
            await CardPileCmd.Add(card, PileType.Hand);
            if (card.Pile?.Type == PileType.Hand && card.IsUpgradable) CardCmd.Upgrade(card);
        }
        await CardPileCmd.Draw(context, DynamicVars.Cards.BaseValue, Owner);
    }

    protected override void OnUpgrade() => DynamicVars.Cards.UpgradeValueBy(1);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class TuiYiBuHaiKuoTianKong() : ExtensionShaZhaoCardBase(1, CardType.Skill, TargetType.Self, true)
{
    public override IEnumerable<CardTag> Tags => [ExpansionDaoTags.LianDao];
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Retain, CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new EnergyVar(2), new PowerVar<DrawCardsNextTurnPower>(2)];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        var body = Owner.Creature;
        await Refine.Mark(context, this, 2);
        await PowerCmd.Apply<EnergyNextTurnPower>(context, body, DynamicVars.Energy.BaseValue, body, this);
        await PowerCmd.Apply<DrawCardsNextTurnPower>(context, body, DynamicVars[nameof(DrawCardsNextTurnPower)].BaseValue, body, this);
    }

    protected override void OnUpgrade() => DynamicVars[nameof(DrawCardsNextTurnPower)].UpgradeValueBy(1);
}
