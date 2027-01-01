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
/// 年蛊随催用而损耗。只改变这张战斗牌的当前储量，不改牌组原牌。
/// </summary>
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class NianGu : ExtensionGuCardBase
{
    private const int FullYears = 2;

    public override int Rank => 6;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.ZhouDao];
    protected override IEnumerable<IHoverTip> AdditionalHoverTips => [.. base.AdditionalHoverTips, HoverTipFactory.FromCard<SuiYingToken>()];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar("Count", FullYears)
    ];

    public NianGu() : base(1, CardType.Skill, CardRarity.Rare, TargetType.Self) { }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var count = DynamicVars["Count"].IntValue;
        DynamicVars["Count"].BaseValue = Math.Max(1, count - 1);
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

    internal void Replenish() => DynamicVars["Count"].BaseValue = FullYears;

    protected override void OnUpgrade() { } // 升级后生成的岁影自动为升级版。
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
/// 短暂定身：只压制下一轮攻击，不改写首领的行动状态机或永久扣力量。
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
        await PowerCmd.Apply<WeakPower>(choiceContext, cardPlay.Target, 1m, Owner.Creature, this);
        await PowerCmd.Apply<VulnerablePower>(choiceContext, cardPlay.Target, 1m, Owner.Creature, this);
        await PowerCmd.Apply<LuDaoStrengthDownPower>(choiceContext, cardPlay.Target, 6m, Owner.Creature, this);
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
            var copy = ExhaustingCopy.Create(picked);
            await CardPileCmd.AddGeneratedCardToCombat(copy, PileType.Hand, Owner);
        }
    }

    protected override void OnUpgrade()
    {
        EnergyCost.UpgradeBy(-1);
    }
}

/// <summary>
/// 宙锚只负责标记。持有本体人如故才能回溯人物，不能凭单蛊无限治疗。
/// </summary>
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class ZhouMaoXianGu : ExtensionGuCardBase
{
    private DynamicVar AnchorHp => DynamicVars["AnchorHp"];
    private bool _firstPlayReplayed;

    public override int Rank => 6;
    public override bool GainsBlock => true;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.ZhouDao];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(14m, ValueProp.Move),
        new DynamicVar("AnchorHp", 0m)
    ];

    public ZhouMaoXianGu() : base(1, CardType.Skill, CardRarity.Rare, TargetType.Self) { }

    // OnPlayWrapper chooses one destination for the entire series, before counting replays.
    protected override CardLocation GetResultLocationForCardPlay() =>
        AnchorHp.IntValue > 0 && !IsDupe ? new CardLocation(Owner, PileType.Exhaust, CardPilePosition.Bottom)
                                         : base.GetResultLocationForCardPlay();

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.IsFirstInSeries)
            _firstPlayReplayed = AnchorHp.IntValue == 0 && !cardPlay.IsLastInSeries;
        if (AnchorHp.IntValue == 0)
        {
            AnchorHp.BaseValue = Owner.Creature.CurrentHp;
            await CreatureCmd.GainBlock(Owner.Creature, 6m, ValueProp.Move, cardPlay);
            return;
        }

        // Match RenRuGu's restoration, not healing amplified by Wood marks. Check before drawing.
        var hp = Math.Min(AnchorHp.IntValue, Owner.Creature.MaxHp);
        if (hp > Owner.Creature.CurrentHp && PileType.Hand.GetPile(Owner).Cards.Any(c => c is Gu.RenRuGu))
            await CreatureCmd.SetCurrentHp(Owner.Creature, hp);

        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        await CardPileCmd.Draw(choiceContext, 2m, Owner);
    }

    // An immediate replay already spent the mark. Leave other destinations and dupes alone.
    public override Task AfterCardPlayedLate(PlayerChoiceContext context, CardPlay play) =>
        play.Card == this && _firstPlayReplayed && play.IsLastInSeries && !IsDupe &&
        play.ResultPile == PileType.Discard && Pile?.Type == PileType.Play
            ? CardCmd.Exhaust(context, this)
            : Task.CompletedTask;

    protected override void OnUpgrade()
    {
        EnergyCost.UpgradeBy(-1);
        DynamicVars.Block.UpgradeValueBy(6m);
    }
}

/// <summary>
/// 秋收：兑现之前埋下的延迟效果，按收获数补牌，不额外群攻。
/// </summary>
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class QiuGu : ExtensionGuCardBase
{
    public override int Rank => 7;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.ZhouDao];

    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar(2)];

    public QiuGu() : base(1, CardType.Skill, CardRarity.Rare, TargetType.Self) { }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var triggered = await ZhouDaoDelayHelper.AdvanceAllDelaysAsync(
            choiceContext,
            Owner.Creature,
            99,
            includePlayer: true,
            includeEnemies: true,
            extraMultiplier: IsUpgraded ? 0.25m : 0m);

        if (Owner.Creature.IsAlive) await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.BaseValue + triggered, Owner);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Cards.UpgradeValueBy(1m);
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
/// 夏耘：先增强延迟效果，再催发己方生机。与夏扇的直接攻伐区分。
/// </summary>
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class XiaGu : ExtensionGuCardBase
{
    public override int Rank => 8;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.ZhouDao];

    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar(1)];

    public XiaGu() : base(1, CardType.Skill, CardRarity.Rare, TargetType.Self) { }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<ZhouDaoDelayBoostPower>(choiceContext, Owner.Creature, 100m, Owner.Creature, this);
        foreach (var growth in Owner.Creature.Powers.OfType<ZhouDaoDelayPowerBase>().Where(p => p is ChunYiDelayPower or JiangLiuDelayPower).ToArray())
            await growth.AdvanceCountdownAsync(choiceContext, 1);
        await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.BaseValue, Owner);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Cards.UpgradeValueBy(1m);
    }
}
