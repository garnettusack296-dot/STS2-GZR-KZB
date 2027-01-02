using System.Runtime.CompilerServices;
using GZR_KZB.Assets;
using GZR_KZB.Core;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.MonsterMoves.MonsterMoveStateMachine;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Content;

namespace GZR_KZB.Powers;

[Flags]
internal enum CounterIntent
{
    None = 0, Attack = 1, Strengthen = 2, Guard = 4, Afflict = 8, Status = 16,
    Heal = 32, Summon = 64, Escape = 128
}

[RegisterPower]
public sealed class QianJieSealPower : ModPowerTemplate
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;
    public override PowerAssetProfile AssetProfile => new(
        ModAssetPaths.PowerIcon(nameof(QianJieSealPower)), ModAssetPaths.PowerIcon("QianJieSealPower_p"));

    // One execution per announced move, but every caster keeps their own protection.
    // Resolve shared effects through the first still-active caster, never once per player.
    private sealed class Seal(Creature foe)
    {
        internal Creature Foe { get; } = foe;
        internal Dictionary<QianJieSealPower, CounterIntent> Casters { get; } = [];
        internal List<Creature>? Reinforcements;

        internal bool Stops(CounterIntent kind, QianJieSealPower? requester = null)
        {
            foreach (var (power, effects) in Casters)
            {
                if (power._acting != this || !effects.HasFlag(kind) || !power.Owner.IsAlive ||
                    power.Owner.CombatState != Foe.CombatState) continue;
                if (requester == null || requester == power) return true;
                if (kind is not (CounterIntent.Afflict or CounterIntent.Status)) return false;
            }
            return false;
        }
    }

    private static readonly ConditionalWeakTable<MoveState, Seal> Pending = new();
    private HashSet<MoveState>? _moves;
    private HashSet<MoveState> Moves => _moves ??= [];
    private Seal? _acting;
    private static bool _installed;

    internal static CounterIntent Read(Creature foe)
    {
        if (foe.Monster?.NextMove is not { } move || move.Intents.Any(x => x.IntentType == IntentType.Hidden))
            return CounterIntent.None;
        var effects = CounterIntent.None;
        var scripted = foe.CombatState?.Encounter?.RoomType == RoomType.Boss && foe.IsPrimaryEnemy;
        foreach (var intent in move.Intents)
            effects |= intent.IntentType switch
            {
                IntentType.Attack or IntentType.DeathBlow when intent is AttackIntent { DamageCalc: not null } => CounterIntent.Attack,
                IntentType.Buff => CounterIntent.Strengthen,
                IntentType.Defend => CounterIntent.Guard,
                IntentType.Debuff or IntentType.DebuffStrong or IntentType.CardDebuff => CounterIntent.Afflict,
                IntentType.StatusCard => CounterIntent.Status,
                IntentType.Heal => CounterIntent.Heal,
                IntentType.Summon when !scripted => CounterIntent.Summon,
                IntentType.Escape when !scripted => CounterIntent.Escape,
                _ => CounterIntent.None
            };
        return _installed ? effects : effects & CounterIntent.Attack;
    }

    internal static int BlockFor(Creature foe, Creature me)
    {
        if (foe.Monster is not { } monster || !Read(foe).HasFlag(CounterIntent.Attack) ||
            me.CombatState is not { } combat || me.Player is not { } player) return 0;
        long total = 0;
        // The vanilla convenience method computes for LocalContext.GetMe. A remote caster
        // may have different Vulnerable, Weak and one-hit counters; always compute for me.
        foreach (var attack in monster.NextMove.Intents.OfType<AttackIntent>())
        {
            if (attack.DamageCalc is not { } damage || attack.IntentType is not (IntentType.Attack or IntentType.DeathBlow)) continue;
            int hits = attack is MultiAttackIntent ? SnatchedHitPower.Remaining(foe, attack.Repeats) : 1;
            decimal one = RuleIntent.ForAttacker(foe, () => Hook.ModifyDamage(player.RunState, combat, me, foe, damage(),
                ValueProp.Move, null, null, ModifyDamageHookType.All, CardPreviewMode.None, out _));
            if (foe.HasPower<RuleLimitPower>()) one = Math.Min(one, RuleLimitPower.Cap);
            total += (long)Math.Clamp(decimal.Truncate(one), 0m, int.MaxValue) * Math.Max(0, hits);
            if (total >= int.MaxValue) return int.MaxValue;
        }
        return (int)total;
    }

    internal static async Task Counter(PlayerChoiceContext context, CardPlay play, Creature foe)
    {
        if (foe.Monster?.NextMove is not { } move) return;
        var me = play.Player.Creature;
        var effects = Read(foe) & ~CounterIntent.Attack;
        var block = BlockFor(foe, me);
        if (block > 0) await CreatureCmd.GainBlock(me, block, ValueProp.Unpowered, play);
        if (effects == CounterIntent.None || !me.IsAlive || !foe.IsAlive || move != foe.Monster.NextMove) return;
        var power = me.GetPower<QianJieSealPower>() ?? await PowerCmd.Apply<QianJieSealPower>(context, me, 1, me, play.Card);
        if (power != null && me.Powers.Contains(power) && power.Moves.Add(move))
            Pending.GetValue(move, _ => new Seal(foe)).Casters.Add(power, effects);
    }

    internal static void Install()
    {
        var patch = new Harmony(Entry.ModId + ".QianJieSeal");
        try
        {
            HarmonyMethod Method(string name) => new(typeof(QianJieSealPower), name);
            patch.Patch(AccessTools.DeclaredMethod(typeof(MoveState), nameof(MoveState.PerformMove), [typeof(IEnumerable<Creature>)]),
                prefix: Method(nameof(Begin)), postfix: Method(nameof(End)));
            patch.Patch(AccessTools.DeclaredMethod(typeof(CreatureCmd), nameof(CreatureCmd.Heal), [typeof(Creature), typeof(decimal), typeof(bool)]),
                prefix: Method(nameof(PreventHeal)));
            patch.Patch(AccessTools.DeclaredMethod(typeof(CreatureCmd), nameof(CreatureCmd.Escape), [typeof(Creature), typeof(bool)]),
                prefix: Method(nameof(PreventEscape)));
            _installed = true;
        }
        catch (Exception ex)
        {
            patch.UnpatchAll(patch.Id);
            Entry.Logger.Warn($"Qian Jie: only attack forecasts available: {ex.Message}");
        }
    }

    private static bool Begin(MoveState __instance, ref bool ____performedAtLeastOnce, ref Task __result, out Seal? __state)
    {
        __state = null;
        if (!Pending.TryGetValue(__instance, out var seal) || seal.Foe.Monster?.NextMove != __instance ||
            !seal.Foe.IsAlive) return true;
        Pending.Remove(__instance);
        foreach (var power in seal.Casters.Keys)
        {
            power.Moves.Remove(__instance);
            if (!power.Owner.IsAlive || !power.Owner.Powers.Contains(power) ||
                seal.Foe.CombatState != power.Owner.CombatState || power._acting != null) continue;
            power._acting = __state = seal;
            power.Flash();
        }
        if (__state == null) return true;
        // A pure ordinary summon/escape has no other effect to keep. Still let the monster
        // advance its own move machine. Never skip an attack, a hidden move or a boss transition.
        if (__instance.Intents.Count == 0 || !__instance.Intents.All(i =>
            i.IntentType == IntentType.Summon && seal.Stops(CounterIntent.Summon) ||
            i.IntentType == IntentType.Escape && seal.Stops(CounterIntent.Escape))) return true;
        ____performedAtLeastOnce = true;
        __result = Task.CompletedTask;
        return false;
    }

    private static void End(Seal? __state, ref Task __result)
    {
        if (__state != null) __result = Finish(__state, __result);
    }

    private static async Task Finish(Seal seal, Task move)
    {
        try { await move; }
        finally
        {
            foreach (var power in seal.Casters.Keys)
                if (power._acting == seal) power._acting = null;
        }
        // A compound summon can also deal damage. Keep that action and dismiss only
        // the ordinary reinforcements it actually added, without killing them for rewards.
        if (seal.Reinforcements != null)
        {
            foreach (var creature in seal.Reinforcements)
                if (creature.IsAlive && creature.IsEnemy && creature.CombatState == seal.Foe.CombatState &&
                    creature.Monster is { } model && !model.ShouldStopCombatFromEnding())
                    await CreatureCmd.Escape(creature);
        }
        foreach (var power in seal.Casters.Keys)
            if (power._acting == null && power.Moves.Count == 0 && power.Owner.Powers.Contains(power))
                await PowerCmd.Remove(power);
    }

    private bool Stops(CounterIntent kind) => _acting?.Stops(kind, this) == true;

    public override bool TryModifyPowerAmountReceived(PowerModel power, Creature target, decimal amount,
        Creature? applier, out decimal modifiedAmount)
    {
        modifiedAmount = amount;
        if (_acting == null || amount == 0 || (applier != null && applier != _acting.Foe) ||
            (amount < 0 && !power.AllowNegative) || power is PlayerTribulationPower or CourtWardPower or FateClockPower) return false;
        var type = power.GetTypeForAmount(amount);
        if (!(target.IsEnemy && type == PowerType.Buff && Stops(CounterIntent.Strengthen)) &&
            !(target == Owner && type == PowerType.Debuff && Stops(CounterIntent.Afflict))) return false;
        modifiedAmount = 0m;
        return true;
    }

    public override decimal ModifyBlockMultiplicative(Creature target, decimal block, ValueProp props,
        CardModel? cardSource, CardPlay? cardPlay) =>
        target.IsEnemy && cardSource == null && Stops(CounterIntent.Guard) ? 0m : 1m;

    public override bool ShouldAfflict(CardModel card, AfflictionModel affliction) =>
        !Stops(CounterIntent.Afflict) || !card.IsMutable || card.Owner != Owner.Player;

    public override Task AfterCardGeneratedForCombat(CardModel card, Player? creator) =>
        Stops(CounterIntent.Status) && card.Owner == Owner.Player && UnravelRules.Harmful(card) &&
        card.Pile?.Type is PileType.Draw or PileType.Discard or PileType.Hand
            ? CardPileCmd.RemoveFromCombat(card) : Task.CompletedTask;

    public override Task AfterCreatureAddedToCombat(Creature creature)
    {
        if (Stops(CounterIntent.Summon) && creature.IsEnemy && creature != _acting!.Foe)
            (_acting.Reinforcements ??= []).Add(creature);
        return Task.CompletedTask;
    }

    private static bool PreventHeal(Creature __0, decimal __1, ref Task __result)
    {
        if (__1 <= 0 || !__0.IsEnemy || !__0.IsAlive || __0.CombatState is not { } fight ||
            !fight.Players.Any(p => p.Creature.GetPower<QianJieSealPower>()?.Stops(CounterIntent.Heal) == true)) return true;
        __result = Task.CompletedTask;
        return false;
    }

    private static bool PreventEscape(Creature __0, ref Task __result)
    {
        if (!__0.IsEnemy || __0.CombatState is not { } fight || !fight.Players.Any(p =>
            p.Creature.GetPower<QianJieSealPower>() is { } seal && seal.Stops(CounterIntent.Escape) && seal._acting!.Foe == __0)) return true;
        __result = Task.CompletedTask;
        return false;
    }

    public override Task AfterSideTurnEnd(PlayerChoiceContext context, CombatSide side, IEnumerable<Creature> participants) =>
        side == CombatSide.Enemy ? PowerCmd.Remove(this) : Task.CompletedTask;

    public override Task AfterRemoved(Creature oldOwner)
    {
        foreach (var move in Moves)
            if (Pending.TryGetValue(move, out var pending) && pending.Casters.Remove(this) && pending.Casters.Count == 0)
                Pending.Remove(move);
        Moves.Clear();
        _acting = null;
        return Task.CompletedTask;
    }
}
