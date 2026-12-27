using GZR_KZB.Powers;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Interop.AutoRegistration;

namespace GZR_KZB.Cards;

// 风道：由本体道痕处理每次抽牌的全体伤害。按实际抽到的牌结算，不把抽牌请求当成抽牌成功。
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class CanFengGu : ExtensionGuCardBase
{
    public CanFengGu() : base(0, CardType.Skill, CardRarity.Common, TargetType.Self) { }
    public override int Rank => 2;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.FengDao];
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar(2), new EnergyVar(1)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var hasWind = PileType.Hand.GetPile(Owner).Cards.Any(c => GuZhenRenTagRules.HasEffectiveTag(c, GuZhenRenTags.FengDao));
        await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.BaseValue, Owner);
        if (hasWind) await PlayerCmd.GainEnergy(DynamicVars.Energy.BaseValue, Owner);
    }

    protected override void OnUpgrade() => DynamicVars.Cards.UpgradeValueBy(1m);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class LongJuanGu : ExtensionGuCardBase
{
    public LongJuanGu() : base(1, CardType.Attack, CardRarity.Common, TargetType.AllEnemies) { }
    public override int Rank => 3;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.FengDao];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(9m, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await WindFlow.Start(choiceContext, this);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, cardPlay)
            .TargetingAllOpponents(CombatState!).Execute(choiceContext);
        if (WindFlow.Live(this)) await WindFlow.Cycle(choiceContext, this, 1);
    }

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(3m);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class ZhuiFengGu : ExtensionGuCardBase
{
    public ZhuiFengGu() : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self) { }
    public override int Rank => 4;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.FengDao];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar(2)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await WindFlow.Recall(choiceContext, this);
        if (WindFlow.Live(this)) await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.BaseValue, Owner);
    }

    protected override void OnUpgrade() => DynamicVars.Cards.UpgradeValueBy(1m);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class ShanFengGu : ExtensionGuCardBase
{
    public ShanFengGu() : base(2, CardType.Skill, CardRarity.Rare, TargetType.Self) { }
    public override int Rank => 8;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.FengDao];
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars => [PowerVarWithTip<FengDaoDaoHenPower>(2m), new CardsVar(3)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await WindFlow.Start(choiceContext, this);
        await PowerCmd.Apply<FengDaoDaoHenPower>(choiceContext, Owner.Creature, DynamicVars["FengDaoDaoHenPower"].BaseValue, Owner.Creature, this);
        await WindFlow.Shuffle(choiceContext, this);
        if (WindFlow.Live(this)) await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.BaseValue, Owner);
    }

    protected override void OnUpgrade() => DynamicVars.Cards.UpgradeValueBy(1m);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class LiangFengGu : ExtensionGuCardBase
{
    public LiangFengGu() : base(1, CardType.Skill, CardRarity.Common, TargetType.AnyEnemy) { }
    public override int Rank => 2;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.FengDao];
    protected override IEnumerable<DynamicVar> CanonicalVars => [PowerVarWithTip<WeakPower>(2m)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<WeakPower>(choiceContext, cardPlay.Target!, DynamicVars["WeakPower"].BaseValue, Owner.Creature, this);
        await CardPileCmd.Draw(choiceContext, Owner.Creature.GetPower<FengDaoDaoHenPower>() != null ? 2m : 1m, Owner);
    }

    protected override void OnUpgrade() => DynamicVars["WeakPower"].UpgradeValueBy(1m);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class XuanFengGu : ExtensionGuCardBase
{
    public XuanFengGu() : base(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy) { }
    public override int Rank => 1;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.FengDao];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(6m, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var hits = PileType.Hand.GetPile(Owner).Cards.Count >= 5 || WindFlow.Discarded(this) ? 3 : 2;
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, cardPlay)
            .Targeting(cardPlay.Target!).WithHitCount(hits).Execute(choiceContext);
    }

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(2m);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class FengLiGu : ExtensionGuCardBase
{
    public FengLiGu() : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self) { }
    public override int Rank => 4;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.FengDao];
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar(2), PowerVarWithTip<FengDaoDaoHenPower>(1m)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await WindFlow.Start(choiceContext, this);
        await PowerCmd.Apply<FengDaoDaoHenPower>(choiceContext, Owner.Creature, DynamicVars["FengDaoDaoHenPower"].BaseValue, Owner.Creature, this);
        if (WindFlow.Live(this)) await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.BaseValue, Owner);
    }

    protected override void OnUpgrade() => DynamicVars.Cards.UpgradeValueBy(1);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class FengHuaGu : ExtensionGuCardBase
{
    public FengHuaGu() : base(1, CardType.Skill, CardRarity.Common, TargetType.Self) { }
    public override int Rank => 3;
    public override bool GainsBlock => true;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.FengDao];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(7m, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await WindFlow.Start(choiceContext, this);
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        if (WindFlow.Live(this)) await WindFlow.Cycle(choiceContext, this, 2);
    }

    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(3m);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class FengDun : ExtensionGuCardBase
{
    public FengDun() : base(2, CardType.Skill, CardRarity.Uncommon, TargetType.Self) { }
    public override int Rank => 0;
    public override bool GainsBlock => true;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.FengDao];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(18m, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await WindFlow.Start(choiceContext, this);
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        await WindFlow.Shed(choiceContext, this, 2);
        if (!WindFlow.Live(this)) return;
        var missing = 5 - PileType.Hand.GetPile(Owner).Cards.Count;
        if (missing > 0) await CardPileCmd.Draw(choiceContext, missing, Owner);
    }

    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(5m);
}

// 光道：闪耀必须走本体 Apply，才能同时记录闪耀历史。攻击倍率、消耗与日光保留也交给本体。
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class GuangHongGu : ExtensionGuCardBase
{
    public GuangHongGu() : base(1, CardType.Skill, CardRarity.Common, TargetType.Self) { }
    public override int Rank => 3;
    public override bool GainsBlock => true;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.GuangDao];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(9m, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var shining = Owner.Creature.GetPower<ShanYaoPower>() != null;
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        await CardPileCmd.Draw(choiceContext, shining ? 2 : 1, Owner);
    }

    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(3m);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class LvYaoGu : ExtensionGuCardBase
{
    public LvYaoGu() : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self) { }
    public override int Rank => 4;
    public override bool GainsBlock => true;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.GuangDao];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(9m, ValueProp.Move), PowerVarWithTip<ShanYaoPower>(1m)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner.Creature.GetPower<PoisonPower>() is { } poison) await PowerCmd.Remove(poison);
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        await ShanYaoPower.Apply(choiceContext, Owner.Creature, DynamicVars["ShanYaoPower"].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(3m);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class BaoYueGuangWangGu : ExtensionGuCardBase
{
    public BaoYueGuangWangGu() : base(2, CardType.Attack, CardRarity.Rare, TargetType.AllEnemies) { }
    public override int Rank => 5;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.GuangDao];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(16m, ValueProp.Move), PowerVarWithTip<GuangDaoDaoHenPower>(1m)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<GuangDaoDaoHenPower>(choiceContext, Owner.Creature, DynamicVars["GuangDaoDaoHenPower"].BaseValue, Owner.Creature, this);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, cardPlay).TargetingAllOpponents(CombatState!).Execute(choiceContext);
        if (WindFlow.Live(this)) await PowerCmd.Apply<RefractionPower>(choiceContext, Owner.Creature, 1, Owner.Creature, this);
    }

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(4m);
}

// 偷道：不直接发金币。所有窃金都走本体的未格挡攻击判定及每场30金币上限。
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class DaDaoXianGu : ExtensionGuCardBase
{
    public DaDaoXianGu() : base(1, CardType.Skill, CardRarity.Rare, TargetType.AnyEnemy) { }
    public override int Rank => 7;
    public override bool GainsBlock => true;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.TouDao];
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars => [PowerVarWithTip<TouDaoDaoHenPower>(2m), new DynamicVar("Steal", 8)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<TouDaoDaoHenPower>(choiceContext, Owner.Creature, DynamicVars["TouDaoDaoHenPower"].BaseValue, Owner.Creature, this);
        await StealBlock(choiceContext, cardPlay);
        await Theft.Snatch(choiceContext, cardPlay);
        var support = PileType.Draw.GetPile(Owner).Cards.FirstOrDefault(c => c is not StolenMove &&
            GuZhenRenTagRules.HasEffectiveTag(c, GuZhenRenTags.TouDao));
        if (support != null && PileType.Hand.GetPile(Owner).Cards.Count < CardPile.MaxCardsInHand)
            await CardPileCmd.Add(support, PileType.Hand);
    }

    protected override void OnUpgrade() => DynamicVars["Steal"].UpgradeValueBy(4);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class DaoQuXianGu : ExtensionGuCardBase
{
    public DaoQuXianGu() : base(1, CardType.Skill, CardRarity.Rare, TargetType.AnyEnemy) { }
    public override int Rank => 6;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.TouDao];
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new PowerVar<StrengthPower>(2), new CardsVar(2)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await Theft.TakeStrength(choiceContext, cardPlay, DynamicVars[nameof(StrengthPower)].IntValue);
        await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.BaseValue, Owner);
        if (Owner.Creature.GetPower<TouDaoDaoHenPower>() != null) await PlayerCmd.GainEnergy(1m, Owner);
    }

    protected override void OnUpgrade() => DynamicVars.Cards.UpgradeValueBy(1m);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class DuBoGu : ExtensionGuCardBase
{
    public DuBoGu() : base(0, CardType.Skill, CardRarity.Common, TargetType.Self) { }
    public override int Rank => 0; // 盗天所留，未核得具体转数；不套用二转凡蛊。
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.TouDao];
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar(2), new EnergyVar(1)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner.RunState.Rng.Niche.NextInt(2) == 0) await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.BaseValue, Owner);
        else await PlayerCmd.GainEnergy(DynamicVars.Energy.BaseValue, Owner);
    }

    protected override void OnUpgrade() => DynamicVars.Cards.UpgradeValueBy(1m);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class DaDaoGuiShou : ExtensionGuCardBase
{
    public DaDaoGuiShou() : base(1, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy) { }
    public override int Rank => 0;
    public override bool GainsBlock => true;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.TouDao];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(7m, ValueProp.Move), new DynamicVar("Steal", 9m)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var target = cardPlay.Target!;
        await StealBlock(choiceContext, cardPlay);
        if (target.IsAlive) await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, cardPlay).Targeting(target).Execute(choiceContext);
        if (Owner.Creature.IsAlive) await Theft.TakeStrength(choiceContext, cardPlay, 1);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(3m);
        DynamicVars["Steal"].UpgradeValueBy(2m);
    }
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class WuXiangShou : ExtensionGuCardBase
{
    public WuXiangShou() : base(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy) { }
    public override int Rank => 0;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.TouDao];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(4m, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await Theft.Snatch(choiceContext, cardPlay);
        if (cardPlay.Target is { IsAlive: true } target && Owner.Creature.IsAlive)
            await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, cardPlay).Targeting(target).WithHitCount(2).Execute(choiceContext);
    }

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(2m);
}

// 两张九转杀招仅取其藏身、避祸之意，做成低转残式，不复刻或发放本体同名遗物。
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class ShenBuZhi : ExtensionGuCardBase
{
    public ShenBuZhi() : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self) { }
    public override int Rank => 0;
    public override bool GainsBlock => true;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.TouDao];
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(11m, ValueProp.Move), PowerVarWithTip<ArtifactPower>(1m)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        await PowerCmd.Apply<ArtifactPower>(choiceContext, Owner.Creature, DynamicVars["ArtifactPower"].BaseValue, Owner.Creature, this);
        var hidden = PileType.Exhaust.GetPile(Owner).Cards.LastOrDefault(c => c is StolenMove);
        if (hidden != null && PileType.Hand.GetPile(Owner).Cards.Count < CardPile.MaxCardsInHand)
            await CardPileCmd.Add(hidden, PileType.Hand);
    }

    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(4m);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class GuiBuJue : ExtensionGuCardBase
{
    public GuiBuJue() : base(0, CardType.Skill, CardRarity.Common, TargetType.AnyEnemy) { }
    public override int Rank => 0;
    public override bool GainsBlock => true;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.TouDao];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(4m, ValueProp.Move), new PowerVar<WeakPower>(1)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var exposed = cardPlay.Target!.GetPower<VulnerablePower>() != null || Theft.Holding(this);
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        if (exposed && cardPlay.Target.IsAlive)
            await PowerCmd.Apply<WeakPower>(choiceContext, cardPlay.Target, DynamicVars["WeakPower"].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(2m);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class JianMianBuXiangShi : ExtensionGuCardBase
{
    public JianMianBuXiangShi() : base(1, CardType.Skill, CardRarity.Common, TargetType.AnyEnemy) { }
    public override int Rank => 0;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.TouDao];
    protected override IEnumerable<DynamicVar> CanonicalVars => [PowerVarWithTip<VulnerablePower>(2m), PowerVarWithTip<TouDaoDaoHenPower>(1m)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<VulnerablePower>(choiceContext, cardPlay.Target!, DynamicVars["VulnerablePower"].BaseValue, Owner.Creature, this);
        await PowerCmd.Apply<TouDaoDaoHenPower>(choiceContext, Owner.Creature, DynamicVars["TouDaoDaoHenPower"].BaseValue, Owner.Creature, this);
        if (Theft.Holding(this)) await CardPileCmd.Draw(choiceContext, 1, Owner);
    }

    protected override void OnUpgrade() => DynamicVars["VulnerablePower"].UpgradeValueBy(1m);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class ZeiChao : ExtensionGuCardBase
{
    protected override bool ShowXianGuHoverTip => false; // 仙蛊屋，不重复标作单只仙蛊。
    public ZeiChao() : base(2, CardType.Skill, CardRarity.Rare, TargetType.Self) { }
    public override int Rank => 8;
    public override bool GainsBlock => true;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.TouDao, GuZhenRenTags.XianGuWu];
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new BlockVar(14m, ValueProp.Move), PowerVarWithTip<TouDaoDaoHenPower>(1m), PowerVarWithTip<ThiefDenPower>(1)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        await PowerCmd.Apply<TouDaoDaoHenPower>(choiceContext, Owner.Creature, DynamicVars["TouDaoDaoHenPower"].BaseValue, Owner.Creature, this);
        if (!Owner.Creature.HasPower<ThiefDenPower>())
            await PowerCmd.Apply<ThiefDenPower>(choiceContext, Owner.Creature, 1, Owner.Creature, this);
        if (cardPlay.IsFirstInSeries && !IsDupe && !IsClone && CombatState is { } combat)
            await CardPileCmd.AddGeneratedCardToCombat(combat.CreateCard<StolenEdge>(Owner), PileType.Hand, Owner);
    }

    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(5m);
}
