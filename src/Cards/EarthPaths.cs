using GZR_KZB.Powers;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Interop.AutoRegistration;

namespace GZR_KZB.Cards;

// 回春来源只用消耗牌、能力牌和每战限次的遗物。可洗回的牌利用回春，不续层。
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class SanBuFangCaoGu : ExtensionGuCardBase
{
    public SanBuFangCaoGu() : base(1, CardType.Skill, CardRarity.Common, TargetType.Self) { }
    public override int Rank => 2;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.MuDao];
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    public override bool CanBeGeneratedInCombat => false;
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new CardsVar(1), new EnergyVar(1), PowerVarWithTip<HuiChunPower>(1)];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        await CardPileCmd.Draw(context, DynamicVars.Cards.BaseValue, Owner);
        await PlayerCmd.GainEnergy(DynamicVars.Energy.BaseValue, Owner);
        await PowerCmd.Apply<HuiChunPower>(context, Owner.Creature,
            DynamicVars["HuiChunPower"].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade() => DynamicVars.Cards.UpgradeValueBy(1);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class MuBenGu : ExtensionGuCardBase
{
    public MuBenGu() : base(1, CardType.Power, CardRarity.Uncommon, TargetType.Self) { }
    public override int Rank => 3;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.MuDao];
    public override bool CanBeGeneratedInCombat => false;
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [PowerVarWithTip<MuDaoDaoHenPower>(2), PowerVarWithTip<HuiChunPower>(2)];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        await WoodGrowth.Plant(context, this, PileType.Discard.GetPile(Owner).Cards
            .Where(card => card.Type == CardType.Attack || card.GainsBlock ||
                card.DynamicVars.ContainsKey("Block") || card.DynamicVars.ContainsKey("CalculatedBlock")));
        await PowerCmd.Apply<MuDaoDaoHenPower>(context, Owner.Creature,
            DynamicVars["MuDaoDaoHenPower"].BaseValue, Owner.Creature, this);
        await PowerCmd.Apply<HuiChunPower>(context, Owner.Creature,
            DynamicVars["HuiChunPower"].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade() => DynamicVars["HuiChunPower"].UpgradeValueBy(1);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class MuMeiGu : ExtensionGuCardBase
{
    public MuMeiGu() : base(2, CardType.Power, CardRarity.Rare, TargetType.Self) { }
    public override int Rank => 3;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.MuDao];
    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (!Owner.Creature.HasPower<WoodSpiritPower>())
            await PowerCmd.Apply<WoodSpiritPower>(choiceContext, Owner.Creature, 1, Owner.Creature, this);
    }
    protected override void OnUpgrade() => EnergyCost.UpgradeBy(-1);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class CaoRenGu : ExtensionGuCardBase
{
    public CaoRenGu() : base(1, CardType.Skill, CardRarity.Common, TargetType.Self) { }
    public override int Rank => 1;
    public override bool GainsBlock => true;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.MuDao];
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new BlockVar(8m, ValueProp.Move), new PowerVar<BlockNextTurnPower>(5m)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var spring = Owner.Creature.HasPower<HuiChunPower>();
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        await PowerCmd.Apply<BlockNextTurnPower>(choiceContext, Owner.Creature,
            DynamicVars["BlockNextTurnPower"].BaseValue, Owner.Creature, this);
        if (spring) await CardPileCmd.Draw(choiceContext, 1, Owner);
    }

    protected override void OnUpgrade() => DynamicVars["BlockNextTurnPower"].UpgradeValueBy(3m);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class DiZangHuaGu : ExtensionGuCardBase
{
    public DiZangHuaGu() : base(0, CardType.Skill, CardRarity.Uncommon, TargetType.Self) { }
    public override int Rank => 2;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.MuDao];
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    public override bool CanBeGeneratedInCombat => false;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar(1)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (!PileType.Hand.GetPile(Owner).IsEmpty)
        {
            var chosen = await CardSelectCmd.FromHand(choiceContext, Owner,
                new CardSelectorPrefs(new LocString("card_selection", "GZR_KZB_SELECT_PLANT"), 0, 1),
                static _ => true, this);
            if (chosen.FirstOrDefault() is { } seed && seed.Pile?.Type == PileType.Hand)
            {
                await WoodGrowth.Plant(choiceContext, this, [seed]);
                await CardCmd.Discard(choiceContext, seed);
            }
        }
        if (WindFlow.Live(this)) await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.IntValue, Owner);
    }

    protected override void OnUpgrade() => DynamicVars.Cards.UpgradeValueBy(1);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class JiaoLeiTuDouGu : ExtensionGuCardBase
{
    public JiaoLeiTuDouGu() : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self) { }
    public override int Rank => 2;
    public override bool GainsBlock => true;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.MuDao];
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new BlockVar(8m, ValueProp.Move), PowerVarWithTip<ThunderMinePower>(10), new EnergyVar(1)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var spring = Owner.Creature.HasPower<HuiChunPower>();
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        await PowerCmd.Apply<ThunderMinePower>(choiceContext, Owner.Creature,
            DynamicVars["ThunderMinePower"].BaseValue, Owner.Creature, this);
        if (spring) await PlayerCmd.GainEnergy(DynamicVars.Energy.BaseValue, Owner);
    }

    protected override void OnUpgrade() => DynamicVars["ThunderMinePower"].UpgradeValueBy(4m);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class DouShuaiHua : ExtensionGuCardBase
{
    public DouShuaiHua() : base(0, CardType.Skill, CardRarity.Uncommon, TargetType.Self) { }
    public override int Rank => 3;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.MuDao];
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Retain, CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar(2), new EnergyVar(1)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var supplied = Owner.Creature.HasPower<HuiChunPower>() ||
            PileType.Hand.GetPile(Owner).Cards.Any(c => c.Tags.Contains(GuZhenRenTags.ShiDao));
        await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.BaseValue, Owner);
        if (supplied) await PlayerCmd.GainEnergy(DynamicVars.Energy.BaseValue, Owner);
    }

    protected override void OnUpgrade() => DynamicVars.Cards.UpgradeValueBy(1m);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class HuaBaoGu : ExtensionGuCardBase
{
    public HuaBaoGu() : base(1, CardType.Skill, CardRarity.Common, TargetType.Self) { }
    public override int Rank => 2;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Retain];
    public override bool GainsBlock => true;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.MuDao];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(8m, ValueProp.Move), new EnergyVar(1)];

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
    public override int Rank => 4;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.MuDao];
    private sealed class ForestHits() : DynamicVar("Hits", 2)
    {
        public override string ToString() => (_owner is CardModel card ? WoodGrowth.Hits(card) : 2).ToString();
    }
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(8m, ValueProp.Move), new ForestHits()];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, cardPlay)
            .TargetingAllOpponents(CombatState!).WithHitCount(WoodGrowth.Hits(this)).Execute(choiceContext);
    }

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(2m);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class QingTengGu : ExtensionGuCardBase
{
    public QingTengGu() : base(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy) { }
    public override int Rank => IsUpgraded ? 3 : 2;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.MuDao];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(10m, ValueProp.Move), new PowerVar<WeakPower>(1m)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        var spring = Owner.Creature.HasPower<HuiChunPower>();
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, cardPlay)
            .Targeting(cardPlay.Target).Execute(choiceContext);
        if (cardPlay.Target.IsAlive)
            await PowerCmd.Apply<WeakPower>(choiceContext, cardPlay.Target,
                DynamicVars["WeakPower"].BaseValue, Owner.Creature, this);
        if (spring) await CardPileCmd.Draw(choiceContext, 1, Owner);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(3m);
        DynamicVars["WeakPower"].UpgradeValueBy(1m);
    }
}

// 土道：积土只留存已有格挡，先蓄后攻；五转凡蛊强化数值而不升仙。
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class ShaKengGu : ExtensionGuCardBase
{
    public ShaKengGu() : base(0, CardType.Skill, CardRarity.Common, TargetType.Self) { }
    public override int Rank => 1;
    public override bool GainsBlock => true;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.TuDao];
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new BlockVar(7m, ValueProp.Move), PowerVarWithTip<JiTuPower>(4m)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        await PowerCmd.Apply<JiTuPower>(choiceContext, Owner.Creature,
            DynamicVars["JiTuPower"].BaseValue, Owner.Creature, this);
        await EarthGuard.Start(choiceContext, this);
    }

    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(3m);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class PanShiGu : ExtensionGuCardBase
{
    public PanShiGu() : base(1, CardType.Skill, CardRarity.Common, TargetType.Self) { }
    public override int Rank => 2;
    public override bool GainsBlock => true;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.TuDao];
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new BlockVar(10m, ValueProp.Move), PowerVarWithTip<JiTuPower>(3m), new CardsVar(1)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var fortified = Owner.Creature.GetPower<JiTuPower>() is { Amount: > 0 };
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        await PowerCmd.Apply<JiTuPower>(choiceContext, Owner.Creature,
            DynamicVars["JiTuPower"].BaseValue, Owner.Creature, this);
        await EarthGuard.Start(choiceContext, this);
        if (fortified) await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.BaseValue, Owner);
    }

    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(3m);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class LingTuGu : ExtensionGuCardBase
{
    public LingTuGu() : base(1, CardType.Power, CardRarity.Uncommon, TargetType.Self) { }
    public override int Rank => IsUpgraded ? 8 : 7;
    public override bool GainsBlock => true;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.TuDao];
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [PowerVarWithTip<TuDaoDaoHenPower>(2m), PowerVarWithTip<JiTuPower>(6m), new BlockVar(4m, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<TuDaoDaoHenPower>(choiceContext, Owner.Creature,
            DynamicVars["TuDaoDaoHenPower"].BaseValue, Owner.Creature, this);
        await PowerCmd.Apply<JiTuPower>(choiceContext, Owner.Creature,
            DynamicVars["JiTuPower"].BaseValue, Owner.Creature, this);
        await EarthGuard.Start(choiceContext, this);
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
    }

    protected override void OnUpgrade() => DynamicVars["TuDaoDaoHenPower"].UpgradeValueBy(1m);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class TuBaWangGu : ExtensionGuCardBase
{
    public TuBaWangGu() : base(1, CardType.Power, CardRarity.Rare, TargetType.Self) { }
    public override int Rank => 5;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.TuDao];
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new PowerVar<RitualPower>(1m), new PowerVar<StrengthPower>(2m)];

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
        [new DamageVar(14m, ValueProp.Move), new BlockVar(10m, ValueProp.Move), PowerVarWithTip<JiTuPower>(4m)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        var hits = Owner.Creature.Block >= 7 ? 2 : 1;
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        await PowerCmd.Apply<JiTuPower>(choiceContext, Owner.Creature,
            DynamicVars["JiTuPower"].BaseValue, Owner.Creature, this);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, cardPlay)
            .Targeting(cardPlay.Target).WithHitCount(hits).Execute(choiceContext);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(3m);
        DynamicVars.Block.UpgradeValueBy(3m);
    }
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
        [new BlockVar(8m, ValueProp.Move), new EnergyVar(1), PowerVarWithTip<JiTuPower>(4m)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        await PlayerCmd.GainEnergy(DynamicVars.Energy.BaseValue, Owner);
        // 先给巅峰真元，再封住后续回能；不影响下一回合的能量重置。
        await PowerCmd.Apply<NoEnergyGainPower>(choiceContext, Owner.Creature, 1, Owner.Creature, this);
        await PowerCmd.Apply<JiTuPower>(choiceContext, Owner.Creature,
            DynamicVars["JiTuPower"].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade() => DynamicVars.Energy.UpgradeValueBy(1m);
}

// 食道：茶酒铺垫，进补牌收尾。进补次数属于本局的玩家，不属于某一张牌。
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class JiuChong : ExtensionGuCardBase
{
    public JiuChong() : base(0, CardType.Skill, CardRarity.Common, TargetType.Self) { }
    public override int Rank => 1;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.ShiDao];
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new EnergyVar(1), new PowerVar<VigorPower>(5m)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var paired = Nourishment.Meals(Owner) > 0 || PileType.Hand.GetPile(Owner).Cards
            .Any(c => c != this && c.Tags.Contains(GuZhenRenTags.ShiDao));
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
    public override int Rank => 2;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.ShiDao];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar(2), new EnergyVar(1)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var nourished = Nourishment.Meals(Owner) > 0;
        await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.BaseValue + (nourished ? 1 : 0), Owner);
        await PowerCmd.Apply<EnergyNextTurnPower>(choiceContext, Owner.Creature,
            DynamicVars.Energy.BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade() => DynamicVars.Cards.UpgradeValueBy(1m);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class JiuYanJiuChong : ExtensionGuCardBase
{
    public JiuYanJiuChong() : base(1, CardType.Power, CardRarity.Uncommon, TargetType.Self) { }
    public override int Rank => 4;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.ShiDao];
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [PowerVarWithTip<ShiDaoDaoHenPower>(2m), new PowerVar<VigorPower>(0)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<ShiDaoDaoHenPower>(choiceContext, Owner.Creature,
            DynamicVars["ShiDaoDaoHenPower"].BaseValue, Owner.Creature, this);
        if (!Owner.Creature.HasPower<AftertastePower>())
            await PowerCmd.Apply<AftertastePower>(choiceContext, Owner.Creature, 1, Owner.Creature, this);
        if (IsUpgraded)
            await PowerCmd.Apply<VigorPower>(choiceContext, Owner.Creature,
                DynamicVars[nameof(VigorPower)].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade() => DynamicVars[nameof(VigorPower)].UpgradeValueBy(4);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class ChaGu : ExtensionGuCardBase
{
    public ChaGu() : base(0, CardType.Skill, CardRarity.Common, TargetType.Self) { }
    public override int Rank => IsUpgraded ? 2 : 1;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.ShiDao];
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar(1), new PowerVar<VigorPower>(7m)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var wounded = Owner.Creature.CurrentHp * 2 <= Owner.Creature.MaxHp;
        await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.BaseValue, Owner);
        if (wounded || Nourishment.Meals(Owner) > 0)
            await PowerCmd.Apply<VigorPower>(choiceContext, Owner.Creature,
                DynamicVars["VigorPower"].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade() => DynamicVars.Cards.UpgradeValueBy(1m);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class JiuNangHuaGu : ExtensionGuCardBase
{
    public JiuNangHuaGu() : base(1, CardType.Skill, CardRarity.Common, TargetType.Self) { }
    public override int Rank => 1;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.ShiDao];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar(1), new PowerVar<VigorPower>(8m)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.BaseValue, Owner);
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
    protected override IEnumerable<IHoverTip> AdditionalHoverTips => [.. base.AdditionalHoverTips, HoverTipFactory.FromCard<PinChang>()];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar(2), new EnergyVar(2)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CardPileCmd.AddGeneratedCardToCombat(CombatState!.CreateCard<PinChang>(Owner), PileType.Hand, Owner);
        await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.BaseValue, Owner);
        await PlayerCmd.GainEnergy(DynamicVars.Energy.BaseValue, Owner);
    }

    protected override void OnUpgrade() => DynamicVars.Cards.UpgradeValueBy(1m);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class FanDaiCaoGu : ExtensionGuCardBase
{
    public FanDaiCaoGu() : base(1, CardType.Skill, CardRarity.Common, TargetType.Self) { }
    public override int Rank => 1;
    public override bool GainsBlock => true;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.ShiDao];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(9m, ValueProp.Move), new CardsVar(1)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        var extra = Nourishment.Meals(Owner) >= 3 ? 1 : 0;
        await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.BaseValue + extra, Owner);
    }

    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(4m);
}

// Tasting never enters the permanent Feast ledger. Skipping is a cantrip.
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class PinChang : ExtensionGuCardBase
{
    public PinChang() : base(0, CardType.Skill, CardRarity.Common, TargetType.Self) { }
    public override int Rank => 0;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.ShiDao];
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar(1)];

    internal static bool Edible(CardModel card) =>
        card.Type is CardType.Attack or CardType.Skill or CardType.Power or CardType.Status or CardType.Curse &&
        card is not (AbstractBenMingGuCard or AbstractShaZhaoCard or AbstractGuWuCard or GuZhenRenCardTemplate { Rank: >= 6 }) &&
        !card.Tags.Contains(GuZhenRenTags.XianGuWu) && !card.Tags.Contains(GuZhenRenTags.FanGuWu);

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        // Automatic plays and replays must not ask a second question or pick a card for the player.
        var food = play.IsAutoPlay || !play.IsFirstInSeries || IsDupe ? null :
            await RefiningMaterials.ExhaustOne(context, this, Edible, new LocString("card_selection", "GZR_KZB_SELECT_TASTE"));
        if (!WindFlow.Live(this)) return;
        var draw = DynamicVars.Cards.IntValue;
        if (food != null) draw += Owner.GetRelic<Relics.GreasyChopsticks>()?.ExtraDraw() ?? 0;
        switch (food?.Type)
        {
            case CardType.Attack:
                await PowerCmd.Apply<VigorPower>(context, Owner.Creature, 5, Owner.Creature, this);
                break;
            case CardType.Skill:
                await CreatureCmd.GainBlock(Owner.Creature, 6, ValueProp.Unpowered, play);
                break;
            case CardType.Power:
                await PlayerCmd.GainEnergy(1, Owner);
                break;
            case CardType.Status:
                draw += 2;
                break;
            case CardType.Curse:
                await PowerCmd.Apply<StrengthPower>(context, Owner.Creature, 1, Owner.Creature, this);
                break;
        }
        if (WindFlow.Live(this)) await CardPileCmd.Draw(context, draw, Owner);
    }

    protected override void OnUpgrade() => DynamicVars.Cards.UpgradeValueBy(1);
}

// Permanent growth belongs to natural Rare rewards, not free generated cards.
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class ChiKu : ExtensionGuCardBase
{
    public ChiKu() : base(1, CardType.Attack, CardRarity.Rare, TargetType.AnyEnemy) { }
    public override bool CanBeGeneratedByModifiers => false;
    public override int Rank => 0;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.ShiDao];
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Retain, CardKeyword.Exhaust];
    public override bool CanBeGeneratedInCombat => false;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(11, ValueProp.Move), new MaxHpVar(1)];

    protected override Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay) =>
        Nourishment.Strike(choiceContext, cardPlay, Harvest.Strength);

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(4);
        DynamicVars.MaxHp.UpgradeValueBy(1);
    }
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class ChiKui : ExtensionGuCardBase
{
    public ChiKui() : base(1, CardType.Attack, CardRarity.Rare, TargetType.AnyEnemy) { }
    public override bool CanBeGeneratedByModifiers => false;
    public override int Rank => 0;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.ShiDao];
    public override bool CanBeGeneratedInCombat => false;
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new DamageVar(9m, ValueProp.Move), new PowerVar<VulnerablePower>(1m), new MaxHpVar(1)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        var hits = cardPlay.Target.GetPower<WeakPower>() is { Amount: > 0 } ? 2 : 1;
        await Nourishment.Strike(choiceContext, cardPlay, Harvest.Dexterity, hits);
        if (cardPlay.Target.IsAlive)
            await PowerCmd.Apply<VulnerablePower>(choiceContext, cardPlay.Target,
                DynamicVars["VulnerablePower"].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(2);
        DynamicVars["VulnerablePower"].UpgradeValueBy(1);
    }
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class ChiJi : ExtensionGuCardBase
{
    public ChiJi() : base(1, CardType.Attack, CardRarity.Rare, TargetType.AnyEnemy) { }
    public override bool CanBeGeneratedByModifiers => false;
    public override int Rank => 0;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.ShiDao, GuZhenRenTags.YunDao];
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    public override bool CanBeGeneratedInCombat => false;
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new DamageVar(16m, ValueProp.Move), new MaxHpVar(2), PowerVarWithTip<YunDaoDaoHenPower>(3m)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<YunDaoDaoHenPower>(choiceContext, Owner.Creature,
            DynamicVars["YunDaoDaoHenPower"].BaseValue, Owner.Creature, this);
        await Nourishment.Strike(choiceContext, cardPlay, Harvest.Dexterity);
    }

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(4m);
}
