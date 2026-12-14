using GuZhenRen.CardPools;
using GuZhenRen.Powers;
using GuZhenRen.Tags;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Interop.AutoRegistration;

namespace GZR_KZB.Cards;

// 木道：草人复生、花中封存与林地伏击。手牌条件在结算前取样。
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class CaoRenGu : ExtensionGuCardBase
{
    public CaoRenGu() : base(1, CardType.Skill, CardRarity.Common, TargetType.Self) { }
    public override int Rank => IsUpgraded ? 2 : 1;
    public override bool GainsBlock => true;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.MuDao];
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new BlockVar(5m, ValueProp.Move), new PowerVar<BlockNextTurnPower>(3m)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        await PowerCmd.Apply<BlockNextTurnPower>(choiceContext, Owner.Creature,
            DynamicVars["BlockNextTurnPower"].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade() => DynamicVars["BlockNextTurnPower"].UpgradeValueBy(3m);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class DiZangHuaGu : ExtensionGuCardBase
{
    public DiZangHuaGu() : base(0, CardType.Skill, CardRarity.Uncommon, TargetType.Self) { }
    public override int Rank => IsUpgraded ? 3 : 2;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.MuDao];
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [PowerVarWithTip<MuDaoDaoHenPower>(1m), new PowerVar<DrawCardsNextTurnPower>(1m)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<MuDaoDaoHenPower>(choiceContext, Owner.Creature,
            DynamicVars["MuDaoDaoHenPower"].BaseValue, Owner.Creature, this);
        var keep = await CardSelectCmd.FromHand(choiceContext, Owner,
            new CardSelectorPrefs(new LocString("card_selection", "GZR_KZB_SELECT_RETAIN_ONE"), 0, 1),
            static card => !card.ShouldRetainThisTurn, this);
        foreach (var card in keep) card.GiveSingleTurnRetain();
        await PowerCmd.Apply<DrawCardsNextTurnPower>(choiceContext, Owner.Creature,
            DynamicVars["DrawCardsNextTurnPower"].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade() => DynamicVars["DrawCardsNextTurnPower"].UpgradeValueBy(1m);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class JiaoLeiTuDouGu : ExtensionGuCardBase
{
    public JiaoLeiTuDouGu() : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self) { }
    public override int Rank => IsUpgraded ? 3 : 2;
    public override bool GainsBlock => true;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.MuDao];
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new BlockVar(4m, ValueProp.Move), new PowerVar<ChoBarbsPower>(5m)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        await PowerCmd.Apply<ChoBarbsPower>(choiceContext, Owner.Creature,
            DynamicVars["ChoBarbsPower"].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade() => DynamicVars["ChoBarbsPower"].UpgradeValueBy(3m);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class DouShuaiHua : ExtensionGuCardBase
{
    public DouShuaiHua() : base(0, CardType.Skill, CardRarity.Uncommon, TargetType.Self) { }
    public override int Rank => IsUpgraded ? 4 : 3;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.MuDao];
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Retain, CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar(1), new EnergyVar(1)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var hasFood = PileType.Hand.GetPile(Owner).Cards.Any(c => c.Tags.Contains(GuZhenRenTags.ShiDao));
        await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.BaseValue, Owner);
        if (hasFood) await PlayerCmd.GainEnergy(DynamicVars.Energy.BaseValue, Owner);
    }

    protected override void OnUpgrade() => DynamicVars.Cards.UpgradeValueBy(1m);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class HuaBaoGu : ExtensionGuCardBase
{
    public HuaBaoGu() : base(1, CardType.Skill, CardRarity.Common, TargetType.Self) { }
    public override int Rank => IsUpgraded ? 4 : 3;
    public override bool GainsBlock => true;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.MuDao];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(4m, ValueProp.Move), new EnergyVar(1)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        await PowerCmd.Apply<EnergyNextTurnPower>(choiceContext, Owner.Creature,
            DynamicVars.Energy.BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(3m);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class CaoMuJieBingGu : ExtensionGuCardBase
{
    public CaoMuJieBingGu() : base(2, CardType.Attack, CardRarity.Rare, TargetType.AllEnemies) { }
    public override int Rank => IsUpgraded ? 5 : 4;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.MuDao];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(5m, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var allies = PileType.Hand.GetPile(Owner).Cards.Count(c => c != this && c.Tags.Contains(GuZhenRenTags.MuDao));
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, cardPlay)
            .TargetingAllOpponents(CombatState!).WithHitCount(2 + Math.Min(allies, 2)).Execute(choiceContext);
    }

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(1m);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class QingTengGu : ExtensionGuCardBase
{
    public QingTengGu() : base(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy) { }
    public override int Rank => IsUpgraded ? 3 : 2;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.MuDao];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(6m, ValueProp.Move), new PowerVar<WeakPower>(1m)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, cardPlay)
            .Targeting(cardPlay.Target).Execute(choiceContext);
        if (cardPlay.Target.IsAlive)
            await PowerCmd.Apply<WeakPower>(choiceContext, cardPlay.Target,
                DynamicVars["WeakPower"].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(2m);
        DynamicVars["WeakPower"].UpgradeValueBy(1m);
    }
}

// 土道：积土只留存已有格挡，先蓄后攻；五转凡蛊强化数值而不升仙。
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class ShaKengGu : ExtensionGuCardBase
{
    public ShaKengGu() : base(0, CardType.Skill, CardRarity.Common, TargetType.Self) { }
    public override int Rank => IsUpgraded ? 2 : 1;
    public override bool GainsBlock => true;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.TuDao];
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new BlockVar(5m, ValueProp.Move), PowerVarWithTip<JiTuPower>(3m)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        await PowerCmd.Apply<JiTuPower>(choiceContext, Owner.Creature,
            DynamicVars["JiTuPower"].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(3m);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class PanShiGu : ExtensionGuCardBase
{
    public PanShiGu() : base(1, CardType.Skill, CardRarity.Common, TargetType.Self) { }
    public override int Rank => IsUpgraded ? 3 : 2;
    public override bool GainsBlock => true;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.TuDao];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(7m, ValueProp.Move), new CardsVar(1)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var fortified = Owner.Creature.GetPower<JiTuPower>() is { Amount: > 0 };
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        if (fortified) await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.BaseValue, Owner);
    }

    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(3m);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class LingTuGu : ExtensionGuCardBase
{
    public LingTuGu() : base(1, CardType.Power, CardRarity.Uncommon, TargetType.Self) { }
    public override int Rank => IsUpgraded ? 5 : 4;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.TuDao];
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [PowerVarWithTip<TuDaoDaoHenPower>(1m), PowerVarWithTip<JiTuPower>(4m)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<TuDaoDaoHenPower>(choiceContext, Owner.Creature,
            DynamicVars["TuDaoDaoHenPower"].BaseValue, Owner.Creature, this);
        await PowerCmd.Apply<JiTuPower>(choiceContext, Owner.Creature,
            DynamicVars["JiTuPower"].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade() => DynamicVars["TuDaoDaoHenPower"].UpgradeValueBy(1m);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class TuBaWangGu : ExtensionGuCardBase
{
    public TuBaWangGu() : base(2, CardType.Power, CardRarity.Rare, TargetType.Self) { }
    public override int Rank => 5;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.TuDao];
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new PowerVar<RitualPower>(1m), new PowerVar<StrengthPower>(1m)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var grounded = Owner.Creature.Block > 0;
        await PowerCmd.Apply<RitualPower>(choiceContext, Owner.Creature,
            DynamicVars["RitualPower"].BaseValue, Owner.Creature, this);
        if (grounded)
            await PowerCmd.Apply<StrengthPower>(choiceContext, Owner.Creature,
                DynamicVars["StrengthPower"].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade() => DynamicVars["StrengthPower"].UpgradeValueBy(2m);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class ShanQiuJuKuiGu : ExtensionGuCardBase
{
    public ShanQiuJuKuiGu() : base(2, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy) { }
    public override int Rank => 5;
    public override bool GainsBlock => true;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.TuDao];
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new DamageVar(10m, ValueProp.Move), new BlockVar(7m, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        var hits = Owner.Creature.Block >= 7 ? 2 : 1;
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, cardPlay)
            .Targeting(cardPlay.Target).WithHitCount(hits).Execute(choiceContext);
    }

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(3m);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class ShiQiaoGu : ExtensionGuCardBase
{
    public ShiQiaoGu() : base(0, CardType.Skill, CardRarity.Uncommon, TargetType.Self) { }
    public override int Rank => IsUpgraded ? 4 : 3;
    public override bool GainsBlock => true;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.TuDao];
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new BlockVar(8m, ValueProp.Move), new EnergyVar(1), new PowerVar<FrailPower>(2m)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        await PlayerCmd.GainEnergy(DynamicVars.Energy.BaseValue, Owner);
        await PowerCmd.Apply<FrailPower>(choiceContext, Owner.Creature,
            DynamicVars["FrailPower"].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade() => DynamicVars.Energy.UpgradeValueBy(1m);
}

// 食道：酒虫提纯真元，茶饭备战，攻击收尾。可反复抽牌的四味酒虫只在下回合返还能量。
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class JiuChong : ExtensionGuCardBase
{
    public JiuChong() : base(0, CardType.Skill, CardRarity.Common, TargetType.Self) { }
    public override int Rank => IsUpgraded ? 2 : 1;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.ShiDao];
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new EnergyVar(1), new PowerVar<VigorPower>(4m)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var paired = PileType.Hand.GetPile(Owner).Cards.Any(c => c != this && c.Tags.Contains(GuZhenRenTags.ShiDao));
        await PlayerCmd.GainEnergy(DynamicVars.Energy.BaseValue, Owner);
        if (paired)
            await PowerCmd.Apply<VigorPower>(choiceContext, Owner.Creature,
                DynamicVars["VigorPower"].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade() => DynamicVars.Energy.UpgradeValueBy(1m);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class SiWeiJiuChong : ExtensionGuCardBase
{
    public SiWeiJiuChong() : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self) { }
    public override int Rank => IsUpgraded ? 3 : 2;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.ShiDao];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar(2), new EnergyVar(1)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var paired = PileType.Hand.GetPile(Owner).Cards.Any(c => c != this && c.Tags.Contains(GuZhenRenTags.ShiDao));
        await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.BaseValue, Owner);
        if (paired)
            await PowerCmd.Apply<EnergyNextTurnPower>(choiceContext, Owner.Creature,
                DynamicVars.Energy.BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade() => DynamicVars.Cards.UpgradeValueBy(1m);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class JiuYanJiuChong : ExtensionGuCardBase
{
    public JiuYanJiuChong() : base(1, CardType.Power, CardRarity.Uncommon, TargetType.Self) { }
    public override int Rank => IsUpgraded ? 5 : 4;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.ShiDao];
    protected override IEnumerable<DynamicVar> CanonicalVars => [PowerVarWithTip<ShiDaoDaoHenPower>(2m), new EnergyVar(1)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<ShiDaoDaoHenPower>(choiceContext, Owner.Creature,
            DynamicVars["ShiDaoDaoHenPower"].BaseValue, Owner.Creature, this);
        await PowerCmd.Apply<EnergyNextTurnPower>(choiceContext, Owner.Creature,
            DynamicVars.Energy.BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade() => DynamicVars.Energy.UpgradeValueBy(1m);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class ChaGu : ExtensionGuCardBase
{
    public ChaGu() : base(0, CardType.Skill, CardRarity.Common, TargetType.Self) { }
    public override int Rank => IsUpgraded ? 2 : 1;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.ShiDao];
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar(1), new PowerVar<VigorPower>(5m)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var wounded = Owner.Creature.CurrentHp * 2 <= Owner.Creature.MaxHp;
        await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.BaseValue, Owner);
        if (wounded)
            await PowerCmd.Apply<VigorPower>(choiceContext, Owner.Creature,
                DynamicVars["VigorPower"].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade() => DynamicVars.Cards.UpgradeValueBy(1m);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class JiuNangHuaGu : ExtensionGuCardBase
{
    public JiuNangHuaGu() : base(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy) { }
    public override int Rank => IsUpgraded ? 2 : 1;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.ShiDao];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(6m, ValueProp.Move), new PowerVar<VigorPower>(3m)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, cardPlay)
            .Targeting(cardPlay.Target).Execute(choiceContext);
        if (Owner.Creature.IsAlive)
            await PowerCmd.Apply<VigorPower>(choiceContext, Owner.Creature,
                DynamicVars["VigorPower"].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade() => DynamicVars["VigorPower"].UpgradeValueBy(3m);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class JinXiuShiHeGu : ExtensionGuCardBase
{
    public JinXiuShiHeGu() : base(1, CardType.Skill, CardRarity.Rare, TargetType.Self) { }
    public override int Rank => 5;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.ShiDao];
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Retain, CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar(2), new EnergyVar(2)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.BaseValue, Owner);
        await PlayerCmd.GainEnergy(DynamicVars.Energy.BaseValue, Owner);
    }

    protected override void OnUpgrade() => DynamicVars.Cards.UpgradeValueBy(1m);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class FanDaiCaoGu : ExtensionGuCardBase
{
    public FanDaiCaoGu() : base(1, CardType.Skill, CardRarity.Common, TargetType.Self) { }
    public override int Rank => IsUpgraded ? 2 : 1;
    public override bool GainsBlock => true;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.ShiDao];
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(6m, ValueProp.Move), new HealVar(4m)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        await CreatureCmd.Heal(Owner.Creature, DynamicVars["Heal"].BaseValue);
    }

    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(4m);
}

// 参考工坊「吃力」：食道手段作为常规奖励牌，不挂入合炼杀招池。
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class ChiKui : ExtensionGuCardBase
{
    public ChiKui() : base(1, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy) { }
    public override int Rank => IsUpgraded ? 7 : 6;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.ShiDao];
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new DamageVar(7m, ValueProp.Move), new PowerVar<VulnerablePower>(1m)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        var hits = cardPlay.Target.GetPower<WeakPower>() is { Amount: > 0 } ? 2 : 1;
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, cardPlay)
            .Targeting(cardPlay.Target).WithHitCount(hits).Execute(choiceContext);
        if (cardPlay.Target.IsAlive)
            await PowerCmd.Apply<VulnerablePower>(choiceContext, cardPlay.Target,
                DynamicVars["VulnerablePower"].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade() => DynamicVars["VulnerablePower"].UpgradeValueBy(1m);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class ChiJi : ExtensionGuCardBase
{
    public ChiJi() : base(1, CardType.Attack, CardRarity.Rare, TargetType.AnyEnemy) { }
    public override int Rank => IsUpgraded ? 7 : 6;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.ShiDao, GuZhenRenTags.YunDao];
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new DamageVar(11m, ValueProp.Move), new HealVar(4m), PowerVarWithTip<YunDaoDaoHenPower>(3m)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        var attack = DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, cardPlay).Targeting(cardPlay.Target);
        await attack.Execute(choiceContext);
        if (!Owner.Creature.IsAlive || cardPlay.Target.IsSecondaryEnemy || cardPlay.Target.GetPower<MinionPower>() != null ||
            !attack.Results.SelectMany(hits => hits).Any(r => r.Receiver == cardPlay.Target && r.WasTargetKilled)) return;

        await CreatureCmd.Heal(Owner.Creature, DynamicVars["Heal"].BaseValue);
        await PowerCmd.Apply<YunDaoDaoHenPower>(choiceContext, Owner.Creature,
            DynamicVars["YunDaoDaoHenPower"].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(4m);
}
