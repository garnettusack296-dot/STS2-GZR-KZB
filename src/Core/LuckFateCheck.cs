#if COMBAT_CHECK
using Godot;
using GZR_KZB.Cards;
using GZR_KZB.Powers;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Monsters;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Runs;

namespace GZR_KZB.Core;

internal static partial class LuckCheck
{
    internal static async Task Fate(Player player, RunState run)
    {
        int? Spare() => player.Creature.GetPower<SpareLuckPower>()?.DisplayAmount;

        foreach (var extra in new[] { true, false })
        {
            var combat = await Fresh(player, run, 5);
            var state = player.PlayerCombatState!;
            var body = player.Creature;
            int Drawn() => state.Hand.Cards.OfType<StartStoneSkin>().Count();
            var vital = combat.CreateCard<HongYunGu>(player);
            var disaster = combat.CreateCard<ZhaoZaiGu>(player);
            var qi = combat.CreateCard<QiYunGu>(player);
            var strike = combat.CreateCard<YingYunGu>(player);
            foreach (var card in new CardModel[] { vital, disaster, qi, strike })
                await CardPileCmd.Add(card, PileType.Hand, skipVisuals: true);

            Check(state.Energy == 3 && vital.Rank == 1, "expected three Energy and rank-one Hong Yun");
            await Use(vital, 0, 0);
            Check(Drawn() == 1 && LuckRoll.Stock(player) == 1 && !body.HasPower<YunDaoDaoHenPower>() &&
                !body.HasPower<ZhuanYunPower>(), "Hong Yun: expected Luck only and draw one");
            await Use(disaster, 0, 0);
            Check(Drawn() == 1 && state.Energy == 3 && LuckRoll.Stock(player) == 3 &&
                body.GetPower<VulnerablePower>()?.Amount == 1 && disaster.Pile == state.ExhaustPile, "Disaster risk or cost");
            Panel(qi, 110);
            Panel(strike, 115);
            Aim(run, extra ? 9 : 10);
            await Use(qi, 1);
            Check(Drawn() == 2 && state.Energy == (extra ? 4 : 3) && Spare() == null && qi.Pile == state.ExhaustPile,
                $"Qi Yun extra={extra}: draw, refund, bank or exhaust");
            Check(strike.Pile == state.Hand && strike.DynamicVars["Chance"].BaseValue == 75, "Qi Yun did not add exactly 20 in hand");
            Panel(strike, 135);
            Aim(run, extra ? 34 : 35);
            await Use(strike, 1);
            Hits(strike, Enumerable.Repeat(8, extra ? 5 : 3).ToArray());
            Check(state.Energy == (extra ? 3 : 2) && Spare() == null && LuckRoll.Stock(player) == 3,
                $"Ying Yun after extra={extra}: Energy {state.Energy}, spare {Spare()}");
        }
        GD.Print("[CombatCheck] Luck: vital + Disaster, Qi Yun 110% 1/2 refunds, Ying Yun 135% 3/5 hits");

        var ctx = new ThrowingPlayerChoiceContext();
        var fate = await Fresh(player, run, 1);
        var enemy = fate.Enemies.Single();
        var other = await CreatureCmd.Add<BigDummy>(fate);
        await PowerCmd.Apply<ArtifactPower>(ctx, other, 1, other, null);
        await Use(fate.CreateCard<MingYunGu>(player), 1, 0);
        Check(player.Creature.GetPower<YunDaoDaoHenPower>()?.Amount == 4 &&
            player.Creature.GetPower<ZhuanYunPower>()?.Amount == 6, "Fate changed its original powers");
        Badge(player, 0, "ready");
        Aim(run, 99);
        await Use(fate.CreateCard<StartSmallBet>(player), 1);
        Check(Spare() == 1 && enemy.GetPower<WeakPower>()?.Amount == 1 &&
            !other.HasPower<WeakPower>() && !other.HasPower<ArtifactPower>(), "Fate at four marks or Artifact");
        Check(LuckRoll.Stock(player) == 1, "Destiny must grant Luck on a shift");
        Aim(run, 96); // 50 + 12 + 15 + 20: winning refunds enough to try once more this turn.
        await Use(fate.CreateCard<QiYunGu>(player), 1);
        Check(Spare() == 0 && player.PlayerCombatState!.Energy == 1, "winning should empty but keep Fate");
        Badge(player, 0, "spent");
        Aim(run, 99);
        await Use(fate.CreateCard<StartSmallBet>(player), 1);
        Check(Spare() == 1 && LuckRoll.Stock(player) == 1 && enemy.GetPower<WeakPower>()?.Amount == 1 && !other.HasPower<WeakPower>(),
            "winning reset the once-per-turn Weak limit");
        await CombatSmokeCheck.NextPlayerTurn(player, fate);
        Check(Spare() == 1, "lost spare across turns");
        Badge(player, 1, "ready");
        var previous = fate.Enemies.ToDictionary(e => e, e => e.GetPower<WeakPower>()?.Amount ?? 0);
        Aim(run, 99);
        await Use(fate.CreateCard<StartSmallBet>(player), 1);
        Check(Spare() == 2 && LuckRoll.Stock(player) == 2 && fate.Enemies.All(e => e.GetPower<WeakPower>()?.Amount == previous[e] + 1),
            "Fate did not rearm next turn");

        var linked = await Fresh(player, run);
        var owner = player.Creature;
        Check(!owner.HasPower<ZhuanYunPower>(), "Fate carryover");
        await CreatureCmd.Add<BigDummy>(linked);
        await PowerCmd.Apply<YunDaoDaoHenPower>(ctx, owner, 7, owner, null);
        Aim(run, 99);
        await Use(linked.CreateCard<LianYunGu>(player), 2);
        Check(Spare() == 1 && owner.HasPower<LinkedLuckPower>() && linked.Enemies.All(e => !e.HasPower<WeakPower>()),
            "group roll repeated, Fate leaked or seven marks triggered Weak");
        var sever = linked.CreateCard<DuanYunGu>(player);
        var first = linked.CreateCard<YingYunGu>(player);
        var second = linked.CreateCard<YinYunGu>(player);
        foreach (var card in new CardModel[] { sever, first, second })
            await CardPileCmd.Add(card, PileType.Hand, CardPilePosition.Bottom, skipVisuals: true);
        Panel(sever, 100);
        await Use(linked.CreateCard<StartFortune>(player), 0, 0);
        Check(sever.DynamicVars["Chance"].BaseValue == 65 && first.DynamicVars["Chance"].BaseValue == 55 &&
            second.DynamicVars["Chance"].BaseValue == 55, "Primer should no longer modify hand probabilities");
        Panel(first, 91);
        Panel(second, 91);
        await Use(sever, 1, 0);
        Check(Spare() == 1 && !owner.HasPower<LinkedLuckPower>() &&
            linked.Enemies.All(e => e.GetPower<VulnerablePower>()?.Amount == 2), "linked Sever spent luck or missed an enemy");
        await CardPileCmd.Add(sever, PileType.Hand, skipVisuals: true);
        Check(sever.DynamicVars["Chance"].BaseValue == 65, "guaranteed Sever overwrote the base");
        GD.Print("[CombatCheck] Luck: Fate, Artifact, turn cap/reset, clean next combat, seven marks, Link/Sever 1/0 rolls");
    }
}
#endif
