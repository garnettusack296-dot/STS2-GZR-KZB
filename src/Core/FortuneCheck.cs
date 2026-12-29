#if COMBAT_CHECK
using Godot;
using GZR_KZB.Cards;
using GZR_KZB.Powers;
using GZR_KZB.Shazhao;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Monsters;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Runs;

namespace GZR_KZB.Core;

internal static partial class LuckCheck
{
    internal static async Task Fortune(Player player, RunState run)
    {
        var ctx = new ThrowingPlayerChoiceContext();
        int Stock() => LuckRoll.Stock(player);
        int Spare() => player.Creature.GetPower<SpareLuckPower>()?.DisplayAmount ?? 0;
        async Task<CombatState> Fight(int draws = 0)
        {
            var fresh = await Fresh(player, run, draws);
            Check(Stock() == 0 && !player.Creature.HasPower<StoredLuckPower>(), "stored luck crossed combats");
            return fresh;
        }
        var combat = await Fight();
        var body = player.Creature;
        async Task<T> Hold<T>(bool plus = false) where T : CardModel
        {
            var card = combat.CreateCard<T>(player);
            if (plus) { card.UpgradeInternal(silent: true); card.FinalizeUpgradeInternal(); }
            await CardPileCmd.Add(card, PileType.Hand, skipVisuals: true);
            Check(card.Pile == player.PlayerCombatState!.Hand && card.IsUpgraded == plus, "fixture rejected " + card.Id);
            return card;
        }
        Task Gain(int amount) => PowerCmd.Apply<StoredLuckPower>(ctx, body, amount, body, null);

        // Actual upgraded Vital plays: no stored values from a previous combat or duplicate boosts.
        for (int rank = 1; rank <= 9; rank++)
        {
            combat = await Fight(1);
            var vital = await Hold<HongYunGu>();
            for (int i = 1; i < rank; i++)
            {
                vital.UpgradeInternal(silent: true);
                vital.FinalizeUpgradeInternal();
            }
            await Use(vital, 0, 0);
            Check(vital.Rank == rank && Stock() == rank && player.PlayerCombatState!.Hand.Cards.Count == 1 &&
                body.GetPower<StoredLuckPower>()!.HoverTips.OfType<HoverTip>().First().Description.Contains($"+{rank * 20}"),
                $"Vital rank {rank}: incorrect draw, amount or displayed percentage");
        }
        GD.Print("[CombatCheck] Fortune: all nine Vital plays, live bonus, one card drawn");
        combat = await Fight();

        // The two zero-cost rolls share the old miss bank, not the spendable stock.
        var miss = await Hold<FeiQian>();
        Panel(miss, 80);
        Aim(run, 80);
        await Use(miss, 0);
        Hits(miss);
        Check(Spare() == 1 && Stock() == 0, "miss turned into spendable luck");
        var guard = await Hold<BiHuo>();
        Panel(guard, 95);
        Aim(run, 94);
        await Use(guard, 0);
        Check(body.Block == 6 && Spare() == 0 && Stock() == 0, "Bi Huo did not settle the miss");
        var normal = await Hold<YingYunGu>();
        Panel(normal, 55);
        foreach (var (stock, chance, sample, hits) in new[] { (0, 80, 79, 1), (1, 100, 99, 1), (5, 180, 80, 1), (9, 260, 59, 3) })
        {
            var dart = await Hold<FeiQian>();
            if (stock > 0) await Gain(stock - Stock());
            if (stock == 1)
            {
                Panel(normal, 75);
                Aim(run, 74); // The under-100 native path must account for stored luck too.
                await Use(normal, 1);
                Hits(normal, 8, 8, 8);
            }
            Panel(dart, chance);
            Aim(run, sample);
            await Use(dart, 0);
            Hits(dart, Enumerable.Repeat(8, hits).ToArray());
            Check(Stock() == stock && Spare() == 0 && dart.DynamicVars["Chance"].BaseValue == 80,
                $"Fei Qian at {stock} luck spent stock or banked a fractional miss");
        }

        // Five marks add 15 points. Reuse the same physical immortal and its cumulative hit log.
        foreach (int sample in new[] { 49, 50 })
        {
            combat = await Fight();
            await PowerCmd.Apply<YunDaoDaoHenPower>(ctx, body, 5, body, null);
            await PowerCmd.Apply<ZhuanYunPower>(ctx, body, 4, body, null);
            await Gain(4);
            var strike = await Hold<YingYunGu>();
            Panel(strike, 150);
            Aim(run, sample);
            await Use(strike, 1);
            int first = sample == 49 ? 5 : 3;
            Hits(strike, Enumerable.Repeat(8, first).ToArray());
            Check(Stock() == 4 && Spare() == 0 && strike.DynamicVars["Chance"].BaseValue == 55, "150% rerouted");

            await Gain(4);
            await PowerCmd.Apply<StrengthPower>(ctx, body, 2, body, null);
            var lot = await Hold<StartDrawLot>();
            Panel(lot, 200);
            Aim(run, sample == 49 ? 0 : 99);
            await Use(lot, 1);
            Hits(lot, 9, 4, 4);
            await PowerCmd.Remove<StrengthPower>(body);

            await Gain(1);
            await CardPileCmd.Add(strike, PileType.Hand, skipVisuals: true);
            Panel(strike, 250);
            Aim(run, sample);
            await Use(strike, 1);
            Hits(strike, Enumerable.Repeat(8, first + (sample == 49 ? 7 : 5)).ToArray());
            Check(Stock() == 9 && Spare() == 0 && strike.DynamicVars["Chance"].BaseValue == 55, "250% rerouted");
        }
        GD.Print("[CombatCheck] Fortune: 0/1/5/9 stock, 150/250% at 49.x and 50.x, 200% Lot 9+4+4, one RNG per roll");

        // Start with three Energy; Metal pays for the other three powers next turn.
        combat = await Fight(30);
        var state = player.PlayerCombatState!;
        int originalHp = body.CurrentHp;
        await CreatureCmd.SetCurrentHp(body, body.MaxHp - 12);
        int wounded = body.CurrentHp;
        async Task Turn(int rolls, int low, int high)
        {
            Aim(run, low, high, rolls);
            var rng = run.Rng.CombatCardSelection;
            var control = new Rng(rng.ToSerializable());
            for (int i = 0; i < rolls; i++) control.NextFloat(100);
            await CombatSmokeCheck.NextPlayerTurn(player, combat);
            Check(new Rng(rng.ToSerializable()).NextFloat(100) == control.NextFloat(100),
                $"five fortunes turn {state.TurnNumber}: expected {rolls} rolls");
        }
        Aim(run, 99);
        await Use(await Hold<FeiQian>(), 0);
        Check(Spare() == 1, "missing spare before elemental powers");
        var metal = await Hold<JinYunGu>();
        var wood = await Hold<MuYunGu>(true);
        Panel(metal, 30);
        Panel(wood, 50);
        await Use(metal, 2, 0);
        await Use(wood, 1, 0);
        await Gain(9); // Increased after play: 210% and 230%, not snapshots of 30% and 50%.
        Check(body.GetPower<MuYunPower>()!.HoverTips.OfType<HoverTip>().First().Description.Contains("230%"),
            "Wood did not preview the upgraded chance with current Luck");
        await Turn(2, 10, 30);
        Check(state.Energy == 5 && body.CurrentHp == wounded + 3 && state.Hand.Cards.Count == 5,
            $"Metal/Wood: energy={state.Energy}, healing={body.CurrentHp - wounded}, hand={state.Hand.Cards.Count}");
        var water = await Hold<ShuiYunGu>();
        var fire = await Hold<HuoYunGu>(true);
        var earth = await Hold<TuYunGu>();
        Check(new ElementLuckCard[] { metal, wood, water, fire, earth }.All(c => c.Rank == 6), "elemental rank");
        Panel(water, 230);
        Panel(fire, 230);
        Panel(earth, 210);
        await Use(water, 1, 0);
        await Use(fire, 2, 0);
        await Use(earth, 2, 0);
        Check(state.Energy == 0 && state.Hand.Cards.Count == 5 && !body.HasPower<StrengthPower>() &&
            !body.HasPower<DexterityPower>(), "elemental powers fired on play");
        for (int i = 1; i <= 3; i++)
        {
            await Turn(i == 3 ? 4 : 5, 50, 100); // Wood heals 3 + 2 + 1, then stops rolling.
            Check(Stock() == 9 && Spare() == 1 && state.Energy == 5 && state.Hand.Cards.Count == 7 &&
                body.CurrentHp == wounded + (i == 1 ? 5 : 6) && body.GetPower<StrengthPower>()?.Amount == 2 * i &&
                body.GetPower<DexterityPower>()?.Amount == 2 * i,
                $"five fortunes {i}: energy={state.Energy}, hand={state.Hand.Cards.Count}, healing={body.CurrentHp - wounded}, " +
                $"str={body.GetPower<StrengthPower>()?.Amount}, dex={body.GetPower<DexterityPower>()?.Amount}");
        }
        await CreatureCmd.SetCurrentHp(body, originalHp);
        GD.Print("[CombatCheck] Fortune: five turn powers, 2/5/5/4 rolls, Wood healed 3+2+1+0");

        combat = await Fight(12);
        state = player.PlayerCombatState!;
        var enemy = combat.Enemies.Single();
        int hp = enemy.CurrentHp;
        await Use(await Hold<ShiYunGu>(), 1, 0);
        await Use(await Hold<ZouYunGu>(), 1, 0);
        foreach (var card in new CardModel[] { await Hold<SanYun>(), await Hold<XiaoZai>(), await Hold<PoYun>(), await Hold<XueYunJinDao>() })
        {
            var target = card.TargetType == TargetType.AnyEnemy ? enemy : null;
            Check(!card.CanPlayTargeting(target), "free play without luck: " + card.Id);
            await CardCmd.AutoPlay(ctx, card, target, skipCardPileVisuals: true);
            Check(Stock() == 0 && body.Block == 0 && enemy.CurrentHp == hp && state.DrawPile.Cards.Count == 12 &&
                state.Energy == 1, "free autoplay effect: " + card.Id);
        }
        var bank = await Hold<NaYun>();
        await Use(bank, 1, 0);
        Check(bank.Pile?.Type == PileType.Exhaust && body.Block == 8 && Stock() == 1 && enemy.CurrentHp == hp,
            "Na Yun: exhaust, block, gain or false payment");
        var scatter = await Hold<SanYun>();
        scatter.BaseReplayCount = 1;
        await Use(scatter, 0, 0);
        Hits(scatter, 9);
        Check(Stock() == 0 && hp - enemy.CurrentHp == 12 && state.DrawPile.Cards.Count == 11, "replay reused one payment");
        await CombatSmokeCheck.NextPlayerTurn(player, combat);
        var expensive = await Hold<PoYun>();
        Check(Stock() == 2 && !expensive.CanPlayTargeting(enemy), "empty refill or partial three-luck payment");
        hp = enemy.CurrentHp;
        await Use(await Hold<XiaoZai>(), 0, 0);
        Check(Stock() == 1 && body.Block == 10 && hp - enemy.CurrentHp == 3, "Xiao Zai: payment, block or trigger");
        await CombatSmokeCheck.NextPlayerTurn(player, combat);
        Check(Stock() == 1, "Shi Yun refilled nonempty stock");

        // Only payment damage reaches the second enemy. Strength must not scale it.
        combat = await Fight(3);
        await CreatureCmd.Add<BigDummy>(combat);
        var main = combat.HittableEnemies.First();
        var other = combat.HittableEnemies.Last();
        await Use(await Hold<ZouYunGu>(), 1, 0);
        await PowerCmd.Apply<StrengthPower>(ctx, body, 2, body, null);
        await Gain(3);
        int primaryHp = main.CurrentHp, otherHp = other.CurrentHp;
        await Use(await Hold<PoYun>(), 1, 0);
        Check(Stock() == 0 && primaryHp - main.CurrentHp == 34 + 3 && otherHp - other.CurrentHp == 3,
            "Po Yun must pay three but trigger once");
        await Gain(3);
        primaryHp = main.CurrentHp;
        otherHp = other.CurrentHp;
        for (int i = 0; i < 3; i++) await Use(await Hold<SanYun>(), 0, 0);
        Check(Stock() == 0 && primaryHp - main.CurrentHp == 3 * (11 + 3) && otherHp - other.CurrentHp == 9 &&
            player.PlayerCombatState!.DrawPile.IsEmpty, "three separate payments must trigger three times");

        combat = await Fight();
        await Use(await Hold<ZouYunGu>(), 1, 0);
        enemy = combat.Enemies.Single();
        foreach (var (plus, stock, damage) in new[] { (false, 3, 6), (true, 5, 8) })
        {
            await Gain(stock);
            hp = enemy.CurrentHp;
            var blade = await Hold<XueYunJinDao>(plus);
            await Use(blade, 1, 0);
            Hits(blade, Enumerable.Repeat(damage, stock).ToArray());
            Check(Stock() == 0 && hp - enemy.CurrentHp == damage * stock + 3, "Golden Blade must spend all and trigger once");
        }
        GD.Print("[CombatCheck] Fortune: no free manual/auto/replay, empty-only refill, payments 3 vs 9 AoE, Blade 3x6/5x8");

        combat = await Fight(1);
        var confused = await Hold<YiLuan>();
        await Gain(1);
        Check(ProbabilitySystem.GetEffectiveChance(confused, 50m) == 30, "inverted failure chance");
        await CardPileCmd.RemoveFromCombat(confused, skipVisuals: true);
        await Gain(9);
        var failure = await Hold<ShiBaiGu>();
        Panel(failure, 201);
        Aim(run, 99);
        hp = body.CurrentHp;
        await Use(failure, 1);
        Check(body.CurrentHp == hp - 4 && player.PlayerCombatState!.Hand.Cards.OfType<ChengGongGu>().Count() == 2,
            "native conversion should pay once and grant two combat rewards");
        await CreatureCmd.SetCurrentHp(body, hp);
        var shadow = await Hold<NiuLiXuYing>();
        Panel(shadow, 225);
        Aim(run, 99);
        enemy = combat.Enemies.Single();
        hp = enemy.CurrentHp;
        await Use(await Hold<StartTakeLot>(), 1);
#if MY_GUZHENREN
        Check(body.GetPowerAmount<VigorPower>() == 8, "native shadow batch did not grant Vigor twice");
#else
        Check(hp - enemy.CurrentHp == 15, "native shadow batch did not hit twice");
#endif
        GD.Print("[CombatCheck] Fortune: inverted chance, native conversion and two shadow effects");
    }
}
#endif
