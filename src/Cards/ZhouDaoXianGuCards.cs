using GuZhenRen.CardPools;
using GuZhenRen.Tags;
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

/// <summary>
/// 六转仙蛊（金卡）：年蛊。首次生成 2 张 0 费岁影，此后每次多生成 1 张。
/// </summary>
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class NianGu : ExtensionGuCardBase
{
    private int _timesPlayedInCombat;

    public override int Rank => 6;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.ZhouDao];
    protected override IEnumerable<IHoverTip> AdditionalHoverTips => [.. base.AdditionalHoverTips, HoverTipFactory.FromCard<SuiYingToken>()];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar("Count", 2m)
    ];

    public NianGu() : base(1, CardType.Skill, CardRarity.Rare, TargetType.Self) { }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var count = DynamicVars["Count"].IntValue + _timesPlayedInCombat++;
        for (var i = 0; i < count; i++)
        {
            var token = CombatState!.CreateCard<SuiYingToken>(Owner);
            if (IsUpgraded)
            {
                token.UpgradeInternal();
                token.FinalizeUpgradeInternal();
            }

            await CardPileCmd.AddGeneratedCardToCombat(token, PileType.Hand, Owner);
        }
    }

    protected override void OnUpgrade()
    {
        // 升级后生成的岁影自动为升级版。
    }
}

/// <summary>
/// 六转仙蛊（金卡）：日蛊。造成 14(18) 伤；使场上所有延迟倒计时提前 2 回合（升级额外抽 1 牌）。
/// </summary>
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class RiGu : ExtensionGuCardBase
{
    public override int Rank => 6;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.ZhouDao];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(14m, ValueProp.Move)
    ];

    public RiGu() : base(1, CardType.Attack, CardRarity.Rare, TargetType.AnyEnemy) { }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);

        await ZhouDaoDelayHelper.AdvanceAllDelaysAsync(choiceContext, Owner.Creature, 2);

        if (IsUpgraded)
        {
            await CardPileCmd.Draw(choiceContext, 1m, Owner);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(4m);
    }
}

/// <summary>
/// 六转仙蛊（金卡）：江山如故。获 22(28) 格挡；从弃牌堆选最多 2(3) 张牌洗回抽牌堆。
/// </summary>
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class JiangShanRuGu : ExtensionGuCardBase
{
    public override int Rank => 6;
    public override bool GainsBlock => true;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.ZhouDao];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(22m, ValueProp.Move),
        new DynamicVar("ReturnCount", 2m)
    ];

    public JiangShanRuGu() : base(2, CardType.Skill, CardRarity.Rare, TargetType.Self) { }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);

        var discard = PileType.Discard.GetPile(Owner);
        if (discard.Cards.Count > 0)
        {
            var maxCount = (int)DynamicVars["ReturnCount"].BaseValue;
            var prefs = new CardSelectorPrefs(new LocString("card_selection", "GZR_KZB_SELECT_JIANGSHAN_RETURN"), 0, Math.Min(maxCount, discard.Cards.Count));
            var selected = await CardSelectCmd.FromSimpleGrid(choiceContext, discard.Cards.ToList(), Owner, prefs);
            foreach (var card in selected)
            {
                await CardPileCmd.Add(card, PileType.Draw, CardPilePosition.Random);
            }
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(6m);
        DynamicVars["ReturnCount"].UpgradeValueBy(1m);
    }
}

/// <summary>
/// 六转仙蛊（金卡）：瞬不转。消耗。给予目标 3 层虚弱与 2 层易伤，并使其本回合攻击伤害大幅削弱（模拟定身）。
/// </summary>
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class ShunBuZhuan : ExtensionGuCardBase
{
    public override int Rank => 6;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.ZhouDao];
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    public ShunBuZhuan() : base(2, CardType.Skill, CardRarity.Rare, TargetType.AnyEnemy) { }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await PowerCmd.Apply<WeakPower>(choiceContext, cardPlay.Target, 3m, Owner.Creature, this);
        await PowerCmd.Apply<VulnerablePower>(choiceContext, cardPlay.Target, 2m, Owner.Creature, this);
        await PowerCmd.Apply<StrengthPower>(choiceContext, cardPlay.Target, -4m, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        EnergyCost.UpgradeBy(-1);
    }
}

/// <summary>
/// 七转仙蛊（金卡）：以后仙蛊。本回合你打出的下一张牌，将在下回合开始时免费额外加入手牌（0费，消耗）。
/// </summary>
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class YiHouXianGu : ExtensionGuCardBase
{
    public override int Rank => 7;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.ZhouDao];

    public YiHouXianGu() : base(1, CardType.Skill, CardRarity.Rare, TargetType.Self) { }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<YiHouRepeatPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        EnergyCost.UpgradeBy(-1);
    }
}

/// <summary>
/// 七转仙蛊（金卡）：历历在目。从弃牌堆最近牌中选 1 张，将 2 张 0 费消耗复制品加入手牌。
/// </summary>
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class LiLiZaiMu : ExtensionGuCardBase
{
    public override int Rank => 7;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.ZhouDao];

    public LiLiZaiMu() : base(1, CardType.Skill, CardRarity.Rare, TargetType.Self) { }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var discard = PileType.Discard.GetPile(Owner);
        var pool = discard.Cards.Where(c => c != this).TakeLast(3).ToList();
        if (pool.Count == 0)
        {
            return;
        }

        var prefs = new CardSelectorPrefs(new LocString("card_selection", "GZR_KZB_SELECT_LILIZAIMU_COPY"), 1, 1);
        var picked = (await CardSelectCmd.FromSimpleGrid(choiceContext, pool, Owner, prefs)).FirstOrDefault();
        if (picked == null)
        {
            return;
        }

        for (var i = 0; i < 2; i++)
        {
            var copy = picked.CreateClone();
            copy.EnergyCost.SetThisTurnOrUntilPlayed(0);
            copy.AddKeyword(CardKeyword.Exhaust);
            await CardPileCmd.AddGeneratedCardToCombat(copy, PileType.Hand, Owner);
        }
    }

    protected override void OnUpgrade()
    {
        EnergyCost.UpgradeBy(-1);
    }
}

/// <summary>
/// 七转仙蛊（金卡）：宙锚仙蛊。首次打出落锚记录当前血量；再次打出回溯血量（取较高值）、补 2 牌并获 14(20) 格挡，消耗。
/// </summary>
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class ZhouMaoXianGu : ExtensionGuCardBase
{
    private bool _anchored;
    private int _anchoredHp;

    public override int Rank => 7;
    public override bool GainsBlock => true;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.ZhouDao];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(14m, ValueProp.Move)
    ];

    public ZhouMaoXianGu() : base(1, CardType.Skill, CardRarity.Rare, TargetType.Self) { }

    // OnPlayWrapper chooses the destination before calling OnPlay.
    protected override CardLocation GetResultLocationForCardPlay() =>
        _anchored && !IsDupe ? new CardLocation(Owner, PileType.Exhaust, CardPilePosition.Bottom)
                            : base.GetResultLocationForCardPlay();

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (!_anchored)
        {
            _anchored = true;
            _anchoredHp = Owner.Creature.CurrentHp;
            await CreatureCmd.GainBlock(Owner.Creature, 6m, ValueProp.Move, cardPlay);
            return;
        }

        if (_anchoredHp > Owner.Creature.CurrentHp)
        {
            await CreatureCmd.Heal(Owner.Creature, _anchoredHp - Owner.Creature.CurrentHp);
        }

        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        await CardPileCmd.Draw(choiceContext, 2m, Owner);
    }

    protected override void OnUpgrade()
    {
        EnergyCost.UpgradeBy(-1);
        DynamicVars.Block.UpgradeValueBy(6m);
    }
}

/// <summary>
/// 七转仙蛊（金卡）：秋蛊。对全体敌人造成 12(16) 伤；立刻引爆场上所有延迟效果，每引爆 1 个抽 1 牌。
/// </summary>
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class QiuGu : ExtensionGuCardBase
{
    public override int Rank => 7;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.ZhouDao];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(12m, ValueProp.Move)
    ];

    public QiuGu() : base(1, CardType.Attack, CardRarity.Rare, TargetType.AllEnemies) { }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .TargetingAllOpponents(CombatState!)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);

        var triggered = await ZhouDaoDelayHelper.AdvanceAllDelaysAsync(
            choiceContext,
            Owner.Creature,
            99,
            includePlayer: true,
            includeEnemies: true,
            extraMultiplier: IsUpgraded ? 0.25m : 0m);

        if (triggered > 0)
        {
            await CardPileCmd.Draw(choiceContext, triggered, Owner);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(4m);
    }
}

/// <summary>
/// 七转仙蛊（金卡）：冬蛊。获 24(30) 格挡；下回合开始额外获得 1 点能量并多抽 2(3) 张牌。
/// </summary>
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class DongGu : ExtensionGuCardBase
{
    public override int Rank => 7;
    public override bool GainsBlock => true;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.ZhouDao];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(24m, ValueProp.Move),
        new CardsVar(2)
    ];

    public DongGu() : base(2, CardType.Skill, CardRarity.Rare, TargetType.Self) { }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        var power = await PowerCmd.Apply<DongZangPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
        if (power != null)
        {
            power.SavedEnergy += 1;
            power.SavedDraw += (int)DynamicVars.Cards.BaseValue;
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(6m);
        DynamicVars.Cards.UpgradeValueBy(1m);
    }
}

/// <summary>
/// 八转仙蛊（金卡）：似水流年。每回合开始将 1 张 0 费「年蛊·虚」加入手牌，延迟效果威力 +50%；每 2 回合受 3 点年兽反噬。
/// </summary>
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class SiShuiLiuNian : ExtensionGuCardBase
{
    public override int Rank => 8;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.ZhouDao];
    protected override IEnumerable<IHoverTip> AdditionalHoverTips => [.. base.AdditionalHoverTips, HoverTipFactory.FromCard<NianGuXuToken>(), HoverTipFactory.FromCard<SuiYingToken>()];

    public SiShuiLiuNian() : base(2, CardType.Power, CardRarity.Rare, TargetType.Self) { }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<SiShuiLiuNianPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        EnergyCost.UpgradeBy(-1);
    }
}

/// <summary>
/// 八转仙蛊（金卡）：春蛊。获 10(14) 格挡、抽 2 牌；给自己埋下春意：2(1) 回合后回 10 血并获 2 能量。
/// </summary>
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class ChunGu : ExtensionGuCardBase
{
    public override int Rank => 8;
    public override bool GainsBlock => true;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.ZhouDao];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(10m, ValueProp.Move),
        new CardsVar(2)
    ];

    public ChunGu() : base(1, CardType.Skill, CardRarity.Rare, TargetType.Self) { }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.BaseValue, Owner);
        var baseTurns = IsUpgraded ? 1 : 2;
        var turns = ZhouDaoDelayHelper.GetEffectiveDelayTurns(Owner.Creature, false, baseTurns);
        await PowerCmd.Apply<ChunYiDelayPower>(choiceContext, Owner.Creature, turns, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(4m);
    }
}

/// <summary>
/// 八转仙蛊（金卡）：夏蛊。对全体敌人造成 20(26) 伤；本回合所有延迟效果威力 +100%（升级额外推进敌方延迟 1 回合）。
/// </summary>
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class XiaGu : ExtensionGuCardBase
{
    public override int Rank => 8;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.ZhouDao];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(20m, ValueProp.Move)
    ];

    public XiaGu() : base(2, CardType.Attack, CardRarity.Rare, TargetType.AllEnemies) { }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .TargetingAllOpponents(CombatState!)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);

        await PowerCmd.Apply<ZhouDaoDelayBoostPower>(choiceContext, Owner.Creature, 100m, Owner.Creature, this);

        if (IsUpgraded)
        {
            await ZhouDaoDelayHelper.AdvanceAllDelaysAsync(choiceContext, Owner.Creature, 1, includePlayer: false, includeEnemies: true);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(6m);
    }
}
