using GZR_KZB.Powers;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Interop.AutoRegistration;

namespace GZR_KZB.Cards;

// 预览和实掷都交给本体；转运、运算、厄运及道痕修改的是同一张战斗牌。
public abstract class LuckRollCard : ExtensionGuCardBase, IProbabilityCard
{
    protected LuckRollCard(int cost, CardType type, CardRarity rarity, TargetType target)
        : base(cost, type, rarity, target) { }

    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.YunDao];
    public override IEnumerable<CardKeyword> CanonicalKeywords => [GuZhenRenKeywords.GaiLv];
    public void IncreaseBaseChance(decimal percentagePoints)
    {
        var chance = DynamicVars["Chance"];
        chance.BaseValue = Math.Clamp(chance.BaseValue + percentagePoints, 0m, 100m);
    }
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class ChaYunGu : LuckRollCard
{
    public ChaYunGu() : base(0, CardType.Skill, CardRarity.Common, TargetType.Self) { }
    public override int Rank => IsUpgraded ? 6 : 5;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new LuckChance(30m)];
    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        var top = PileType.Draw.GetPile(Owner).Cards.Take(2).ToList();
        if (PileType.Hand.GetPile(Owner).Cards.Count >= CardPile.MaxCardsInHand ||
            top.Count == 0 && PileType.Discard.GetPile(Owner).IsEmpty) return;
        var both = await LuckRoll.Try(context, play);
        if (both || top.Count < 2)
        {
            await CardPileCmd.Draw(context, both ? 2 : 1, Owner);
            return;
        }
        var prefs = new CardSelectorPrefs(new LocString("card_selection", "GZR_KZB_SELECT_LUCK"), 1, 1);
        var choice = await CardSelectCmd.FromSimpleGrid(context, top, Owner, prefs);
        if (choice.FirstOrDefault() is { } selected) await CardPileCmd.Add(selected, PileType.Hand);
    }
    protected override void OnUpgrade() => DynamicVars["Chance"].UpgradeValueBy(25m);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class YinYunGu : LuckRollCard
{
    public YinYunGu() : base(1, CardType.Skill, CardRarity.Common, TargetType.Self) { }
    public override int Rank => 6;
    public override bool GainsBlock => true;
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new BlockVar(10m, ValueProp.Move), new LuckChance(55m), PowerVarWithTip<ArtifactPower>(1)];
    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, play);
        if (await LuckRoll.Try(context, play)) await PowerCmd.Apply<ArtifactPower>(context, Owner.Creature,
            DynamicVars["ArtifactPower"].BaseValue, Owner.Creature, this);
    }
    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(3m);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class ZhaoZaiGu : ExtensionGuCardBase
{
    public ZhaoZaiGu() : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self) { }
    public override int Rank => 7;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.YunDao];
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars => [PowerVarWithTip<YunDaoDaoHenPower>(5m)];
    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        var disaster = CombatState!.HittableEnemies.Select(e => e.GetPower<VulnerablePower>()).FirstOrDefault(p => p is { Amount: > 0 });
        if (disaster != null) await PowerCmd.Decrement(disaster);
        await PowerCmd.Apply<VulnerablePower>(context, Owner.Creature, 1m, Owner.Creature, this);
        await PowerCmd.Apply<YunDaoDaoHenPower>(context, Owner.Creature,
            DynamicVars["YunDaoDaoHenPower"].BaseValue, Owner.Creature, this);
        await CardPileCmd.Draw(context, 2m, Owner);
    }
    protected override void OnUpgrade() => DynamicVars["YunDaoDaoHenPower"].UpgradeValueBy(2m);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class YingYunGu : LuckRollCard
{
    public YingYunGu() : base(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy) { }
    public override int Rank => 8;
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new DamageVar(8m, ValueProp.Move), new LuckChance(55m)];
    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        if (play.Target is not { IsAlive: true } target || target.CombatState != CombatState) return;
        var hits = await LuckRoll.Try(context, play) ? 3 : 1;
        if (target.IsAlive && Owner.Creature.IsAlive && CombatState != null)
            await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, play)
                .Targeting(target).WithHitCount(hits).Execute(context);
    }
    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(3m);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class DuanYunGu : LuckRollCard
{
    public DuanYunGu() : base(1, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy) { }
    public override int Rank => IsUpgraded ? 7 : 6;
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new DamageVar(12m, ValueProp.Move), new LuckChance(65m), new PowerVar<VulnerablePower>(2m)];
    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        ArgumentNullException.ThrowIfNull(play.Target);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, play).Targeting(play.Target).Execute(context);
        if (Owner.Creature.GetPower<LinkedLuckPower>() is { } link)
        {
            await PowerCmd.Remove(link);
            LuckRoll.RefreshHand(Owner);
            if (CombatState is not { } state) return;
            foreach (var enemy in state.HittableEnemies.ToArray())
                await PowerCmd.Apply<VulnerablePower>(context, enemy, DynamicVars["VulnerablePower"].BaseValue, Owner.Creature, this);
        }
        else if (play.Target.IsAlive && await LuckRoll.Try(context, play))
            await PowerCmd.Apply<VulnerablePower>(context, play.Target, DynamicVars["VulnerablePower"].BaseValue, Owner.Creature, this);
    }
    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(3m);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class QiYunGu : LuckRollCard
{
    public QiYunGu() : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self) { }
    public override int Rank => 6;
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new LuckChance(50m), new EnergyVar(1), new DynamicVar("Increase", 20m)];
    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        await CardPileCmd.Draw(context, 1m, Owner);
        ProbabilitySystem.IncreaseHandProbabilities(Owner, DynamicVars["Increase"].BaseValue);
        if (await LuckRoll.Try(context, play)) await PlayerCmd.GainEnergy(DynamicVars.Energy.BaseValue, Owner);
    }
    protected override void OnUpgrade() => DynamicVars["Increase"].UpgradeValueBy(10m);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class LianYunGu : LuckRollCard
{
    public LianYunGu() : base(2, CardType.Attack, CardRarity.Uncommon, TargetType.AllEnemies) { }
    public override int Rank => 6;
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new DamageVar(17m, ValueProp.Move), new LuckChance(70m), new PowerVar<WeakPower>(2m)];
    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, play)
            .TargetingAllOpponents(CombatState!).Execute(context);
        // 连运只掷一次，不按敌人数反复触发转运。
        if (CombatState is not { } state || !state.HittableEnemies.Any()) return;
        if (Owner.Creature.GetPower<LinkedLuckPower>() == null)
            await PowerCmd.Apply<LinkedLuckPower>(context, Owner.Creature, 1, Owner.Creature, this);
        if (!await LuckRoll.Try(context, play)) return;
        foreach (var enemy in state.HittableEnemies.ToList())
            await PowerCmd.Apply<WeakPower>(context, enemy, DynamicVars["WeakPower"].BaseValue, Owner.Creature, this);
    }
    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(4m);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class MingYunGu : ExtensionGuCardBase
{
    public MingYunGu() : base(1, CardType.Power, CardRarity.Rare, TargetType.Self) { }
    public override int Rank => 0;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.YunDao];
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [PowerVarWithTip<YunDaoDaoHenPower>(4m), PowerVarWithTip<ZhuanYunPower>(6m)];
    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        await PowerCmd.Apply<YunDaoDaoHenPower>(context, Owner.Creature,
            DynamicVars["YunDaoDaoHenPower"].BaseValue, Owner.Creature, this);
        await PowerCmd.Apply<ZhuanYunPower>(context, Owner.Creature,
            DynamicVars["ZhuanYunPower"].BaseValue, Owner.Creature, this);
        await LuckRoll.Foresee(context, play);
    }
    protected override void OnUpgrade() => DynamicVars["YunDaoDaoHenPower"].UpgradeValueBy(3m);
}

// A practice form can complete a pair, but only a real Gu can capture or be refined.
public abstract class RulePathCard : ExtensionGuCardBase
{
    protected RulePathCard(int cost, CardType type, CardRarity rarity, TargetType target)
        : base(cost, type, rarity, target) { }
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.LuDao];
    internal static bool HasCompass(CardModel source) => HasPair<GuiGu, StartCircle>(source);
    internal static bool HasSquare(CardModel source) => HasPair<JuGu, StartSquare>(source);
    private static bool HasPair<TGu, TForm>(CardModel source) where TGu : CardModel where TForm : CardModel =>
        CardPile.GetCards(source.Owner, PileType.Hand, PileType.Discard)
            .Any(c => (c is TGu || c is TForm) && GuZhenRenTagRules.HasEffectiveTag(c, GuZhenRenTags.LuDao));

    protected async Task<bool> CaptureOne()
    {
        var gu = PileType.Draw.GetPile(Owner).Cards.FirstOrDefault(c => c is GuZhenRenCardTemplate { Rank: > 0 }
            && c.Rarity is CardRarity.Common or CardRarity.Uncommon or CardRarity.Rare
            && !c.Tags.Contains(GuZhenRenTags.XianGuWu));
        if (gu == null) return false;
        await CardPileCmd.Add(gu, PileType.Hand);
        return true;
    }
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class GuiGu : RulePathCard
{
    public GuiGu() : base(1, CardType.Skill, CardRarity.Common, TargetType.Self) { }
    public override int Rank => 0;
    public override bool GainsBlock => true;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(10m, ValueProp.Move)];
    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        var paired = HasSquare(this);
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, play);
        if (paired) await CardPileCmd.Draw(context, await CaptureOne() ? 1 : 2, Owner);
    }
    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(3m);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class JuGu : RulePathCard
{
    public JuGu() : base(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy) { }
    public override int Rank => 0;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(12m, ValueProp.Move)];
    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        ArgumentNullException.ThrowIfNull(play.Target);
        var paired = HasCompass(this);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, play).Targeting(play.Target).Execute(context);
        if (paired && CombatState?.HittableEnemies.Any() == true) await CaptureOne();
    }
    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(3m);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class HengGu : RulePathCard
{
    public HengGu() : base(2, CardType.Power, CardRarity.Rare, TargetType.Self) { }
    public override int Rank => IsUpgraded ? 8 : 7;
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [PowerVarWithTip<LuDaoDaoHenPower>(2m), PowerVarWithTip<RuleEchoPower>(1)];
    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        await PowerCmd.Apply<LuDaoDaoHenPower>(context, Owner.Creature,
            DynamicVars["LuDaoDaoHenPower"].BaseValue, Owner.Creature, this);
        if (!Owner.Creature.HasPower<RuleEchoPower>())
            await PowerCmd.Apply<RuleEchoPower>(context, Owner.Creature, 1, Owner.Creature, this);
    }
    protected override void OnUpgrade() => EnergyCost.UpgradeBy(-1);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class GongBeiGu : RulePathCard
{
    public GongBeiGu() : base(1, CardType.Skill, CardRarity.Rare, TargetType.Self) { }
    public override int Rank => 5;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new PowerVar<BurstPower>(1m)];
    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        await PowerCmd.Apply<BurstPower>(context, Owner.Creature, DynamicVars["BurstPower"].BaseValue, Owner.Creature, this);
    }
    protected override void OnUpgrade() => DynamicVars["BurstPower"].UpgradeValueBy(1m);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class GongBeiAttackGu : RulePathCard
{
    public GongBeiAttackGu() : base(1, CardType.Skill, CardRarity.Rare, TargetType.Self) { }
    public override int Rank => 5;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar(1)];
    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        await CardPileCmd.Draw(context, DynamicVars.Cards.BaseValue, Owner);
        await PowerCmd.Apply<DoubleDamagePower>(context, Owner.Creature, 1m, Owner.Creature, this);
    }
    protected override void OnUpgrade() => DynamicVars.Cards.UpgradeValueBy(1);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class DaGu : RulePathCard
{
    public DaGu() : base(1, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy) { }
    public override int Rank => 7;
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new DamageVar(10m, ValueProp.Move), PowerVarWithTip<RuleFloorPower>(8)];
    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, play).Targeting(play.Target!).Execute(context);
        if (Owner.Creature.IsAlive && CombatState?.HittableEnemies.Any() == true)
            await RuleFloorPower.Grant(context, this, DynamicVars[nameof(RuleFloorPower)].IntValue);
    }
    protected override void OnUpgrade() => DynamicVars[nameof(RuleFloorPower)].UpgradeValueBy(2m);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class XiaoGu : RulePathCard
{
    public XiaoGu() : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.AnyEnemy) { }
    public override int Rank => 7;
    public override bool GainsBlock => true;
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new BlockVar(6m, ValueProp.Move), PowerVarWithTip<RuleLimitPower>(6)];
    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, play);
        if (play.Target is { IsAlive: true } enemy)
            await PowerCmd.Apply<RuleLimitPower>(context, enemy, DynamicVars[nameof(RuleLimitPower)].BaseValue, Owner.Creature, this);
    }
    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(2);
        DynamicVars[nameof(RuleLimitPower)].UpgradeValueBy(3);
    }
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class GuiJuGu : RulePathCard
{
    public GuiJuGu() : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self) { }
    public override int Rank => 0;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar(2), PowerVarWithTip<RuleChainPower>(1)];
    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        await CaptureOne();
        await CardPileCmd.Draw(context, DynamicVars["Cards"].BaseValue, Owner);
        foreach (var card in PileType.Hand.GetPile(Owner).Cards.Where(c => c.IsUpgradable &&
                     c is not AbstractBenMingGuCard && GuZhenRenTagRules.HasEffectiveTag(c, GuZhenRenTags.LuDao)).ToList())
            CardCmd.Upgrade(card);
        await PowerCmd.Apply<RuleChainPower>(context, Owner.Creature, 1, Owner.Creature, this);
    }
    protected override void OnUpgrade() => DynamicVars["Cards"].UpgradeValueBy(1m);
}

// 炼天魔尊按有效道标签匹配，候选必须是 1~5 转可生成常规蛊。舍利只升级战斗手牌。
public abstract class WormPathCard : ExtensionGuCardBase
{
    protected override IEnumerable<MegaCrit.Sts2.Core.HoverTips.IHoverTip> AdditionalHoverTips =>
        CanonTips.Group(base.AdditionalHoverTips, Tags.Contains(ExpansionDaoTags.RenDao) ? "HUMAN" : "GROUP");

    protected WormPathCard(int cost, CardType type, CardRarity rarity, TargetType target)
        : base(cost, type, rarity, target) { }
    public override IEnumerable<CardTag> Tags =>
        this is QingTongSheLiGu or ChiTieSheLiGu or BaiYinSheLiGu or HuangJinSheLiGu or ZiJingSheLiGu
            ? [GuZhenRenTags.GuChongDao, ExpansionDaoTags.RenDao]
            : [GuZhenRenTags.GuChongDao];
    protected int SpentWorms => PileType.Exhaust.GetPile(Owner).Cards.Count(card =>
        GuZhenRenTagRules.HasEffectiveTag(card, GuZhenRenTags.GuChongDao));
    protected async Task UpgradeOne(PlayerChoiceContext context)
    {
        if (await CardSelectCmd.FromHandForUpgrade(context, Owner, this) is { } card) CardCmd.Upgrade(card);
    }
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class QingTongSheLiGu : WormPathCard
{
    public QingTongSheLiGu() : base(0, CardType.Skill, CardRarity.Common, TargetType.Self) { }
    public override int Rank => 1;
    public override bool GainsBlock => true;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(5m, ValueProp.Move)];
    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, play);
        await UpgradeOne(context);
    }
    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(3m);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class BaiYinSheLiGu : WormPathCard
{
    public BaiYinSheLiGu() : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self) { }
    public override int Rank => 3;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar(3)];
    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        await CardPileCmd.Draw(context, DynamicVars["Cards"].BaseValue, Owner);
        await UpgradeOne(context);
    }
    protected override void OnUpgrade() => DynamicVars["Cards"].UpgradeValueBy(1m);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class HuangJinSheLiGu : WormPathCard
{
    public HuangJinSheLiGu() : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self) { }
    public override int Rank => 4;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new PowerVar<StrengthPower>(2m)];
    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        await PowerCmd.Apply<StrengthPower>(context, Owner.Creature, DynamicVars["StrengthPower"].BaseValue, Owner.Creature, this);
        await UpgradeOne(context);
    }
    protected override void OnUpgrade() => DynamicVars["StrengthPower"].UpgradeValueBy(1m);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class ZiJingSheLiGu : WormPathCard
{
    public ZiJingSheLiGu() : base(1, CardType.Skill, CardRarity.Rare, TargetType.Self) { }
    public override int Rank => 5;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        await CardPileCmd.Draw(context, 2m, Owner);
        foreach (var card in PileType.Hand.GetPile(Owner).Cards.Where(c => c.IsUpgradable).ToList())
            CardCmd.Upgrade(card);
    }
    protected override void OnUpgrade() => EnergyCost.UpgradeBy(-1);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class QiangQuGu : WormPathCard
{
    public QiangQuGu() : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.AnyEnemy) { }
    public override int Rank => 2;
    public override bool GainsBlock => true;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar(2), new DynamicVar("Steal", 12)];
    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        if (await StealBlock(context, play) == 0 && SpentWorms == 0)
            await PowerCmd.Apply<VulnerablePower>(context, Owner.Creature, 1, Owner.Creature, this);
        await CardPileCmd.Draw(context, DynamicVars["Cards"].BaseValue, Owner);
    }
    protected override void OnUpgrade() => DynamicVars["Cards"].UpgradeValueBy(1m);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class BaiChongJian : WormPathCard
{
    public BaiChongJian() : base(0, CardType.Skill, CardRarity.Common, TargetType.Self) { }
    public override int Rank => 2;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new PowerVar<DrawCardsNextTurnPower>(1m)];
    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        // A refinement intermediate, not an energy source or a free new Gu.
        var gu = PileType.Discard.GetPile(Owner).Cards.LastOrDefault(c => c is GuZhenRenCardTemplate { Rank: 3 }
            && c.Rarity is CardRarity.Common or CardRarity.Uncommon or CardRarity.Rare);
        if (gu != null) await CardPileCmd.Add(gu, PileType.Draw, CardPilePosition.Top);
        await PowerCmd.Apply<DrawCardsNextTurnPower>(context, Owner.Creature,
            DynamicVars["DrawCardsNextTurnPower"].BaseValue, Owner.Creature, this);
    }
    protected override void OnUpgrade() => DynamicVars["DrawCardsNextTurnPower"].UpgradeValueBy(1m);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class JinCanGu : WormPathCard
{
    public JinCanGu() : base(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy) { }
    public override int Rank => 3;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(12m, ValueProp.Move)];
    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        ArgumentNullException.ThrowIfNull(play.Target);
        var emerged = SpentWorms > 0;
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, play).Targeting(play.Target).Execute(context);
        if (emerged && play.Target.IsAlive) await PowerCmd.Apply<VulnerablePower>(context, play.Target, 1m, Owner.Creature, this);
    }
    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(3m);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class FengGu : WormPathCard
{
    public FengGu() : base(1, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy) { }
    public override int Rank => 3;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(5m, ValueProp.Move)];
    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        var enemy = play.Target!;
        if (enemy.Block > 0) await CreatureCmd.LoseBlock(context, enemy, Math.Min(enemy.Block, 5), Owner.Creature);
        if (!enemy.IsAlive) return;
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, play)
            .Targeting(enemy).WithHitCount(2 + Math.Min(SpentWorms, 2)).Execute(context);
    }
    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(1m);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class BaiYuGu : WormPathCard
{
    public BaiYuGu() : base(1, CardType.Skill, CardRarity.Common, TargetType.Self) { }
    public override int Rank => 2;
    public override bool GainsBlock => true;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(10m, ValueProp.Move)];
    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        var refined = PileType.Hand.GetPile(Owner).Cards.Any(card => card.IsUpgraded);
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, play);
        if (refined) await PowerCmd.Apply<BlockNextTurnPower>(context, Owner.Creature, 4m, Owner.Creature, this);
    }
    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(3m);
}
