using System.Runtime.CompilerServices;
using GZR_KZB.Cards;
using GZR_KZB.Relics;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Interop.AutoRegistration;

namespace GZR_KZB.Cards
{
    [RegisterCard(typeof(GuZhenRenCardPool))]
    public sealed class InquiryQiAvatar : PilgrimageChoice { }

    [RegisterCard(typeof(GuZhenRenCardPool))]
    public sealed class InquiryQiPlot : PilgrimageChoice { }
}

namespace GZR_KZB.Core
{
    internal static class QiHarvest
    {
        private const int SeedCost = 5;
        private static readonly ConditionalWeakTable<PlayerCombatState, Battle> Battles = new();

        private sealed class Battle
        {
            internal int BeforeSeed, OpeningGrowth = -1, LastTurn = -1;
            internal bool Guarded, Spent;
            internal Creature? Host;
            internal int Payload;

            // CreatureCmd.Heal sends the *requested* amount through the general HP
            // hook. These events report actual deltas, including clamping. Power
            // insertion already invokes PowerIncreased; do not also count Applied.
            internal void Attach(Creature target)
            {
                Detach();
                Host = target;
                target.BlockChanged += Gain;
                target.CurrentHpChanged += Gain;
                target.PowerIncreased += Power;
            }

            internal void Detach()
            {
                if (Host == null) return;
                Host.BlockChanged -= Gain;
                Host.CurrentHpChanged -= Gain;
                Host.PowerIncreased -= Power;
                Host = null;
                Payload = 0;
            }

            private void Gain(int before, int after) => Add((long)after - before);
            private void Power(PowerModel power, int change, bool silent)
            {
                if (power is StrengthPower) Add(8L * change);
            }

            internal void Add(long gain)
            {
                if (gain > 0 && !Spent && Host is { IsAlive: true })
                    Payload = (int)Math.Min(int.MaxValue, Payload + gain);
            }
        }

        private static QiGongGuo? Fruit(Player p) => p.GetRelic<QiGongGuo>() is { IsMelted: false } fruit ? fruit : null;
        private static bool Live(Player p) => p.PlayerCombatState != null && p.Creature is { IsAlive: true, CombatState: not null } &&
            CombatManager.Instance is { IsInProgress: true, IsOverOrEnding: false };

        internal static int Growth(Player p) => Fruit(p)?.Growth ?? 0;
        internal static bool Avatar(Player p) => Live(p) && Fruit(p)?.Branch == QiGongGuo.AvatarBranch;
        internal static bool Plot(Player p) => Live(p) && Fruit(p)?.Branch == QiGongGuo.PlotBranch;
        internal static Creature? Host(Player p) => Plot(p) && Battles.TryGetValue(p.PlayerCombatState!, out var b) &&
            !b.Spent && b.Host is { IsAlive: true, IsEnemy: true } host && host.CombatState == p.Creature.CombatState ? host : null;
        internal static int Payload(Player p) => Host(p) != null ? Battles.GetOrCreateValue(p.PlayerCombatState!).Payload : 0;

        internal static void Begin(QiGongGuo fruit)
        {
            if (fruit.Owner.PlayerCombatState is not { } state || Fruit(fruit.Owner) != fruit) return;
            var b = Battles.GetOrCreateValue(state);
            if (b.OpeningGrowth < 0) b.OpeningGrowth = fruit.Growth;
        }

        internal static Task End(Player p)
        {
            if (p.PlayerCombatState is { } state && Battles.TryGetValue(state, out var b))
            {
                b.Detach();
                Battles.Remove(state);
            }
            return Task.CompletedTask;
        }

        // Arrive receives only cards that actually changed piles. A new fruit
        // costs five arrivals in a single battle. Only the surplus grows it;
        // a mid-fight pickup cannot back-pay the first-entry Block or Inhale.
        internal static async Task Arrive(PlayerChoiceContext ctx, Player p, int count)
        {
            if (count <= 0 || !Live(p)) return;
            var state = p.PlayerCombatState!;
            var b = Battles.GetOrCreateValue(state);
            var fruit = Fruit(p);
            if (fruit == null)
            {
                if (!QiInheritance.HasVital(p) || p.Relics.Any(r => r is QiGongGuo)) return;
                int seed = Math.Min(count, SeedCost - b.BeforeSeed);
                b.BeforeSeed += seed;
                if (b.BeforeSeed < SeedCost) return;
                count -= seed;
                fruit = await RelicCmd.Obtain<QiGongGuo>(p);
                if (!Live(p) || p.PlayerCombatState != state || Fruit(p) != fruit) return;
            }
            if (fruit.Growth < QiGongGuo.Ripe && count > 0)
                fruit.Growth += Math.Min(count, QiGongGuo.Ripe);
            if (Host(p) != null) b.Add(count * 5L);
            if (b.OpeningGrowth < 0 || b.Guarded) return;
            b.Guarded = true;
            fruit.Flash();
            await CreatureCmd.GainBlock(p.Creature, 3, ValueProp.Unpowered, null);
        }

        internal static async Task Turn(PlayerChoiceContext context, QiGongGuo fruit)
        {
            var p = fruit.Owner;
            if (!Live(p) || p.PlayerCombatState is not { } state || !Battles.TryGetValue(state, out var b) ||
                b.OpeningGrowth < 0 || b.LastTurn == state.TurnNumber || Fruit(p) != fruit) return;
            b.LastTurn = state.TurnNumber;
            bool Current() => Live(p) && p.PlayerCombatState == state && state.TurnNumber == b.LastTurn &&
                p.Creature.CombatState?.CurrentSide == CombatSide.Player && Fruit(p) == fruit;
            if (b.LastTurn == 1)
            {
                if (b.OpeningGrowth >= QiGongGuo.Bloom) QiSea.Grant(p, 1);
                if (b.OpeningGrowth >= QiGongGuo.Ripe && fruit.Branch == 0)
                {
                    var route = await Pilgrimage.Pick(context, p,
                        [ModelDb.Card<InquiryQiAvatar>(), ModelDb.Card<InquiryQiPlot>()], "GZR_KZB_QI_HARVEST_CHOOSE");
                    if (route == null || !Current() || fruit.Branch != 0) return;
                    fruit.Branch = route is InquiryQiAvatar ? QiGongGuo.AvatarBranch : QiGongGuo.PlotBranch;
                    fruit.Flash();
                }
            }
            // A cancelled aim or a dead host can be replaced only on a later
            // player turn. A new host starts empty; an explosion ends this fight's plot.
            if (!Plot(p) || b.Spent || Host(p) != null || !Current()) return;
            b.Detach();
            var target = await QiPicker.ChooseSynced(context, p);
            if (target != null && Current() && !b.Spent && Plot(p) && QiAction.Targets(p).Contains(target))
                b.Attach(target);
        }

        internal static bool CanDetonate(Player p) => Host(p) is { } host && Payload(p) > 0 &&
            p.Creature.CombatState?.CurrentSide == CombatSide.Player && p.PlayerCombatState?.Phase == PlayerTurnPhase.Play &&
            QiAction.Targets(p).Contains(host);

        internal static async Task Detonate(PlayerChoiceContext ctx, Player p)
        {
            if (!CanDetonate(p) || Host(p) is not { } host || p.Creature.CombatState is not { } combat) return;
            var b = Battles.GetOrCreateValue(p.PlayerCombatState!);
            var damage = b.Payload;
            var others = combat.HittableEnemies.Where(c => c != host).ToArray();
            b.Spent = true;
            b.Detach(); // seal the amount before damage triggers healing, retaliation or a phase change
            Fruit(p)!.Flash();
            await CreatureCmd.Damage(ctx, host, damage, ValueProp.Unpowered, p.Creature);
            if (damage < 2 || !Live(p) || p.Creature.CombatState != combat) return;
            var remaining = others.Where(c => c.IsAlive && c.IsHittable && c.CombatState == combat).ToArray();
            if (remaining.Length != 0) await CreatureCmd.Damage(ctx, remaining, damage / 2, ValueProp.Unpowered, p.Creature);
        }
    }
}
