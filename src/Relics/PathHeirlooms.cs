using GZR_KZB.Cards;
using GZR_KZB.Powers;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Interop.AutoRegistration;

namespace GZR_KZB.Relics;

/// <summary>
/// One trigger per owner's turn, with a separate combat budget. Do not store combat
/// counters on the card: copies, replays and automatically played cards share this budget.
/// </summary>
public abstract class PathHeirloom : ExtensionRelicBase
{
    public abstract CardTag PathTag { get; }
    protected virtual int CombatLimit => 1;
    protected virtual bool OnExhaust => false;
    private int _activations;
    private bool _spentThisTurn;
    private int _playsThisTurn;

    private void ResetTurn()
    {
        _spentThisTurn = false;
        _playsThisTurn = 0;
    }

    public sealed override Task BeforeCombatStart()
    {
        _activations = 0;
        ResetTurn();
        return Task.CompletedTask;
    }

    public sealed override Task BeforeSideTurnStart(PlayerChoiceContext choiceContext, CombatSide side,
        IReadOnlyList<Creature> participants, ICombatState combatState)
    {
        if (side == CombatSide.Player && participants.Contains(Owner.Creature)) ResetTurn();
        return Task.CompletedTask;
    }

    private bool CanTrigger(CardModel card) => !_spentThisTurn && _activations < CombatLimit
        && card.Owner == Owner && Owner.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding
        && Owner.Creature.CombatState?.CurrentSide == CombatSide.Player
        && MatchesPath(card);

    protected virtual bool MatchesPath(CardModel card) => GuZhenRenTagRules.HasEffectiveTag(card, PathTag);

    public sealed override Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (OnExhaust || !CanTrigger(cardPlay.Card)) return Task.CompletedTask;
        return Qualifies(cardPlay, ++_playsThisTurn) ? Trigger(choiceContext) : Task.CompletedTask;
    }

    public sealed override Task AfterCardExhausted(PlayerChoiceContext choiceContext, CardModel card, bool causedByEthereal)
        => OnExhaust && !causedByEthereal && CanTrigger(card) ? Trigger(choiceContext) : Task.CompletedTask;

    protected virtual bool Qualifies(CardPlay play, int pathPlays) => true;

    private Task Trigger(PlayerChoiceContext context)
    {
        // Pay both costs before ANY command. Extra draws can exhaust or play more cards.
        _spentThisTurn = true;
        _activations++;
        Flash();
        return Resolve(context);
    }

    protected abstract Task Resolve(PlayerChoiceContext context);
    protected Task Grant<T>(PlayerChoiceContext context, int amount) where T : PowerModel
        => PowerCmd.Apply<T>(context, Owner.Creature, amount, Owner.Creature, null);
}

// 杀意凝珠：用命中后的生命判定；致死一击不返意，不能连杀回能。
[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class ShaYiNingZhu : PathHeirloom
{
    public override CardTag PathTag => GuZhenRenTags.ZhiDao;
    public override RelicRarity Rarity => RelicRarity.Common;
    protected override int CombatLimit => 3;
    protected override bool Qualifies(CardPlay play, int pathPlays) => play.Card.Type == CardType.Attack
        && play.Target is { IsAlive: true, IsEnemy: true } target && target.CurrentHp * 2 <= target.MaxHp;
    protected override Task Resolve(PlayerChoiceContext context) => Grant<YiPower>(context, 1);
}

// 大同风絮：只数打出的牌，不监听抽牌，抽牌产生的风道伤害仍由本体处理。
[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class DaTongFengXu : PathHeirloom
{
    public override CardTag PathTag => GuZhenRenTags.FengDao;
    public override RelicRarity Rarity => RelicRarity.Uncommon;
    protected override int CombatLimit => 3;
    protected override bool Qualifies(CardPlay play, int pathPlays) => pathPlays == 2;
    protected override Task Resolve(PlayerChoiceContext context) => CardPileCmd.Draw(context, 1m, Owner);
}

// 盗天面具：只提供本体道痕，共用本体的未格挡伤害判断和每战30金币上限。
[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class DaoTianMianJu : PathHeirloom
{
    public override CardTag PathTag => GuZhenRenTags.TouDao;
    public override RelicRarity Rarity => RelicRarity.Rare;
    protected override bool Qualifies(CardPlay play, int pathPlays) => play.Card.Type == CardType.Skill;
    protected override Task Resolve(PlayerChoiceContext context) => Grant<TouDaoDaoHenPower>(context, 1);
}

// 花酒葫：食道技能酿酒，不产生常驻力量。
[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class HuaJiuHu : PathHeirloom
{
    public override CardTag PathTag => GuZhenRenTags.ShiDao;
    public override RelicRarity Rarity => RelicRarity.Common;
    protected override int CombatLimit => 3;
    protected override bool Qualifies(CardPlay play, int pathPlays) => play.Card.Type == CardType.Skill;
    protected override Task Resolve(PlayerChoiceContext context) => Grant<VigorPower>(context, Nourishment.Meals(Owner) >= 3 ? 4 : 2);
}

// 金玉殿瓦：补足金龙蛊的八点格挡门槛，但无法通过格挡事件反复触发。
[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class JinYuDianWa : PathHeirloom
{
    public override CardTag PathTag => GuZhenRenTags.JinDao;
    public override RelicRarity Rarity => RelicRarity.Common;
    protected override int CombatLimit => 3;
    protected override bool Qualifies(CardPlay play, int pathPlays) => Owner.Creature.Block > 0;
    protected override Task Resolve(PlayerChoiceContext context)
        => CreatureCmd.GainBlock(Owner.Creature, 3m, ValueProp.Unpowered, null);
}

// 煮运锅残片：沿用工坊概率牌接口，只影响当时的手牌，不掷额外随机数。
[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class ZhuYunGuoPian : PathHeirloom
{
    public override CardTag PathTag => GuZhenRenTags.YunDao;
    public override RelicRarity Rarity => RelicRarity.Uncommon;
    protected override int CombatLimit => 2;
    protected override bool Qualifies(CardPlay play, int pathPlays)
        => PileType.Hand.GetPile(Owner).Cards.Any(card => card is IProbabilityCard);
    protected override Task Resolve(PlayerChoiceContext context)
    {
        ProbabilitySystem.IncreaseHandProbabilities(Owner, 8m);
        return Task.CompletedTask;
    }
}

// 规矩拓印：第二张律道牌完成配对，能量只返还一次。
[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class GuiJuTaYin : PathHeirloom
{
    public override CardTag PathTag => GuZhenRenTags.LuDao;
    public override RelicRarity Rarity => RelicRarity.Uncommon;
    protected override bool Qualifies(CardPlay play, int pathPlays) => pathPlays == 2;
    protected override async Task Resolve(PlayerChoiceContext context)
    {
        await PlayerCmd.GainEnergy(1m, Owner);
        await CardPileCmd.Draw(context, 1m, Owner);
    }
}

// 宝莲子：只结一次种，叠加在已有回春上也不会一回合结算多次。
[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class BaoLianZi : PathHeirloom
{
    public override CardTag PathTag => GuZhenRenTags.MuDao;
    public override RelicRarity Rarity => RelicRarity.Common;
    protected override Task Resolve(PlayerChoiceContext context) => Grant<HuiChunPower>(context, 1);
}

// 石人之心：只增加跨回合的保留上限，不直接产生格挡。
[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class ShiRenXin : PathHeirloom
{
    public override CardTag PathTag => GuZhenRenTags.TuDao;
    public override RelicRarity Rarity => RelicRarity.Uncommon;
    protected override Task Resolve(PlayerChoiceContext context) => Grant<JiTuPower>(context, 4);
}

// 白骨山骨简：荆棘层数、道痕转化和移除全部由本体处理。
[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class BaiGuShanJian : PathHeirloom
{
    public override CardTag PathTag => GuZhenRenTags.GuDao;
    public override RelicRarity Rarity => RelicRarity.Uncommon;
    protected override Task Resolve(PlayerChoiceContext context) => Grant<GuDaoDaoHenPower>(context, 1);
}

// 白天碎片：必须走闪耀专用入口，以同步本场战斗闪耀累计层数。
[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class BaiTianSuiPian : PathHeirloom
{
    public override CardTag PathTag => GuZhenRenTags.GuangDao;
    public override RelicRarity Rarity => RelicRarity.Uncommon;
    protected override bool Qualifies(CardPlay play, int pathPlays) => play.Card.Type == CardType.Skill;
    protected override Task Resolve(PlayerChoiceContext context)
        => ShanYaoPower.Apply(context, Owner.Creature, 1m, Owner.Creature, null);
}

// 炼蛊鼎：消耗舍利可供料，不重复计入打出事件，也不靠虚无自动喂鼎。
[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class LianGuDing : PathHeirloom
{
    public override CardTag PathTag => Cards.ExpansionDaoTags.RenDao;
    protected override bool MatchesPath(CardModel card) => Cards.HumanCard.Material(card);
    public override RelicRarity Rarity => RelicRarity.Rare;
    protected override bool OnExhaust => true;
    protected override int CombatLimit => 2;
    protected override async Task Resolve(PlayerChoiceContext context)
    {
        await CreatureCmd.GainBlock(Owner.Creature, 3m, ValueProp.Unpowered, null);
        await CardPileCmd.Draw(context, 1m, Owner);
    }
}
