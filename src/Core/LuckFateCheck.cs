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

        foreach (var (win, lastPoint) in new[] { (true, false), (false, false), (true, true) })
        {
            var combat = await Fresh(player, run, 5);
            if (!win) await CreatureCmd.Add<BigDummy>(combat);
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
            Check(Drawn() == 2 && body.GetPower<YunDaoDaoHenPower>()?.Amount == 3 &&
                body.GetPower<ZhuanYunPower>()?.Amount == 4, "Hong Yun: marks, rerouting or draw");
            await Use(disaster, 1, 0);
            Check(Drawn() == 4 && state.Energy == 2 && body.GetPower<YunDaoDaoHenPower>()?.Amount == 8 &&
                body.GetPower<VulnerablePower>()?.Amount == 1, "Disaster: cost, draw, risk or eight marks");
            Panel(qi, 74);
            Panel(strike, 79);
            Aim(run, win ? 73 : 74);
            await Use(qi, 1);
            Check(Drawn() == 5 && state.Energy == (win ? 2 : 1) && Spare().GetValueOrDefault() == (win ? 0 : 1) &&
                combat.Enemies.All(e => (e.GetPower<WeakPower>()?.Amount ?? 0) == (win ? 0 : 1)),
                $"Qi Yun win={win}: draw, refund, bank or group Weak");
            Check(strike.Pile == state.Hand && strike.DynamicVars["Chance"].BaseValue == 75, "Qi Yun did not add exactly 20 in hand");
            Panel(strike, win ? 99 : 100);
            Aim(run, win && !lastPoint ? 98 : 99); // The same 99.x must miss at 99% and win at 100%.
            await Use(strike, 1);
            if (lastPoint)
            {
                Hits(strike, 8);
                Badge(player, 1, "spent");
                Check(combat.Enemies.Single().GetPower<WeakPower>()?.Amount == 1 &&
                    strike.DynamicVars["Chance"].BaseValue == 79, "99% was guaranteed or missed transfer");
            }
            else Hits(strike, 8, 8, 8);
            Check(state.Energy == (win ? 1 : 0) && Spare().GetValueOrDefault() == (lastPoint ? 1 : 0),
                $"Ying Yun after win={win}: Energy {state.Energy}, spare {Spare()}");
        }
        GD.Print("[CombatCheck] Luck: 0+1+1+1, drew 2+2+1, Qi Yun 74%, Ying Yun 99/100% hit 8x3, 1/0 Energy left; 99.x missed at 99% only");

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
        Aim(run, 76); // 50 + 12 + 15: winning refunds enough to try once more this turn.
        await Use(fate.CreateCard<QiYunGu>(player), 1);
        Check(Spare() == 0 && player.PlayerCombatState!.Energy == 1, "winning should empty but keep Fate");
        Badge(player, 0, "spent");
        Aim(run, 99);
        await Use(fate.CreateCard<StartSmallBet>(player), 1);
        Check(Spare() == 1 && enemy.GetPower<WeakPower>()?.Amount == 1 && !other.HasPower<WeakPower>(),
            "winning reset the once-per-turn Weak limit");
        await CombatSmokeCheck.NextPlayerTurn(player, fate);
        Check(Spare() == 1, "lost spare across turns");
        Badge(player, 1, "ready");
        var previous = fate.Enemies.ToDictionary(e => e, e => e.GetPower<WeakPower>()?.Amount ?? 0);
        Aim(run, 99);
        await Use(fate.CreateCard<StartSmallBet>(player), 1);
        Check(Spare() == 2 && fate.Enemies.All(e => e.GetPower<WeakPower>()?.Amount == previous[e] + 1),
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
        Check(sever.DynamicVars["Chance"].BaseValue == 65 && first.DynamicVars["Chance"].BaseValue == 65 &&
            second.DynamicVars["Chance"].BaseValue == 55, "Guide chose a guaranteed branch or changed more than one card");
        Panel(first, 100);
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
