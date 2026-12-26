using GZR_KZB.Powers;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
#if MY_GUZHENREN
using System.Reflection;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
#endif

namespace GZR_KZB.Cards;

public abstract partial class OpeningCard
{
    private async Task PlayMystic(PlayerChoiceContext ctx, CardPlay play)
    {
        var body = Owner.Creature;
        var target = play.Target!;
        switch (this)
        {
            case StartRend:
                var paid = SoulPower.Current(body) > SoulPower.Threshold(body) && await SoulPower.Spend(ctx, this, 1);
                await Strike(ctx, play, paid ? 3 : 0);
                break;
            case StartKnock:
                var buildSoul = !SoulPower.Pressure(body);
                await Strike(ctx, play);
                if (buildSoul && body.CombatState?.HittableEnemies.Any() == true)
                    await SoulPower.Gain(ctx, body, 1, this);
                break;
            case StartShield:
                await Guard(play);
                await SoulPower.Gain(ctx, body, 1, this);
                break;
            case StartGather:
                await SoulPower.Gain(ctx, body, 2, this);
                await Guard(play);
                break;

            case StartCutoff:
                // Compare before the hit, with ties, against the same pool the pack hunts.
                var lowest = CombatState!.HittableEnemies.All(e => e.CurrentHp >= target.CurrentHp);
                await Strike(ctx, play);
                if (lowest) await FixedBlock(play, 1);
                break;
#if MY_GUZHENREN
            case StartSpare:
                _mysticSpareTarget = target;
                try { await Strike(ctx, play); }
                finally { _mysticSpareTarget = null; }
                break;
            case StartWatch:
                await Guard(play, CombatState!.Enemies.Any(MysticOwnMark) ? 2 : 0);
                break;
            case StartSnare:
                var marked = MysticOwnMark(target);
                await Inflict<WeakPower>(ctx, play, 1);
                if (marked) await DrawOne(ctx);
                await Guard(play);
                break;
#else
            case StartHunt:
                await Strike(ctx, play, HasStatus<WolfPackPower>() ? 2 : 0);
                break;
            case StartPack:
                await Guard(play);
                if (!HasStatus<WolfPackPower>()) await WolfPackPower.Rally(ctx, this, 1);
                break;
            case StartWhistle:
                await WolfPackPower.Rally(ctx, this, 1);
                await Guard(play);
                break;
#endif

            case StartDelay:
                var pending = target.HasPower<OpeningDelayPower>();
                await Strike(ctx, play, pending ? 2 : 0);
                if (!pending && body.IsAlive && target.IsAlive && target.CombatState != null &&
                    target.CombatState == body.CombatState && !target.HasPower<OpeningDelayPower>())
                {
                    var turns = ZhouDaoDelayHelper.GetEffectiveDelayTurns(body, true, 2);
                    await Inflict<OpeningDelayPower>(ctx, play, turns);
                }
                break;
            case StartHaste:
                // Moon Eclipse counts down to Vulnerable, not damage.
                var delayedDamage = target.Powers.Any(p => p.Amount > 0 && p is
                    OpeningDelayPower or KeHenDelayPower or HouHuanEnemyDelayPower or LiuNianBuLiDelayPower);
                await Strike(ctx, play, delayedDamage ? 2 : 0);
                break;
            case StartDial:
                await Guard(play);
                if (OpeningDelayPower.Earliest(body) is { } blade) await blade.AdvanceCountdownAsync(ctx, 1);
                break;
            case StartYear:
                await Guard(play);
                PileType.Hand.GetPile(Owner).Cards.FirstOrDefault(c =>
                    c.Type == CardType.Attack && !c.ShouldRetainThisTurn)?.GiveSingleTurnRetain();
                break;

            case StartHammer:
            case StartHearth:
                if (this is StartHammer) await Strike(ctx, play);
                else await Guard(play);
                // Once lit, only ShengLianPower.AfterCardPlayed can pay the basic-card bonus.
                if (!HasStatus<ShengLianPower>()) await Refine.Add(ctx, this, 1);
                break;
            default:
                throw new InvalidOperationException($"Unknown Mystic opening card {GetType().Name}.");
        }
    }

#if MY_GUZHENREN
    // Older Kai versions have no slavery system. If its predicate is unavailable,
    // don't protect the target or hard-code a list of bosses here.
    private static readonly Type? MysticMark = ParentMod.FindType("Powers.NuYiPower");
    private static readonly Type? MysticSlaveCard = ParentMod.FindType("Cards.NuLiGu");
    private static readonly MethodInfo? MysticUnconvertible = ParentMod.FindType("Systems.EnslaveSystem")?
        .GetMethod("IsUnconvertible", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic, [typeof(Creature)]);

    private bool MysticOwnMark(Creature enemy) => enemy.IsAlive && enemy.Powers.Any(p =>
        p.GetType() == MysticMark && p.Amount > 0 && p.Applier == Owner.Creature);

    private Creature? _mysticSpareTarget;

    // The engine queries this twice (prediction and execution), after damage
    // modifiers, Block and redirection. No state is consumed by either query.
    public override decimal ModifyHpLostAfterOstyLate(Creature target, decimal amount, ValueProp props,
        Creature? dealer, CardModel? cardSource, DamagePreviewTiming timing)
    {
        amount = base.ModifyHpLostAfterOstyLate(target, amount, props, dealer, cardSource, timing);
        if (cardSource != this || this is not StartSpare || target != _mysticSpareTarget || dealer != Owner.Creature ||
            timing != DamagePreviewTiming.None || !props.HasFlag(ValueProp.Move) || amount < target.CurrentHp ||
            target.Monster == null || target.CombatState == null || !MysticOwnMark(target) ||
            !Owner.Deck.Cards.Any(c => c.GetType() == MysticSlaveCard) ||
            MysticUnconvertible?.Invoke(null, [target]) is not false) return amount;
        return target.CurrentHp - 1m;
    }
#endif
}
