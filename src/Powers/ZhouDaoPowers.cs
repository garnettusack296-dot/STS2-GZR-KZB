using GZR_KZB.Assets;
using GZR_KZB.Cards;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Content;

namespace GZR_KZB.Powers;

/// <summary>
/// 光阴本命：立即及每回合开始时给瞬息，延迟触发时追加伤害。
/// 4 转起每回合首次触发抽 1 牌；7 转起延迟威力 +40%。
/// Amount 存储本命蛊当前转数（1~9）。
/// </summary>
[RegisterPower]
public sealed class GuangYinBenMingPower : ModPowerTemplate
{
    private bool _drewThisTurn;

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override bool AllowNegative => false;

    public override PowerAssetProfile AssetProfile => new(
        ModAssetPaths.PowerIcon("ZhouDaoSpeedIcon"),
        ModAssetPaths.PowerIcon("ZhouDaoSpeedIcon_p"));

    internal static int InstantCount(int rank) => rank >= 9 ? 3 : rank >= 6 ? 2 : 1;
    internal static int TriggerDamage(int rank) => Math.Clamp(rank, 1, 9) + 5;
    public decimal GetDelayDamageBonus() => Amount >= 7 ? 0.40m : 0m;

    public override async Task AfterSideTurnStart(CombatSide side, IReadOnlyList<Creature> participants, ICombatState combatState)
    {
        if (side != CombatSide.Player || Owner.Player == null || !participants.Contains(Owner))
        {
            return;
        }

        _drewThisTurn = false;
        Flash();
        await GrantInstants(combatState, Amount);
    }

    internal async Task GrantInstants(ICombatState combatState, int rank)
    {
        if (Owner.Player == null) return;
        var count = InstantCount(rank);
        for (var i = 0; i < count; i++)
        {
            var token = combatState.CreateCard<ShunXiToken>(Owner.Player);
            await CardPileCmd.AddGeneratedCardToCombat(token, PileType.Hand, Owner.Player);
        }
    }

    public async Task OnDelayTriggeredAsync(PlayerChoiceContext choiceContext)
    {
        if (!Owner.IsAlive)
        {
            return;
        }

        var rank = Math.Clamp(Amount, 1, 9);
        var dmg = TriggerDamage(rank);
        var enemies = Owner.CombatState?.HittableEnemies.Where(e => e.IsAlive).ToList();
        if (enemies is { Count: > 0 } && Owner.Player != null)
        {
            var target = Owner.Player.RunState.Rng.CombatTargets.NextItem(enemies);
            if (target != null)
            {
                Flash();
                await CreatureCmd.Damage(choiceContext, target, dmg, ValueProp.Unpowered, Owner);
            }
        }

        if (rank >= 4 && !_drewThisTurn && Owner.Player != null)
        {
            _drewThisTurn = true;
            await CardPileCmd.Draw(choiceContext, 1m, Owner.Player);
        }
    }
}

/// <summary>
/// 以后：本回合你打出的下一张牌，将在下回合开始时免费额外打出一次。
/// </summary>
[RegisterPower]
public sealed class YiHouRepeatPower : ModPowerTemplate
{
    private List<CardModel> _queuedCards = [];

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _queuedCards = [];
    }

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override bool AllowNegative => false;

    public override PowerAssetProfile AssetProfile => new(
        ModAssetPaths.PowerIcon("ZhouDaoFlowIcon"),
        ModAssetPaths.PowerIcon("ZhouDaoFlowIcon_p"));

    public override Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Card.Owner.Creature != Owner || Amount <= 0 || cardPlay.Card is YiHouXianGu)
        {
            return Task.CompletedTask;
        }

        if (_queuedCards.Count < Amount)
        {
            _queuedCards.Add(cardPlay.Card);
            Flash();
        }

        return Task.CompletedTask;
    }

    public override async Task AfterSideTurnStart(CombatSide side, IReadOnlyList<Creature> participants, ICombatState combatState)
    {
        if (side != CombatSide.Player || Owner.Player == null || !participants.Contains(Owner))
        {
            return;
        }

        var toPlay = _queuedCards.ToList();
        _queuedCards.Clear();
        await PowerCmd.Remove(this);

        foreach (var src in toPlay)
        {
            var copy = ExhaustingCopy.Create(src);
            await CardPileCmd.AddGeneratedCardToCombat(copy, PileType.Hand, Owner.Player);
        }
    }
}

/// <summary>
/// 似水流年：每回合开始将 1 张 0 费「年蛊·虚」加入手牌，且延迟效果威力 +50%；每 2 回合开始受 3 点年兽反噬（可格挡）。
/// </summary>
[RegisterPower]
public sealed class SiShuiLiuNianPower : ModPowerTemplate
{
    private int _turnCounter;

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override bool AllowNegative => false;

    public override PowerAssetProfile AssetProfile => new(
        ModAssetPaths.PowerIcon("ZhouDaoFlowIcon"),
        ModAssetPaths.PowerIcon("ZhouDaoFlowIcon_p"));

    public override async Task AfterSideTurnStart(CombatSide side, IReadOnlyList<Creature> participants, ICombatState combatState)
    {
        if (side != CombatSide.Player || Owner.Player == null || !participants.Contains(Owner))
        {
            return;
        }

        _turnCounter++;
        Flash();
        for (var i = 0; i < Math.Max(1, Amount); i++)
        {
            var token = combatState.CreateCard<NianGuXuToken>(Owner.Player);
            await CardPileCmd.AddGeneratedCardToCombat(token, PileType.Hand, Owner.Player);
        }

        if (_turnCounter % 2 == 0)
        {
            await CreatureCmd.Damage(new BlockingPlayerChoiceContext(), Owner, 3m, ValueProp.Unpowered, Owner);
        }
    }
}

/// <summary>
/// 三息后现：每回合开始额外抽 1 张牌，且每回合打出的第一张延迟牌倒计时 -1。
/// </summary>
[RegisterPower]
public sealed class SanXiHouXianPower : ModPowerTemplate
{
    private bool _usedReductionThisTurn;

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override bool AllowNegative => false;

    public override PowerAssetProfile AssetProfile => new(
        ModAssetPaths.PowerIcon("ZhouDaoSpeedIcon"),
        ModAssetPaths.PowerIcon("ZhouDaoSpeedIcon_p"));

    public bool TryConsumeFirstDelayReduction()
    {
        if (_usedReductionThisTurn)
        {
            return false;
        }

        _usedReductionThisTurn = true;
        Flash();
        return true;
    }

    public override async Task AfterSideTurnStart(CombatSide side, IReadOnlyList<Creature> participants, ICombatState combatState)
    {
        if (side != CombatSide.Player || Owner.Player == null || !participants.Contains(Owner))
        {
            return;
        }

        _usedReductionThisTurn = false;
        Flash();
        await CardPileCmd.Draw(new BlockingPlayerChoiceContext(), Math.Max(1, Amount), Owner.Player);
    }
}

/// <summary>
/// 冬藏：下回合开始时获得封存的能量与额外抽牌。
/// </summary>
[RegisterPower]
public sealed class DongZangPower : ModPowerTemplate
{
    public int SavedEnergy { get; set; }
    public int SavedDraw { get; set; }

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override bool AllowNegative => false;

    public override PowerAssetProfile AssetProfile => new(
        ModAssetPaths.PowerIcon("ZhouDaoSelfDelayIcon"),
        ModAssetPaths.PowerIcon("ZhouDaoSelfDelayIcon_p"));

    public override async Task AfterSideTurnStart(CombatSide side, IReadOnlyList<Creature> participants, ICombatState combatState)
    {
        if (side != CombatSide.Player || Owner.Player == null || !participants.Contains(Owner))
        {
            return;
        }

        var energy = SavedEnergy;
        var draw = SavedDraw;
        SavedEnergy = 0;
        SavedDraw = 0;
        await PowerCmd.Remove(this);

        if (energy > 0)
        {
            await PlayerCmd.GainEnergy(energy, Owner.Player);
        }

        if (draw > 0)
        {
            await CardPileCmd.Draw(new BlockingPlayerChoiceContext(), draw, Owner.Player);
        }
    }
}

/// <summary>
/// 后患无穷护盾：本回合免疫敌方攻击伤害，但把原本要受的伤害记录下来，回合结束时转化为 2 回合后反噬 + 全体敌人炸弹。
/// </summary>
[RegisterPower]
public sealed class HouHuanShieldPower : ModPowerTemplate
{
    public bool IsUpgradedEffect { get; set; }
    private decimal _absorbedDamage;
    private decimal _pendingDamage;

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;
    public override bool AllowNegative => false;

    public override PowerAssetProfile AssetProfile => new(
        ModAssetPaths.PowerIcon("ZhouDaoSeasonIcon"),
        ModAssetPaths.PowerIcon("ZhouDaoSeasonIcon_p"));

    public override decimal ModifyDamageMultiplicative(
        Creature? target,
        decimal amount,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource,
        CardPlay? cardPlay)
    {
        if (target == Owner && dealer?.IsEnemy == true && props.HasFlag(ValueProp.Move) && amount > 0m)
        {
            // Intent previews use the same query. Only the real damage command commits it.
            _pendingDamage = amount;
            return 0m;
        }

        return 1m;
    }

    public override Task AfterModifyingDamageAmount(CardModel? cardSource)
    {
        _absorbedDamage += _pendingDamage;
        _pendingDamage = 0;
        Flash();
        return Task.CompletedTask;
    }

    public override async Task AfterSideTurnStart(CombatSide side, IReadOnlyList<Creature> participants, ICombatState combatState)
    {
        if (side != CombatSide.Player || !participants.Contains(Owner))
        {
            return;
        }

        var absorbed = _absorbedDamage;
        var upgraded = IsUpgradedEffect;
        await PowerCmd.Remove(this);

        if (absorbed <= 0m)
        {
            return;
        }

        var selfDmg = Math.Max(1m, Math.Floor(absorbed * (upgraded ? 1.0m : 1.2m)));
        var enemyDmg = Math.Max(1m, Math.Floor(absorbed * (upgraded ? 1.5m : 1.0m)));

        var selfDelay = await PowerCmd.Apply<HouHuanSelfDelayPower>(new BlockingPlayerChoiceContext(), Owner, 2m, Owner, null);
        if (selfDelay != null)
        {
            selfDelay.StoredDamage = selfDmg;
        }

        foreach (var enemy in combatState.HittableEnemies.Where(e => e.IsAlive).ToList())
        {
            var turns = ZhouDaoDelayHelper.GetEffectiveDelayTurns(Owner, true, 2);
            var enemyDelay = await PowerCmd.Apply<HouHuanEnemyDelayPower>(new BlockingPlayerChoiceContext(), enemy, turns, Owner, null);
            if (enemyDelay != null)
            {
                enemyDelay.StoredDamage = enemyDmg;
            }
        }
    }
}

/// <summary>
/// 冬裘：每回合结束获得 12 点格挡（每层），且受敌方攻击时给予攻击者 1 层虚弱。
/// </summary>
[RegisterPower]
public sealed class DongQiuPower : ModPowerTemplate
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override bool AllowNegative => false;

    public override PowerAssetProfile AssetProfile => new(
        ModAssetPaths.PowerIcon("ZhouDaoSeasonIcon"),
        ModAssetPaths.PowerIcon("ZhouDaoSeasonIcon_p"));

    public override async Task BeforeSideTurnEnd(PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
    {
        if (side == CombatSide.Player && Owner.IsAlive && participants.Contains(Owner))
        {
            Flash();
            await CreatureCmd.GainBlock(Owner, 12m * Math.Max(1, Amount), ValueProp.Unpowered, null);
        }
    }

    public override async Task AfterDamageReceived(
        PlayerChoiceContext choiceContext,
        Creature target,
        DamageResult result,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource)
    {
        if (target == Owner && dealer != null && dealer != Owner && dealer.IsAlive && props.HasFlag(ValueProp.Move))
        {
            Flash();
            await PowerCmd.Apply<WeakPower>(choiceContext, dealer, 1m, Owner, null);
        }
    }
}

/// <summary>
/// 秋毫：每回合开始给予所有敌人 1 层易伤，并抽 1 张牌。
/// </summary>
[RegisterPower]
public sealed class QiuHaoPower : ModPowerTemplate
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override bool AllowNegative => false;

    public override PowerAssetProfile AssetProfile => new(
        ModAssetPaths.PowerIcon("ZhouDaoSeasonIcon"),
        ModAssetPaths.PowerIcon("ZhouDaoSeasonIcon_p"));

    public override async Task AfterSideTurnStart(CombatSide side, IReadOnlyList<Creature> participants, ICombatState combatState)
    {
        if (side != CombatSide.Player || Owner.Player == null || !participants.Contains(Owner))
        {
            return;
        }

        Flash();
        foreach (var enemy in combatState.HittableEnemies.Where(e => e.IsAlive).ToList())
        {
            await PowerCmd.Apply<VulnerablePower>(new BlockingPlayerChoiceContext(), enemy, Math.Max(1, Amount), Owner, null);
        }

        await CardPileCmd.Draw(new BlockingPlayerChoiceContext(), 1m, Owner.Player);
    }
}
