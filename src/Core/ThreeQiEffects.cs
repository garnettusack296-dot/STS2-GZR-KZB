using System.Runtime.CompilerServices;
using GZR_KZB.Powers;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Vfx;
using MegaCrit.Sts2.Core.Rooms;

namespace GZR_KZB.Core;

internal static class ThreeQiEffects
{
    // Key by the actual player's battle, never the local viewer, a card copy or a dispellable power.
    private static readonly ConditionalWeakTable<PlayerCombatState, object> Sealed = new();
    // Both parents redirect debuffs as well as direct kills to a living Qi Wall.
    // Use the parent's scoped exception for these forms only, not for other cards.
    private static readonly Func<IDisposable>? PierceWall = ParentMod.FindType("Patches.QiHuState")?
        .GetMethod("EnterBypassScope", Type.EmptyTypes)?.CreateDelegate<Func<IDisposable>>();

    internal static void Initialize()
    {
        try
        {
            var heal = AccessTools.DeclaredMethod(typeof(CreatureCmd), nameof(CreatureCmd.Heal),
                [typeof(Creature), typeof(decimal), typeof(bool)]);
            if (heal?.ReturnType != typeof(Task)) throw new MissingMethodException("CreatureCmd.Heal");
            new Harmony(Entry.ModId + ".ThreeQi").Patch(heal, prefix: new HarmonyMethod(typeof(ThreeQiEffects), nameof(PreventHealing)));
        }
        catch (Exception e) { Entry.Logger.Warn("[ThreeQi] Healing restriction unavailable: " + e.Message); }
        if (PierceWall == null) Entry.Logger.Warn("[ThreeQi] Qi Wall scope unavailable");
    }

    private static bool PreventHealing(Creature __0, decimal __1, ref Task __result)
    {
        // Death prevention, scripted transitions and post-combat recovery must still work.
        if (__1 <= 0 || __0.CombatState == null || !__0.HasPower<RenQiShiHengPower>() ||
            !__0.IsHittable || CombatManager.Instance.IsOverOrEnding) return true;
        __result = Task.CompletedTask;
        return false;
    }

    internal static bool IsSealed(Player player) => player?.PlayerCombatState is { } state &&
        player.Creature.CombatState != null && Sealed.TryGetValue(state, out _);

    internal static int StrikeAmount(Creature target) => Math.Max(1, target.MaxHp / 10);
    internal static int BacklashAmount(Player player) => Math.Max(1, (int)(player.Creature.MaxHp * 3L / 10));

    // Unblockable damage still goes through damage caps, redirects and HP-loss modifiers.
    // Both commands below emit the normal HP-change hook. Kill also retains the card source,
    // runs death prevention and lets the encounter own its next phase (never force death).
    private static Task TrueLoss(CardModel card, Creature target, int amount)
    {
        // Show the native number without dispatching an attack or another HP-loss event.
        try
        {
            if (target.GetVfxContainer() is { } layer && NDamageNumVfx.Create(target, amount) is { } number)
                layer.AddChildSafely(number);
        }
        catch (Exception e) { Entry.Logger.Warn("[ThreeQi] Damage number unavailable: " + e.Message); }
        if (amount < target.CurrentHp) return CreatureCmd.SetCurrentHp(target, target.CurrentHp - amount);
        using var scope = target.Monster is Parent.Monsters.LongGong ? PierceWall?.Invoke() : null;
        return CreatureCmd.Kill(target, card);
    }

    internal static Task Backlash(PlayerChoiceContext context, CardModel card)
    {
        var caster = card.Owner.Creature;
        return caster.IsAlive && caster.CombatState != null && !CombatManager.Instance.IsOverOrEnding
            ? TrueLoss(card, caster, BacklashAmount(card.Owner)) : Task.CompletedTask;
    }

    private static bool OrdinaryEnemy(Creature target)
    {
        // Judge each body, not the room: a boss's summons are not bosses. Dominion
        // already distinguishes the base game and Things principals from their adds.
        if (!target.IsEnemy || target.Monster is not { } monster || monster is Parent.Monsters.LongGong ||
            Dominion.Cost(monster) > 1) return false;
        if (target.IsSecondaryEnemy || monster.GetType().Assembly == typeof(MonsterModel).Assembly ||
            monster is Parent.Monsters.QiQiang or Parent.Monsters.YouLongQiQiang or Parent.Monsters.LongQi ||
            monster.GetType().Namespace == "STS2_Things.Monsters") return true;
        // Unknown mod: conservatively protect its principal in an elite/boss encounter.
        return target.CombatState?.Encounter?.RoomType is not (RoomType.Elite or RoomType.Boss);
    }

    internal static async Task Strike(PlayerChoiceContext context, CardModel card, Creature target, int kind)
    {
        var caster = card.Owner.Creature;
        if (caster.CombatState is not { } combat || !caster.IsAlive || card.Owner.PlayerCombatState is not { } state ||
            target.CombatState != combat || !target.IsHittable || CombatManager.Instance.IsOverOrEnding) return;
        int damage = StrikeAmount(target);

        async Task<bool> Mark<T>() where T : ThreeQiImbalancePower
        {
            if (target.HasPower<T>()) return false;
            using var scope = target.Monster is Parent.Monsters.LongGong ? PierceWall?.Invoke() : null;
            await PowerCmd.Apply<T>(context, target, 1, caster, card);
            return target.HasPower<T>(); // Artifact and immediate cleansing use the actual attached state.
        }

        // Resolve the last mark before HP loss: even a lethal third hit must spend the
        // finisher. Never carry its bonus into a revived target or a new boss phase.
        bool added = kind switch
        {
            0 => await Mark<TianQiShiHengPower>(),
            1 => await Mark<DiQiShiHengPower>(),
            2 => await Mark<RenQiShiHengPower>(),
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };
        bool complete = added && target.HasPower<TianQiShiHengPower>() && target.HasPower<DiQiShiHengPower>() &&
            target.HasPower<RenQiShiHengPower>();
        bool finish = complete && Sealed.TryAdd(state, new object());
        if (complete)
        {
            await PowerCmd.Remove<TianQiShiHengPower>(target);
            await PowerCmd.Remove<DiQiShiHengPower>(target);
            await PowerCmd.Remove<RenQiShiHengPower>(target);
        }
        bool Live() => target.CombatState == combat && target.IsHittable && !CombatManager.Instance.IsOverOrEnding;
        if (!Live()) return;
        bool lethal = damage >= target.CurrentHp;
        await TrueLoss(card, target, damage);
        if (finish && !lethal && Live())
            await TrueLoss(card, target, OrdinaryEnemy(target) ? target.CurrentHp : damage);
    }
}
