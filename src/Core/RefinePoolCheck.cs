#if COMBAT_CHECK
using Godot;
using GZR_KZB.Cards;
using GZR_KZB.Powers;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Monsters;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.TestSupport;
using MegaCrit.Sts2.Core.ValueProps;
using Strike = MegaCrit.Sts2.Core.Models.Cards.StrikeIronclad;

namespace GZR_KZB.Core;

internal static class RefinePoolCheck
{
    internal static async Task Run(Player player, CombatState combat, RunState run)
    {
        var context = new ThrowingPlayerChoiceContext();
        var body = player.Creature;
        var enemy = combat.Enemies.Single();
        var state = player.PlayerCombatState!;
        var hand = state.Hand;
        var deck = player.Deck.Cards.Select(c => (c, c.CurrentUpgradeLevel)).ToArray();
        int Heat() => Refine.Heat(body);
        int Marks() => Refine.Marks(body);
        int Damage() => enemy.MaxHp - enemy.CurrentHp;
        int Drawn() => hand.Cards.OfType<Strike>().Count();
        int Products() => state.AllCards.OfType<RefinementToken>().Count();
        void Check(bool ok, string reason)
        {
            if (!ok) throw new InvalidOperationException($"Refinement pool: {reason}; damage={Damage()}, block={body.Block}, " +
                $"heat={Heat()}, marks={Marks()}, products={Products()}, hand={hand.Cards.Count}, energy={state.Energy}");
        }

        async Task<T> Put<T>(PileType pile = PileType.Hand, bool plus = false) where T : CardModel
        {
            var card = combat.CreateCard<T>(player);
            if (plus) { card.UpgradeInternal(silent: true); card.FinalizeUpgradeInternal(); }
            await CardPileCmd.Add(card, pile, skipVisuals: true);
            Check(card.Pile?.Type == pile && card.IsUpgraded == plus, $"fixture {card.Id} in {pile}, upgraded={plus}");
            return card;
        }

        async Task Reset(int draw = 0)
        {
            await CardPileCmd.RemoveFromCombat(state.AllCards.ToArray(), skipVisuals: true);
            foreach (var unit in new[] { body, enemy })
            {
                foreach (var power in unit.Powers.ToArray())
                    if (unit.Powers.Contains(power)) await PowerCmd.Remove(power);
                if (unit.Block > 0) await CreatureCmd.LoseBlock(context, unit, unit.Block, null);
                if (unit.CurrentHp < unit.MaxHp) await CreatureCmd.SetCurrentHp(unit, unit.MaxHp);
            }
            state.ResetEnergy();
            for (var i = 0; i < draw; i++) await Put<Strike>(PileType.Draw);
        }

        async Task Use(CardModel card, int cost, bool exhaust)
        {
            var target = card.TargetType == TargetType.AnyEnemy ? enemy : null;
            Check(card.Pile == hand && card.CanPlayTargeting(target), $"unplayable {card.Id}");
            var before = state.Energy;
            var (energy, stars) = await card.SpendResources();
            Check(energy == cost && state.Energy == before - cost, $"{card.Id} paid {energy}, expected {cost}");
            var paid = new ResourceInfo { EnergySpent = energy, EnergyValue = energy, StarsSpent = stars, StarValue = stars };
            await card.OnPlayWrapper(context, target, false, paid, skipCardPileVisuals: true).WaitAsync(TimeSpan.FromSeconds(4));
            Check(card.Pile?.Type == (exhaust ? PileType.Exhaust : PileType.Discard) && !body.HasPower<ShengLianPower>(),
                $"{card.Id} went to {card.Pile?.Type} or activated the Vital Gu");
        }

        async Task<T> Play<T>(int cost, bool plus = false) where T : RefiningCard
        {
            var card = await Put<T>(plus: plus);
            Check(card.Tags.First() == ExpansionDaoTags.LianDao, $"wrong main path for {card.Id}");
            await Use(card, cost, card is RongCaiGu or DingHuoGu or ShuiLianGu or QiangLianGu or BaiZhanBuDaiGu);
            return card;
        }

        // Only these optional operations may ask a question. All other plays use the throwing context.
        async Task Choose<T>(bool plus, params int[] picks) where T : RefiningCard
        {
            var selector = new TestCardSelector();
            selector.PrepareToSelect(picks);
            using var selection = CardSelectorStack.SetTestSelector(selector);
            await Play<T>(1, plus);
        }

        Check(player.RunState == run && !body.HasPower<ShengLianPower>() && !player.Deck.Cards.OfType<ShengLianGu>().Any(),
            "expected a fresh fight without the Refinement Vital Gu");
        await Reset();
        await Play<CuiHuoGu>(1);
        Check(Damage() == 9 && Heat() == 1 && Products() == 0, "first spark");
        await Play<FengXiangGu>(1, true);
        Check(Damage() == 21 && Heat() == 0 && Products() == 1, "bellows: two hits but one 2-Heat payment");
        var blade = hand.Cards.OfType<ChiRenToken>().Single();
        await Use(blade, 0, true);
        Check(Damage() == 29 && Heat() == 0 && Products() == 1, "blade fueled itself");
        var blood = await Play<XueBenGu>(1, true);
        Check(blood.Rank == 7 && blade.Pile == hand && Products() == 1 && body.Block == 14 && Heat() == 1,
            "Blood Asset did not return the original blade");
        await Use(blade, 0, true);
        Check(Damage() == 37 && Heat() == 1 && Products() == 1, "recovered blade duplicated itself");

        await Reset(draw: 3);
        await Play<CuiHuoGu>(1, true);
        await Play<RongCaiGu>(0, true);
        Check(Damage() == 12 && Drawn() == 2 && Heat() == 2 && Products() == 0, "smelting or early forge");
        await Play<WenLuGu>(1, true);
        Check(body.Block == 10 && Heat() == 0 && Products() == 1, "skill finished furnace");
        await Use(hand.Cards.OfType<YuYiToken>().Single(), 0, true);
        Check(body.Block == 17 && Products() == 1 && Heat() == 0, "robe fueled itself or granted wrong Block");

        foreach (var plus in new[] { false, true })
        {
            await Reset();
            await Put<Strike>(plus: true);
            var left = await Put<CuiHuoGu>();
            var middle = await Put<WenLuGu>();
            var right = await Put<Strike>();
            var last = await Put<Strike>();
            await Play<NingCuiGu>(1, plus);
            Check(body.Block == 6 && left.IsUpgraded && middle.IsUpgraded == plus && !right.IsUpgraded && !last.IsUpgraded,
                $"condense +{plus} did not skip the upgraded card or started at the wrong end");
            await Play<JingLianGu>(2, plus);
            Check(Damage() == (plus ? 20 : 15) && middle.IsUpgraded && right.IsUpgraded && last.IsUpgraded == plus && Heat() == 1,
                "fine refinement did not upgrade exactly two eligible cards");

            await Reset(draw: 4);
            await Play<DingHuoGu>(1, plus);
            var oldRobe = hand.Cards.OfType<YuYiToken>().Single();
            Check(Marks() == (plus ? 2 : 1) && Products() == 1 && Heat() == 0, "steady flame on an empty furnace");
            await Play<ShuiLianGu>(2, plus);
            Check(Marks() == (plus ? 4 : 3) && Products() == 2 && Drawn() == (plus ? 3 : 2) && Damage() == 0,
                "water refinement must forge once, draw and not attack");
            await Use(oldRobe, 0, true);
            Check(body.Block == (plus ? 11 : 10), "held robe ignored later marks");
        }

        await Reset(draw: 9);
        var cold = await Play<LengCuiGu>(1);
        Check(cold.Keywords.Contains(CardKeyword.Retain) && body.Block == 8 && !body.HasPower<BlockNextTurnPower>(),
            "cold quench received the hot bonus");
        var spare = await Put<Strike>();
        var frozen = PileType.Draw.GetPile(player).Cards.Take(3).ToArray();
        await Play<BingLian>(1, true);
        Check(Heat() == 1 && !spare.ShouldRetainThisTurn && frozen.All(c => c.Pile == hand && c.ShouldRetainThisTurn),
            "ice refinement must retain only the three drawn cards");
        await Play<LengCuiGu>(1, true);
        Check(body.Block == 19 && Heat() == 1 && body.GetPower<BlockNextTurnPower>()?.Amount == 4, "quench consumed heat");
        await CombatSmokeCheck.NextPlayerTurn(player, combat);
        Check(body.Block == 4 && spare.Pile?.Type == PileType.Discard && frozen.All(c => c.Pile == hand),
            "quench or ice retention did not carry over");

        foreach (var shield in new[] { 0, 5, 15 })
        {
            await Reset();
            if (shield > 0) await CreatureCmd.GainBlock(enemy, shield, ValueProp.Unpowered, null);
            await Play<QiangLianGu>(1, shield == 15);
            Check(enemy.Block == Math.Max(0, shield - 10) && body.Block == Math.Min(shield, 10) && Damage() == 0 &&
                enemy.GetPower<WeakPower>()?.Amount == (shield == 15 ? 3 : 2) && Products() == 1 && hand.Cards.Single() is YuYiToken,
                $"forced refinement against {shield} Block");
        }
        GD.Print("[CombatCheck] Refinement pool: no Vital, both products, upgrades, draw, retention, real Block theft and recovery passed");

        await Reset();
        var unrelated = await Put<Strike>();
        await Play<FanRanGu>(1);
        await Play<HuiRong>(1);
        Check(hand.Cards.Single() == unrelated && body.Block == 6 && Damage() == 8 && Heat() == 2 && Products() == 0,
            "missing ingredients must not block play, grant extra rewards or consume unrelated cards");
        await Reset();
        var cancelled = await Put<YueMangGu>();
        await Choose<FanRanGu>(false);
        Check(hand.Cards.Single() == cancelled && body.Block == 6 && Heat() == 1, "declined reversal consumed a product");

        async Task Reverse<T>(params Type[] extra) where T : RefinedGu
        {
            await Reset();
            var normal = await Put<Strike>();
            var first = await Put<YueMangGu>();
            var chosen = await Put<T>();
            await Choose<FanRanGu>(true, 1); // second eligible product, not second card in hand
            var parts = hand.Cards.Where(c => c != normal && c != first).ToArray();
            var moon = parts.OfType<Gu.YueGuangGu>().Single();
            Check(normal.Pile == hand && first.Pile == hand && chosen.Pile == state.ExhaustPile && body.Block == 9 && Heat() == 1 &&
                parts.Length == extra.Length + 1 && parts.All(c => c.Keywords.Contains(CardKeyword.Exhaust)) &&
                parts.Where(c => c != moon).Select(c => c.GetType()).SequenceEqual(extra), $"reversal materials for {chosen.Id}");
            await Use(moon, 0, true);
        }
        await Reverse<YueMangGu>(typeof(Gu.XiaoGuangGu), typeof(Gu.XiaoGuangGu));
        await Reverse<YueNiShang>(typeof(Gu.YuPiGu));
        await Reverse<YueXuanGu>(typeof(XuanFengGu));
        await Reverse<YueHenGu>(typeof(Gu.XiaoGuangGu));

        await Reset(draw: 4);
        await Play<BaiZhanBuDaiGu>(0, true);
        var robe = hand.Cards.OfType<YuYiToken>().Single();
        Check(Products() == 1 && Drawn() == 1 && Heat() == 0, "hundred battles generated a duplicate or missed its upgraded draw");
        await CreatureCmd.GainBlock(enemy, 10, ValueProp.Unpowered, null);
        await Choose<HuiRong>(false);
        Check(robe.Pile == hand && enemy.Block == 2 && body.Block == 0 && Drawn() == 1 && Heat() == 1,
            "declined remelt paid a cost or got the bonus");
        await Choose<HuiRong>(true, 0);
        Check(robe.Pile == state.ExhaustPile && enemy.Block == 0 && Damage() == 11 && body.Block == 2 && Drawn() == 3 &&
            Heat() == 2 && Products() == 1, "remelt must steal before hitting and draw only after exhausting the robe");
        var recovered = await Play<XueBenGu>(1);
        Check(recovered.Rank == 6 && robe.Pile == hand && hand.Cards.OfType<YuYiToken>().Count() == 2 &&
            Products() == 2 && Heat() == 0 && body.Block == 12, "expected the same remelted robe plus one new robe");
        GD.Print("[CombatCheck] Refinement pool: four reversal recipes, no material, cancel, pay, recover and forge once passed");

        foreach (var hp in new[] { 1, 2, 3 })
        {
            await Reset();
            await CreatureCmd.SetCurrentHp(body, hp);
            await CreatureCmd.GainBlock(body, 4, ValueProp.Unpowered, null);
            await Play<XueLian>(1, hp == 3);
            Check(body.IsAlive && body.CurrentHp == (hp == 3 ? 1 : hp) && body.Block == 4 &&
                Heat() == (hp == 3 ? 2 : 1) && Damage() == (hp == 3 ? 13 : 10), $"blood refinement at {hp} HP");
        }
        await Reset();
        await Play<MoHua>(1);
        Check(Damage() == 9 && Heat() == 1, "unshielded piercing");
        await CreatureCmd.GainBlock(enemy, 15, ValueProp.Unpowered, null);
        await Play<MoHua>(1, true);
        Check(Damage() == 21 && enemy.Block == 15 && Heat() == 0 && Products() == 1 && hand.Cards.Single() is ChiRenToken,
            "shielded piercing lost Block or failed to finish an attack product");

        await Reset();
        await Play<LianJi>(1);
        Check(body.Block == 9 && Marks() == 1 && Heat() == 0 && Products() == 0, "cleanse minted Heat with no debuffs");
        await PowerCmd.Apply<WeakPower>(context, body, 2, enemy, null);
        await PowerCmd.Apply<VulnerablePower>(context, body, 1, enemy, null);
        await PowerCmd.Apply<FrailPower>(context, body, 1, enemy, null);
        await Play<LianJi>(1, true);
        Check(body.GetPower<WeakPower>()?.Amount == 1 && !body.HasPower<VulnerablePower>() && !body.HasPower<FrailPower>() &&
            body.Block == 22 && Marks() == 2 && Heat() == 0 && Products() == 1 && hand.Cards.Single() is YuYiToken,
            "cleanse must remove one of each before blocking, then forge once");
        await Play<LianJi>(1);
        Check(!body.HasPower<WeakPower>() && Heat() == 1 && Products() == 1 && Marks() == 3, "cleanse counted a spent debuff");

        await Reset();
        await Play<LeiLian>(2);
        Check(Damage() == 10 && Heat() == 1, "cold lightning gained a hit from its own Heat");
        await Reset(draw: 2);
        var other = await CreatureCmd.Add<BigDummy>(combat);
        var before = other.CurrentHp;
        var wind = await Play<FengMo>(1, true);
        Check(wind.Tags.Contains(GuZhenRenTags.FengDao) && Damage() == 8 && before - other.CurrentHp == 8 &&
            Heat() == 1 && Drawn() == 1, "wind grind dual path, group hit or draw");
        await Play<LeiLian>(2, true);
        Check(Damage() == 26 && before - other.CurrentHp == 26 && Heat() == 2 && Products() == 0,
            "hot lightning must strike each enemy three times, not add Heat per hit");
        Check(player.Deck.Cards.Select(c => (c, c.CurrentUpgradeLevel)).SequenceEqual(deck),
            "temporary upgrades, products or reversed ingredients changed the deck");
        GD.Print("[CombatCheck] Refinement pool: HP floor, piercing, cleanse, cold/hot lightning, two enemies and unchanged deck passed");
    }
}
#endif
