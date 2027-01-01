using GZR_KZB.Cards;
using GZR_KZB.Core;
using GZR_KZB.Powers;
using GZR_KZB.Relics;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Interop.AutoRegistration;

namespace GZR_KZB.Shazhao;

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class QiWall() : ExtensionShaZhaoCardBase(1, CardType.Skill, TargetType.Self)
{
    public override IEnumerable<CardTag> Tags => [ExpansionDaoTags.QiDao];
    public override bool IsAllowedInBlitz => false;
    public override bool GainsBlock => true;
    protected override IEnumerable<IHoverTip> AdditionalHoverTips => [.. base.AdditionalHoverTips, CanonTips.Tip("QI_SEA")];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(10, ValueProp.Move)];
    public override decimal ModifyBlockAdditive(Creature target, decimal block, ValueProp props,
        CardModel? cardSource, CardPlay? cardPlay) =>
        cardSource == this && props.IsPoweredCardOrMonsterMoveBlock() && IsMutable && CombatState != null
            ? 3 * Math.Min(6, QiSea.Count(Owner)) : 0;
    protected override Task OnPlay(PlayerChoiceContext context, CardPlay play) =>
        CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, play);
    protected override void OnUpgrade() { }
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class QiShear() : ExtensionShaZhaoCardBase(1, CardType.Attack, TargetType.AllEnemies)
{
    public override IEnumerable<CardTag> Tags => [ExpansionDaoTags.QiDao];
    public override bool IsAllowedInBlitz => false;
    protected override IEnumerable<IHoverTip> AdditionalHoverTips => [.. base.AdditionalHoverTips, CanonTips.Tip("QI_SEA")];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(7, ValueProp.Move)];
    public override decimal ModifyDamageAdditive(Creature? target, decimal amount, ValueProp props,
        Creature? dealer, CardModel? cardSource, CardPlay? cardPlay) =>
        cardSource == this && props.IsPoweredAttack() && IsMutable && CombatState != null ? 3 * QiSea.Kinds(Owner) : 0;
    protected override Task OnPlay(PlayerChoiceContext context, CardPlay play) =>
        DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, play).TargetingAllOpponents(CombatState!).Execute(context);
    protected override void OnUpgrade() { }
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class YiQiDaQinNa() : ExtensionShaZhaoCardBase(2, CardType.Attack, TargetType.AnyEnemy)
{
    public override IEnumerable<CardTag> Tags => [ExpansionDaoTags.QiDao];
    public override bool IsAllowedInBlitz => false;
    protected override IEnumerable<IHoverTip> AdditionalHoverTips => [.. base.AdditionalHoverTips, CanonTips.Tip("QI_SEA")];
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new DamageVar(12, ValueProp.Move | ValueProp.Unblockable), new DamageVar("Slam", 8, ValueProp.Move | ValueProp.IsAoe)];
    public override decimal ModifyDamageAdditive(Creature? target, decimal amount, ValueProp props,
        Creature? dealer, CardModel? cardSource, CardPlay? cardPlay) =>
        cardSource == this && props.IsPoweredAttack() && IsMutable && CombatState != null
            ? (props.HasFlag(ValueProp.IsAoe) ? 3 : 4) * QiSea.Count(Owner) : 0;

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        if (!MetalForge.CanStrike(play) || play.Target is not { IsEnemy: true } first) return;
        var targets = QiAction.Targets(Owner).ToArray();
        var second = targets.Length > 1 && !play.IsAutoPlay && !IsClone && !IsDupe
            ? await Aim(context, play, first, targets) : first;
        await Slam(context, play, second);
    }

    // The first target is already in the native card play. Only the owner aims
    // the second arrow; every peer, including replays, resolves the same index.
    private async Task<Creature> Aim(PlayerChoiceContext context, CardPlay play, Creature first, Creature[] targets)
    {
        var sync = RunManager.Instance.PlayerChoiceSynchronizer;
        var id = sync.ReserveChoiceId(Owner);
        await context.SignalPlayerChoiceBegun(Owner, PlayerChoiceOptions.None);
        int? index;
        try
        {
            if (LocalContext.IsMe(Owner) && RunManager.Instance.NetService.Type != NetGameType.Replay)
            {
                index = null;
                try
                {
                    if (NCombatRoom.Instance?.GetCreatureNode(first)?.Hitbox is Godot.Control origin)
                    {
                        var chosen = await QiPicker.Choose(Owner, origin, () => !MetalForge.CanStrike(play));
                        if (chosen != null) index = Array.IndexOf(targets, chosen);
                    }
                }
                catch (Exception ex) { Entry.Logger.Warn("Grand Capture second aim cancelled: " + ex.Message); }
                sync.SyncLocalChoice(Owner, id, PlayerChoiceResult.FromIndex(index));
            }
            else index = (await sync.WaitForRemoteChoice(Owner, id)).AsIndexOrNull();
        }
        finally { await context.SignalPlayerChoiceEnded(); }
        return index is { } i && i >= 0 && i < targets.Length ? targets[i] : first;
    }

    internal Task Slam(PlayerChoiceContext context, CardPlay play, Creature second)
    {
        if (!MetalForge.CanStrike(play) || play.Target is not { IsEnemy: true, IsHittable: true } first)
            return Task.CompletedTask;
        if (second == first || !QiAction.Targets(Owner).Contains(second))
            return PiercingHit(context, play, DynamicVars.Damage.BaseValue);
        // One damage batch, not two independently triggered attacks. No forced
        // movement, monster intent changes, or direct HP edits are involved.
        return CreatureCmd.Damage(context, new[] { first, second }, DynamicVars["Slam"].BaseValue,
            ValueProp.Move | ValueProp.IsAoe, Owner.Creature, this, play);
    }

    protected override void OnUpgrade() { }
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class WuLiangQiHai() : ExtensionShaZhaoCardBase(2, CardType.Power, TargetType.Self)
{
    public override IEnumerable<CardTag> Tags => [ExpansionDaoTags.QiDao];
    public override bool IsAllowedInBlitz => false;
    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
        [.. base.AdditionalHoverTips, CanonTips.Tip("QI_SEA"), HoverTipFactory.FromPower<WuLiangQiHaiPower>()];
    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        if (!MetalForge.Live(play)) return;
        QiSea.Grant(Owner, 2);
        if (!Owner.Creature.HasPower<WuLiangQiHaiPower>())
            await PowerCmd.Apply<WuLiangQiHaiPower>(context, Owner.Creature, 1, Owner.Creature, this);
    }
    protected override void OnUpgrade() { }
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class XiXi() : ExtensionShaZhaoCardBase(1, CardType.Skill, TargetType.AnyEnemy)
{
    public override IEnumerable<CardTag> Tags => [ExpansionDaoTags.QiDao];
    public override bool IsAllowedInBlitz => false;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<IHoverTip> AdditionalHoverTips => [.. base.AdditionalHoverTips, CanonTips.Tip("QI_SEA")];
    internal static bool HasDomain(Player player) => player.GetRelic<XiDi>() is { IsMelted: false };
    protected override bool IsPlayable => IsInCombat && HasDomain(Owner);
    public override bool ShouldPlay(CardModel card, AutoPlayType autoPlayType) =>
        card != this || autoPlayType == AutoPlayType.None || IsPlayable;

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        if (!MetalForge.CanStrike(play) || !HasDomain(Owner) || play.Target is not { IsEnemy: true } target) return;
        int count = target.Block == 0 ? 1 : await MetalForge.Sunder(context, play, target, 8) / 4;
        if (!MetalForge.Live(play)) return;
        if (count > 0)
            await QiSea.Swallow(context, Owner, PileType.Discard.GetPile(Owner).Cards.Reverse().Take(count));
        QiSea.Grant(Owner, 1);
    }
    protected override void OnUpgrade() { }
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class HuAng() : ExtensionShaZhaoCardBase(3, CardType.Attack, TargetType.AnyEnemy)
{
    public override IEnumerable<CardTag> Tags => [ExpansionDaoTags.QiDao];
    public override bool IsAllowedInBlitz => false;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<IHoverTip> AdditionalHoverTips => [.. base.AdditionalHoverTips, CanonTips.Tip("QI_SEA")];
    internal static bool HasDomain(Player player) => player.GetRelic<HuDi>() is { IsMelted: false };
    private static int Stock(CardModel card) => card.IsMutable && card.CombatState != null && card.Owner.PlayerCombatState is { } state
        ? state.DrawPile.Cards.Count + QiSea.Count(card.Owner) : 0;
    protected override bool IsPlayable => IsInCombat && HasDomain(Owner) && !QiSea.BurstUsed(Owner) && Stock(this) > 0;
    public override bool ShouldPlay(CardModel card, AutoPlayType autoPlayType) =>
        card != this || autoPlayType == AutoPlayType.None || IsPlayable;
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new CalculationBaseVar(0), new ExtraDamageVar(4),
         new CalculatedDamageVar(ValueProp.Unpowered).WithMultiplier(static (card, _) => Stock(card))];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        if (!MetalForge.CanStrike(play) || !IsPlayable || CombatState is not { } combat) return;
        // Preserve the chosen direction before on-entry damage can kill a target.
        // Never pass the remainder to newly summoned enemies or a new phase.
        var order = combat.HittableEnemies.ToArray();
        int start = Array.IndexOf(order, play.Target);
        if (start < 0 || !QiSea.SpendBurst(Owner)) return;
        await QiSea.Swallow(context, Owner, PileType.Draw.GetPile(Owner).Cards);
        if (!MetalForge.Live(play)) return;
        var cards = QiSea.Held(Owner).ToArray();
        await QiSea.Release(context, Owner, cards);
        if (!MetalForge.Live(play)) return;
        if (Owner.Creature.GetPower<QiDaoDaoHenPower>() is { Amount: > 0 } marks)
            await PowerCmd.ModifyAmount(context, marks, -Math.Min(2, marks.Amount), Owner.Creature, this);

        decimal damage = cards.Length * DynamicVars.ExtraDamage.BaseValue;
        for (int i = 0; i < order.Length && damage > 0 && MetalForge.Live(play); i++)
        {
            var enemy = order[(start + i) % order.Length];
            if (!enemy.IsAlive || !combat.HittableEnemies.Contains(enemy)) continue;
            var hits = await CreatureCmd.Damage(context, enemy, damage, ValueProp.Unpowered, this, play);
            if (!enemy.IsDead) break;
            damage = hits.FirstOrDefault(hit => hit.Receiver == enemy && hit.WasTargetKilled)?.OverkillDamage ?? 0;
        }
    }
    protected override void OnUpgrade() { }
}
