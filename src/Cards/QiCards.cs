using GZR_KZB.Core;
using GZR_KZB.Powers;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Interop.AutoRegistration;

namespace GZR_KZB.Cards;

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class XiaoJiaZiQiGu() : PathVitalGu(0)
{
    public override IEnumerable<CardTag> Tags => [ExpansionDaoTags.QiDao];
    // The same physical Vital Gu grows through all three names. Never change its ID.
    public override string Title => new LocString("cards", Id.Entry +
        (Rank < 5 ? ".noviceTitle" : Rank < 6 ? ".title" : ".immortalTitle")).GetFormattedText();
    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
        [CanonTips.Tip("QI_SEA"), CanonTips.Tip(Rank >= 6 ? "QI_VITAL_IMMORTAL" : "QI_VITAL"), .. base.AdditionalHoverTips];
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new PowerVar<QiDaoDaoHenPower>(1), new DynamicVar("Trap", 0), new DynamicVar("Extra", 0)];

    protected override void Grow(int rank)
    {
        SetPower<QiDaoDaoHenPower>(rank >= 8 ? 3 : rank >= 3 ? 2 : 1);
        SetValue("Trap", rank >= 6 ? 1 : 0);
        SetValue("Extra", rank >= 9 ? 1 : 0);
    }

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        await Give<QiDaoDaoHenPower>(context);
        if (!MetalForge.Live(play)) return;
        if (Rank >= 6) QiSea.Trap(Owner);
        await QiSea.Inhale(context, Owner);
        if (Rank >= 9 && MetalForge.Live(play)) QiSea.Grant(Owner, 1);
    }
}

// Keep the shared Basic/Strike/Defend, Exhaust and upgrade rules of the opening deck.
public abstract class QiOpening : OpeningCard
{
    private protected QiOpening(OpeningRole role, int printed) : base(OpeningFamily.Paths, role, printed, 2) { }
    public override IEnumerable<CardTag> Tags => [ExpansionDaoTags.QiDao];
    protected override IEnumerable<IHoverTip> AdditionalHoverTips => [CanonTips.Tip("QI_SEA"), .. base.AdditionalHoverTips];
}

public abstract partial class OpeningCard
{
    private async Task PlayQi(PlayerChoiceContext context, CardPlay play)
    {
        // The conditional bonuses use the same hooks for preview and actual play.
        if (Type == CardType.Attack) await Strike(context, play);
        else await Guard(play);
        if (this is StartQiBreath && MetalForge.Live(play)) await QiSea.Inhale(context, Owner);
    }
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class StartQiFist() : QiOpening(OpeningRole.Attack, 6)
{
    public override int Rank => 0;
    public override IEnumerable<CardTag> Tags => [CardTag.Strike, ExpansionDaoTags.QiDao];
    public override decimal ModifyDamageAdditive(Creature? target, decimal amount, ValueProp props,
        Creature? dealer, CardModel? cardSource, CardPlay? cardPlay) =>
        cardSource == this && props.IsPoweredAttack() && IsMutable && CombatState != null && QiSea.HasInhaled(Owner) ? 2 : 0;
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class StartQiPalm() : QiOpening(OpeningRole.Attack, 7)
{
    public override int Rank => 0;
    public override IEnumerable<CardTag> Tags => [CardTag.Strike, ExpansionDaoTags.QiDao];
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class StartQiGuard() : QiOpening(OpeningRole.Defense, 6)
{
    public override int Rank => 0;
    public override IEnumerable<CardTag> Tags => [CardTag.Defend, ExpansionDaoTags.QiDao];
    public override decimal ModifyBlockAdditive(Creature target, decimal block, ValueProp props,
        CardModel? cardSource, CardPlay? cardPlay) =>
        cardSource == this && props.IsPoweredCardOrMonsterMoveBlock() && IsMutable && CombatState != null && QiSea.Count(Owner) > 0 ? 2 : 0;
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class StartQiBreath() : QiOpening(OpeningRole.Support, 3)
{
    public override int Rank => 0;
}

public abstract class QiCard(int cost, CardType type, CardRarity rarity, TargetType target)
    : ExtensionGuCardBase(cost, type, rarity, target)
{
    public override IEnumerable<CardTag> Tags => [ExpansionDaoTags.QiDao];
    protected override IEnumerable<IHoverTip> AdditionalHoverTips
    {
        get
        {
            yield return CanonTips.Tip("QI_SEA");
            if (this is QiWallFragment or QiShearFragment) yield return CanonTips.Tip("QI_FRAGMENT");
            foreach (var tip in base.AdditionalHoverTips) yield return tip;
        }
    }
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class QiJiaGu() : QiCard(1, CardType.Skill, CardRarity.Common, TargetType.Self)
{
    public override int Rank => 2;
    public override bool GainsBlock => true;
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new BlockVar(8, ValueProp.Move), PowerVarWithTip<QiDaoDaoHenPower>(1)];
    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, play);
        if (MetalForge.Live(play))
            await PowerCmd.Apply<QiDaoDaoHenPower>(context, Owner.Creature, DynamicVars[nameof(QiDaoDaoHenPower)].BaseValue, Owner.Creature, this);
    }
    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(2);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class BaoQiGu() : QiCard(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy)
{
    public override int Rank => 2;
    private static int Spend(CardModel card) => card.IsMutable && card.CombatState != null ? Math.Clamp(card.Owner.Creature.Block, 0, 6) : 0;
    private sealed class SpendVar() : DynamicVar("Spend", 0)
    {
        public override string ToString() => (_owner is CardModel card ? Spend(card) : 0).ToString();
    }
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new CalculationBaseVar(8), new ExtraDamageVar(2), new SpendVar(),
         new CalculatedDamageVar(ValueProp.Move).WithMultiplier(static (card, _) => Spend(card))];
    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        if (!MetalForge.CanStrike(play)) return;
        var body = Owner.Creature;
        var before = body.Block;
        var price = Spend(this);
        if (price > 0) await CreatureCmd.LoseBlock(context, body, price, body);
        if (!MetalForge.CanStrike(play)) return;
        // Re-evaluating CalculatedDamage after payment would price the remaining Block.
        var paid = Math.Clamp(before - body.Block, 0, price);
        var damage = DynamicVars.CalculationBase.BaseValue + paid * DynamicVars.ExtraDamage.BaseValue;
        await DamageCmd.Attack(damage).FromCard(this, play).Targeting(play.Target!).WithHitFx(VfxCmd.slashPath).Execute(context);
    }
    protected override void OnUpgrade() => DynamicVars.CalculationBase.UpgradeValueBy(3);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class YingQiGu() : QiCard(0, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    public override int Rank => 3;
    public override bool GainsBlock => true;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(2, ValueProp.Move), PowerVarWithTip<YingQiPower>(6)];
    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, play);
        if (!MetalForge.Live(play)) return;
        await PowerCmd.Apply<YingQiPower>(context, Owner.Creature, DynamicVars[nameof(YingQiPower)].BaseValue, Owner.Creature, this);
        if (MetalForge.Live(play)) await QiSea.Inhale(context, Owner);
    }
    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(2);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class ZhaoQiGu() : QiCard(1, CardType.Power, CardRarity.Uncommon, TargetType.Self)
{
    public override int Rank => 3;
    protected override IEnumerable<DynamicVar> CanonicalVars => [PowerVarWithTip<ZhaoQiPower>(1)];
    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        await PowerCmd.Apply<ZhaoQiPower>(context, Owner.Creature, DynamicVars[nameof(ZhaoQiPower)].BaseValue, Owner.Creature, this);
        if (IsUpgraded && MetalForge.Live(play)) QiSea.Grant(Owner, 1);
    }
    protected override void OnUpgrade() { }
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class FengQiGu() : QiCard(1, CardType.Power, CardRarity.Uncommon, TargetType.Self)
{
    public override int Rank => 4;
    public override TargetType TargetType => IsUpgraded ? TargetType.AnyEnemy : TargetType.Self;
    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
        [.. base.AdditionalHoverTips, HoverTipFactory.FromPower<FengQiPower>(), HoverTipFactory.FromPower<WeakPower>()];
    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        var body = Owner.Creature;
        if (!body.HasPower<FengQiPower>()) await PowerCmd.Apply<FengQiPower>(context, body, 1, body, this);
        if (IsUpgraded && MetalForge.CanStrike(play)) await PowerCmd.Apply<WeakPower>(context, play.Target!, 1, body, this);
    }
    protected override void OnUpgrade() { }
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class YangMeiTuQiGu() : QiCard(0, CardType.Skill, CardRarity.Uncommon, TargetType.AnyEnemy)
{
    public override int Rank => 4;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override bool IsPlayable => IsInCombat && QiSea.Count(Owner) > 0;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("Loss", 2)];
    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        if (!MetalForge.CanStrike(play)) return;
        var spent = QiSea.Held(Owner).Take(2).ToArray();
        if (spent.Length == 0) return;
        await QiSea.Release(context, Owner, spent);
        if (MetalForge.CanStrike(play))
            await PowerCmd.Apply<LuDaoStrengthDownPower>(context, play.Target!, spent.Length * DynamicVars["Loss"].BaseValue, Owner.Creature, this);
    }
    protected override void OnUpgrade() => DynamicVars["Loss"].UpgradeValueBy(1);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class HuaQiXianGu() : QiCard(0, CardType.Skill, CardRarity.Rare, TargetType.AnyEnemy)
{
    public override int Rank => 6;
    public override bool GainsBlock => true;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override bool IsPlayable => IsInCombat && QiSea.Count(Owner) > 0;
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new DamageVar(12, ValueProp.Unpowered), new BlockVar(12, ValueProp.Move), new EnergyVar(1)];
    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        if (!MetalForge.Live(play)) return;
        var held = QiSea.Held(Owner).ToList();
        if (held.Count == 0) return;
        var chosen = held.Count == 1 ? held[0] : (await CardSelectCmd.FromSimpleGrid(context, held, Owner,
            new CardSelectorPrefs(SelectionScreenPrompt, 1, 1))).FirstOrDefault();
        if (chosen == null || !MetalForge.Live(play) || !QiSea.Held(Owner).Contains(chosen)) return;
        var type = chosen.Type;
        if (type == CardType.Attack && !MetalForge.CanStrike(play)) return;
        await QiSea.Release(context, Owner, [chosen]);
        if (!MetalForge.Live(play)) return;
        switch (type)
        {
            case CardType.Attack:
                if (MetalForge.CanStrike(play))
                    await CreatureCmd.Damage(context, play.Target!, DynamicVars.Damage.BaseValue, ValueProp.Unpowered, this, play);
                break;
            case CardType.Skill:
                await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, play);
                break;
            default:
                await PlayerCmd.GainEnergy(DynamicVars.Energy.BaseValue, Owner);
                break;
        }
    }
    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(4);
        DynamicVars.Block.UpgradeValueBy(4);
    }
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class QiDunXianGu() : QiCard(1, CardType.Skill, CardRarity.Rare, TargetType.Self)
{
    public override int Rank => 7;
    public override bool GainsBlock => true;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(10, ValueProp.Move)];
    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, play);
        if (MetalForge.Live(play)) await QiSea.Inhale(context, Owner, preserve: true);
    }
    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(4);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class DaQiXianGu() : QiCard(2, CardType.Power, CardRarity.Rare, TargetType.Self)
{
    public override int Rank => 8;
    protected override IEnumerable<DynamicVar> CanonicalVars => [PowerVarWithTip<DaQiPower>(3)];
    protected override Task OnPlay(PlayerChoiceContext context, CardPlay play) =>
        PowerCmd.Apply<DaQiPower>(context, Owner.Creature, DynamicVars[nameof(DaQiPower)].BaseValue, Owner.Creature, this);
    protected override void OnUpgrade() => EnergyCost.UpgradeBy(-1);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class QiWallFragment() : QiCard(1, CardType.Skill, CardRarity.Common, TargetType.Self)
{
    public override int Rank => 0;
    public override bool GainsBlock => true;
    public override bool CanBeGeneratedInCombat => false;
    public override bool CanBeGeneratedByModifiers => false;
    public override bool IsAllowedInBlitz => false;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(6, ValueProp.Move)];
    public override decimal ModifyBlockAdditive(Creature target, decimal block, ValueProp props,
        CardModel? cardSource, CardPlay? cardPlay) =>
        cardSource == this && props.IsPoweredCardOrMonsterMoveBlock() && IsMutable && CombatState != null
            ? 2 * Math.Min(4, QiSea.Count(Owner)) : 0;
    protected override Task OnPlay(PlayerChoiceContext context, CardPlay play) =>
        CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, play);
    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(3);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class QiShearFragment() : QiCard(1, CardType.Attack, CardRarity.Common, TargetType.AllEnemies)
{
    public override int Rank => 0;
    public override bool CanBeGeneratedInCombat => false;
    public override bool CanBeGeneratedByModifiers => false;
    public override bool IsAllowedInBlitz => false;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(5, ValueProp.Move)];
    public override decimal ModifyDamageAdditive(Creature? target, decimal amount, ValueProp props,
        Creature? dealer, CardModel? cardSource, CardPlay? cardPlay) =>
        cardSource == this && props.IsPoweredAttack() && IsMutable && CombatState != null ? Math.Min(4, QiSea.Kinds(Owner)) : 0;
    protected override Task OnPlay(PlayerChoiceContext context, CardPlay play) =>
        DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, play).TargetingAllOpponents(CombatState!).Execute(context);
    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(2);
}
