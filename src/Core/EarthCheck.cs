#if COMBAT_CHECK
using Godot;
using GZR_KZB.Cards;
using GZR_KZB.Powers;
using GZR_KZB.Shazhao;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Combat.History.Entries;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Encounters.Mocks;
using MegaCrit.Sts2.Core.Models.Monsters;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.ValueProps;

namespace GZR_KZB.Core;

internal static class EarthCheck
{
    internal static async Task Run(Player player, CombatState combat, RunState run)
    {
        var ctx = new ThrowingPlayerChoiceContext();
        var body = player.Creature;
        var state = player.PlayerCombatState!;
        var enemy = combat.Enemies.Single();
        int Stacks<T>() where T : PowerModel => body.GetPower<T>()?.Amount ?? 0;
        bool Guarded() => Stacks<EarthGuardPower>() == 1;
        void Check(bool ok, string reason)
        {
            if (!ok) throw new InvalidOperationException($"Earth: {reason}; round={combat.RoundNumber}, energy={state.Energy}, " +
                $"block={body.Block}, soil={Stacks<JiTuPower>()}, guard={Stacks<EarthGuardPower>()}, hand={state.Hand.Cards.Count}");
        }
        async Task<T> Put<T>(PileType pile = PileType.Hand) where T : CardModel
        {
            var card = combat.CreateCard<T>(player);
            await CardPileCmd.Add(card, pile, CardPilePosition.Top, skipVisuals: true);
            Check(card.Pile?.Type == pile, "place " + card.Id);
            return card;
        }
        async Task Deal(int stock = 0, bool first = false)
        {
            if (!first)
            {
                combat = await CombatSmokeCheck.EnterEncounter<MockMonsterEncounter>(run);
                body = player.Creature;
                state = player.PlayerCombatState!;
                enemy = combat.Enemies.Single();
            }
            Check(!body.HasPower<EarthGuardPower>() && !body.HasPower<ShanBengDiLiePower>() &&
                Stacks<JiTuPower>() == 0 && Stacks<TuDaoDaoHenPower>() == 0 &&
                body.Block == 0 && state.Energy == 3, "carryover into a fresh fight");
            await CardPileCmd.RemoveFromCombat(state.AllCards.ToArray(), skipVisuals: true);
            for (var i = 0; i < stock; i++) await Put<StartStoneSkin>(PileType.Draw);
        }
        async Task Play<T>(int cost, params int[] hits) where T : CardModel
        {
            var card = state.Hand.Cards.OfType<T>().FirstOrDefault() ?? await Put<T>();
            var target = card.TargetType == TargetType.AnyEnemy ? enemy : null;
            Check(card.CanPlayTargeting(target), "unplayable " + card.Id);
            var before = state.Energy;
            var (energy, stars) = await card.SpendResources();
            Check(energy == cost && state.Energy == before - cost, $"{card.Id} paid {energy}, expected {cost}");
            var paid = new ResourceInfo { EnergySpent = energy, EnergyValue = energy, StarsSpent = stars, StarValue = stars };
            await card.OnPlayWrapper(ctx, target, false, paid, true).WaitAsync(TimeSpan.FromSeconds(4));
            Check(state.PlayPile.IsEmpty && (card is not (ShaKengGu or StartPit) || card.Pile == state.ExhaustPile), "pile " + card.Id);
            if (hits.Length == 0) return;
            var actual = CombatManager.Instance.History.Entries.OfType<DamageReceivedEntry>()
                .Where(e => e.CardSource == card && e.Receiver == enemy).Select(e => e.Result.UnblockedDamage).ToArray();
            Check(actual.SequenceEqual(hits), $"{card.Id}: expected [{string.Join(',', hits)}], got [{string.Join(',', actual)}]");
        }
        async Task Hit(int damage, int left)
        {
            var hp = body.CurrentHp;
            await DamageCmd.Attack(damage).FromMonster(enemy.Monster!).WithNoAttackerAnim().Execute(ctx);
            Check(body.Block == left && body.CurrentHp == hp, $"incoming {damage} should leave {left} Block");
        }
        async Task Next(int block, int energy, string reason)
        {
            await CombatSmokeCheck.NextPlayerTurn(player, combat);
            Check(Guarded() && body.Block == block && state.Energy == energy, reason);
        }
        void Quakes(params int[] expected)
        {
            var actual = CombatManager.Instance.History.Entries.OfType<DamageReceivedEntry>()
                .Where(e => e.Receiver == enemy && e.CardSource == null).Select(e => e.Result.TotalDamage).ToArray();
            Check(actual.SequenceEqual(expected), $"ShanBengDiLie expected [{string.Join(',', expected)}], got [{string.Join(',', actual)}]");
        }

        // No Vital: actually draw and spend the last two Energy on the fortified Dragon (21 + 14).
        await Deal(10, first: true);
        var dragon = await Put<JinLongGu>(PileType.Draw);
        await Play<ShaKengGu>(0);
        Check(Guarded() && body.Block == 7 && Stacks<JiTuPower>() == 4 && state.Hand.IsEmpty, "sand pit");
        await Play<PanShiGu>(1);
        Check(Guarded() && body.Block == 17 && Stacks<JiTuPower>() == 7 && state.Energy == 2 &&
            state.Hand.Cards.Count == 1 && dragon.Pile == state.Hand, "fortified draw or stacked guard");
        await Play<JinLongGu>(2, 35);
        Check(state.Energy == 0, "Dragon refund");
        await Next(7, 4, "retention cap or duplicate payout");
        await Play<ShanQiuJuKuiGu>(2, 14, 14);
        Check(body.Block == 17 && Stacks<JiTuPower>() == 11, "Hill with exactly seven old Block");
        await Play<StartRoot>(1);
        await Next(13, 4, "eleven old plus two new, second payout without reapplying guard");
        GD.Print("[CombatCheck] Earth: no Vital, 0+1+2, 17 Block, draw Dragon for 35; 7/4 then Hill x2 and 13/4 passed");

        await Deal(10);
        await Play<PanShiGu>(1);
        Check(Guarded() && body.Block == 10 && Stacks<JiTuPower>() == 3 && state.Hand.IsEmpty, "Boulder drew from its own soil");
        await Hit(8, 2);
        await Next(2, 4, "two left, not topped up to three");
        await Hit(2, 0);
        await Next(0, 3, "broken guard still paid");

        // Install the delayed grant first so the fresh Block can be visible when Guard checks retention.
        await Deal(5);
        await Play<StartRoot>(1);
        await Play<StartPit>(0);
        Check(Guarded() && body.Block == 9 && Stacks<JiTuPower>() == 2 && Stacks<BlockNextTurnPower>() == 2, "shallow pit");
        await Hit(9, 0);
        await Next(2, 3, "fresh Root Block alone counted as retained");
        await Play<StartRock>(1, 8);
        Check(Stacks<JiTuPower>() == 4, "fortified Rock");
        GD.Print("[CombatCheck] Earth: independent Boulder, partial absorption, broken guard, fresh-only Root and shallow pit passed");

        await Deal(5);
        await Play<StartRock>(1, 7);
        Check(Stacks<JiTuPower>() == 0, "bare Rock");
        await Play<StartBank>(1);
        Check(body.Block == 9 && Stacks<JiTuPower>() == 2, "first bank");
        await Play<StartBank>(1);
        Check(body.Block == 15 && Stacks<JiTuPower>() == 4, "second bank");
        await CombatSmokeCheck.NextPlayerTurn(player, combat);
        Check(body.Block == 4 && state.Energy == 3 && !body.HasPower<EarthGuardPower>(), "soil without guard paid Energy");

        await Deal();
        await Play<LingTuGu>(1);
        Check(Guarded() && Stacks<TuDaoDaoHenPower>() == 2 && Stacks<JiTuPower>() == 6 && body.Block == 6, "Territory order");
        await Play<ShanQiuJuKuiGu>(2, 14);
        Check(body.Block == 18 && Stacks<JiTuPower>() == 10, "Hill counted its own Block or missed marks");

        await Deal(5);
        await Put<StartRoot>();
        await Play<DiLiGu>(0);
        Check(Guarded() && Stacks<TuDaoDaoHenPower>() == 1 && Stacks<JiTuPower>() == 5 && body.Block == 9 &&
            Stacks<HuiChunPower>() == 1, "fertile soil with Wood in hand");
        await Next(5, 5, "retained Block and Spring should pay independently");
        await Play<TuBaWangGu>(1);
        Check(Stacks<RitualPower>() == 1 && Stacks<StrengthPower>() == 2, "guarded Tyrant");

        await Deal();
        await Play<TuBaWangGu>(1);
        Check(Stacks<RitualPower>() == 1 && Stacks<StrengthPower>() == 0, "unguarded Tyrant");
        await Play<TianJiangSanShan>(2, 11, 11, 11);
        Check(Guarded() && Stacks<JiTuPower>() == 8 && body.Block == 9, "Three Mountains");
        GD.Print("[CombatCheck] Earth: soil alone, banks, Territory, Hill threshold, Spring, Tyrant and Three Mountains passed");

        // Root grants fresh Block before our clear hook. The old nine must still deal nine.
        await Deal(5);
        var hp = enemy.CurrentHp;
        await Play<StartRoot>(1);
        await Play<ShanBengDiLie>(2);
        Check(Stacks<ShanBengDiLiePower>() == 1 && body.Block == 6, "first quake");
        await Hit(2, 4);
        Quakes(2);
        await Hit(4, 0);
        Quakes(2, 4);
        await CreatureCmd.GainBlock(body, 11, ValueProp.Unpowered, null);
        await Play<ArmorBladeToken>(0, 14);
        Check(body.Block == 6 && enemy.CurrentHp == hp - 25, "blade should spend five before its fourteen-damage attack");
        Quakes(2, 4, 5);
        await CreatureCmd.LoseBlock(ctx, body, 2, enemy);
        await CreatureCmd.LoseBlock(ctx, body, 99, null);
        await CreatureCmd.LoseBlock(ctx, body, 1, body);
        await CreatureCmd.GainBlock(enemy, 3, ValueProp.Unpowered, null);
        await CreatureCmd.LoseBlock(ctx, enemy, 3, body);
        Quakes(2, 4, 5, 2, 4);
        await CreatureCmd.GainBlock(body, 9, ValueProp.Unpowered, null);
        await CombatSmokeCheck.NextPlayerTurn(player, combat);
        Quakes(2, 4, 5, 2, 4, 9);
        Check(body.Block == 2 && hp - enemy.CurrentHp == 40, "natural clear counted fresh Block or a duplicate");
        GD.Print("[CombatCheck] Earth: ShanBengDiLie hit 2/4, blade 5, other removal 2/4, empty 0, clear 9 before fresh 2 passed");

        await Deal(10);
        await Play<ShanBengDiLie>(2);
        var second = await Put<ShanBengDiLie>();
        CardCmd.Upgrade(second);
        await Play<ShanBengDiLie>(1);
        Check(Stacks<ShanBengDiLiePower>() == 2 && state.Energy == 0, "stacked quake or upgrade cost");
        await Play<ShaKengGu>(0);
        await PowerCmd.Apply<StrengthPower>(ctx, body, 5, body, null);
        await Next(4, 4, "soil should retain four of seven");
        Quakes(3, 3);
        await Hit(2, 2);
        Quakes(3, 3, 2, 2);
        await Next(2, 4, "retain everything below cap");
        Quakes(3, 3, 2, 2);

        // Any first roll is lethal. The second stack must pick a different live target.
        var foes = new[] { enemy, await CreatureCmd.Add<BigDummy>(combat), await CreatureCmd.Add<BigDummy>(combat) };
        foreach (var foe in foes) await CreatureCmd.SetCurrentHp(foe, 1);
        await CreatureCmd.LoseBlock(ctx, body, 1, null);
        Check(foes.Count(e => e.IsDead) == 2 && body.Block == 1, "stacked hits did not retarget after a kill");
        GD.Print("[CombatCheck] Earth: ShanBengDiLie 2+1 Energy, soil 7->4 deals 3 twice, 2->2 deals none, two lethal rolls passed");
    }
}
#endif
