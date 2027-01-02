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
            Check((card.Type == CardType.Power ? card.Pile == null : card.Pile?.Type == (exhaust ? PileType.Exhaust : PileType.Discard)) &&
                !body.HasPower<ShengLianPower>(),
                $"{card.Id} went to {card.Pile?.Type} or activated the Vital Gu");
        }

        async Task<T> Play<T>(int cost, bool plus = false) where T : RefiningCard
        {
            var card = await Put<T>(plus: plus);
            Check(card.Tags.First() == ExpansionDaoTags.LianDao, $"wrong main path for {card.Id}");
            await Use(card, cost, card is RongCaiGu or DingHuoGu or FengXiangGu or BingLian or JingLianGu or
                ShuiLianGu or QiangLianGu or BaiZhanBuDaiGu or XueLian or XueBenGu or LianJi);
            return card;
        }

        async Task Choose<T>(bool plus, params int[] picks) where T : RefiningCard
        {
            var selector = new TestCardSelector();
            selector.PrepareToSelect(picks);
            using var selection = CardSelectorStack.SetTestSelector(selector);
            await Play<T>(typeof(T) == typeof(HuiRong) ? 1 : 0, plus);
        }

        Check(player.RunState == run && !body.HasPower<ShengLianPower>() && !player.Deck.Cards.OfType<ShengLianGu>().Any(),
            "expected a fresh fight without the Refinement Vital Gu");
        var regular = ModelDb.AllCards.OfType<RefiningCard>().Select(c => c.ToMutable()).ToArray();
        Check(regular.Length == 21 && regular.Count(c => c.EnergyCost.Canonical == 0) == 13 &&
            regular.Count(c => c.EnergyCost.Canonical == 1) == 7 &&
            regular.Single(c => c.EnergyCost.Canonical == 3) is SuiXinLianGu, "expected 13 free, 7 one-cost and one forge Power");

        // A single off-path pick matters before the first forge, without a Vital or extra Energy.
        await Reset(draw: 1);
        var dragon = await Put<JinLongGu>();
        var puppet = await Put<ShanQiuJuKuiGu>();
        var bellows = await Play<FengXiangGu>(0);
        Check(Drawn() == 1 && dragon.EnergyCost.GetResolved() == 1 && puppet.EnergyCost.GetResolved() == 2 &&
            state.Energy == 3 && Heat() == 1, "Bellows must discount the leftmost tie");
        await Use(dragon, 1, false);
        Check(dragon.EnergyCost.GetResolved() == 2, "discount lasted for a second play");
        await Use(puppet, 2, false);
        Check(state.Energy == 0 && Damage() == 35 && body.Block == 10, "two off-path attacks did not fit into three Energy");
        await Play<WenLuGu>(0);
        Check(body.Block == 14 && state.Energy == 0 && bellows.Pile == state.ExhaustPile, "free guard at zero Energy");
        GD.Print("[CombatCheck] Refinement support: no Vital, Bellows + Golden Dragon + Mountain Puppet paid 0/1/2; 35 damage, 10 Block");

        foreach (var attackLast in new[] { true, false })
        {
            await Reset(draw: 1);
            var stoke = await Put<CuiHuoGu>();
            var warm = await Put<WenLuGu>();
            await Choose<RongCaiGu>(false);
            await Use(attackLast ? warm : stoke, 0, false);
            await Use(attackLast ? stoke : warm, 0, false);
            await Use(hand.Cards.OfType<RefinementToken>().Single(), 0, true);
            Check(state.Energy == 3 && Damage() == (attackLast ? 12 : 4) && body.Block == (attackLast ? 4 : 11) &&
                body.GetPower<BlockNextTurnPower>()?.Amount == 2 && Heat() == 0 && Drawn() == 1, "quickstart forge order");
        }
        GD.Print("[CombatCheck] Refinement support: 3 Energy left, 12/4 or 4/11, next-turn Block 2");

        await Reset();
        await Use(await Put<SuiXinLianGu>(plus: true), 2, false);
        Check(body.GetPower<SuiXinLianGuPower>() is { Amount: 1, DisplayAmount: 2 } && Heat() == 0 && state.Energy == 1,
            "Refine at Will+ must install exactly once without adding Heat");
        await Reset();
        await Use(await Put<SuiXinLianGu>(), 3, false);
        var will = body.GetPower<SuiXinLianGuPower>() ?? throw new InvalidOperationException("Missing Refine at Will");
        var pool = CombatGuPool.Candidates(player);
        Check(pool.Any(c => c is YiHouXianGu) && pool.Any(c => c is Gu.YuHuo) &&
            pool.All(c => c.CanBeGeneratedInCombat && c is GuZhenRenCardTemplate { Rank: >= 1 and <= 9 }
                and not AbstractGuWuCard and not AbstractXuYingCard and not AbstractShaZhaoCard and not AbstractBenMingGuCard) &&
            pool.SequenceEqual(pool.DistinctBy(c => c.Id).OrderBy(c => c.Id.Entry, StringComparer.Ordinal)), "combat Gu pool");
        var allowed = SuiXinLianGu.Choices(player);
        Check(pool.Any(c => c is Gu.ShiBaiGu) && pool.Any(c => c is ChunGu) &&
            allowed.Any(c => c is ShiYunGu) && allowed.Any(c => c is CaoRenGu) && allowed.Any(c => c is JinXiuShiHeGu) &&
            !allowed.Any(c => c is Gu.ShiBaiGu or Gu.JiuYeShengJiCao or Gu.ZiLiGengShengGu or Gu.ZhiXueGu
                or Gu.XueQiGu or ChunGu or FuShangXianGu or MuYunGu), "at-will blacklist or shared pool leak");
        Check(!deck.Any(t => t.c is YiHouXianGu), "Time Gu must not be in our deck");
        var picker = new AscensionCheck.Picker(player, [
            cards => cards.Single(c => c is Gu.HuoGu),
            cards => { Check(cards.Any(c => c is Gu.YuHuo), "Fire list"); return null; },
            cards => cards.Single(c => c is GuangYinGu),
            cards => { Check(!cards.Any(c => c is ChunGu), "Spring Gu in time picker"); return cards.Single(c => c is YiHouXianGu); },
            cards => cards.Single(c => c is ChiRenToken),
            cards => null,
            cards => cards.Single(c => c is GuangYinGu),
            cards => {
                Check(will.DisplayAmount == 1 && GridExclusions.IsDisabled(cards.Single(c => c is YiHouXianGu)) &&
                    !GridExclusions.IsDisabled(cards.Single(c => c is KeGu)) &&
                    !SuiXinLianGu.Choices(player).Any(c => c is YiHouXianGu), "Later must be visible but unavailable");
                return cards.Single(c => c is KeGu);
            }
        ]);
        using (CardSelectorStack.SetTestSelector(picker))
        {
            await Play<WenLuGu>(0);
            await Play<WenLuGu>(0);
            Check(picker.Screens.Count == 0 && Heat() == 2, "prompt before full Heat");
            await Play<DingHuoGu>(0);
            var chosen = hand.Cards.OfType<YiHouXianGu>().Single();
            Check(will.DisplayAmount == 1 && picker.Screens.Count == 4 && chosen.DeckVersion == null && chosen.Owner == player && !chosen.IsUpgraded &&
                chosen.EnergyCost.GetResolved() == 1 && Products() == 0 && Heat() == 2, "reselect, cost, or leftover heat");
            await Play<MoHua>(0);
            Check(will.DisplayAmount == 1 && hand.Cards.OfType<ChiRenToken>().Count() == 1 && Products() == 1 && Heat() == 0, "normal blade option");
            while (hand.Cards.Count < CardPile.MaxCardsInHand) await Put<Strike>();
            await Refine.Add(context, chosen, 7);
            Check(picker.Valid && picker.Screens.Count == 8 && Heat() == 1 && Products() == 2 &&
                state.DiscardPile.Cards.OfType<YuYiToken>().Count() == 1 && state.DiscardPile.Cards.OfType<KeGu>().Count() == 1 &&
                picker.Screens.SelectMany(s => s).All(c => !combat.ContainsCard(c)) &&
                player.Deck.Cards.Select(c => (c, c.CurrentUpgradeLevel)).SequenceEqual(deck),
                "pass, two products, preview cleanup, overflow or deck isolation");
            await Refine.Add(context, chosen, 6);
            Check(will.DisplayAmount == 0 && body.GetPower<SuiXinLianGuPower>() == will && picker.Screens.Count == 8 &&
                Heat() == 1 && Products() == 4 && SuiXinLianGu.Choices(player).Length == 0, "spent quota must auto-forge without a prompt");
        }
        await CombatSmokeCheck.NextPlayerTurn(player, combat);
        Check(will.DisplayAmount == 2 && !SuiXinLianGu.Choices(player).Any(c => c is KeGu or YiHouXianGu),
            "new turn must restore quota but not used names");
        var foodPath = Pilgrimage.PathCard(GuZhenRenTags.ShiDao).Id;
        var boxes = new AscensionCheck.Picker(player, [
            cards => cards.Single(c => c.Id == foodPath), cards => cards.Single(c => c is JinXiuShiHeGu),
            // Force an otherwise disabled click through the scripted selector.
            cards => cards.Single(c => c.Id == foodPath), cards => cards.Single(c => c is JinXiuShiHeGu),
            cards => cards.Single(c => c is YuYiToken) // Rejected pick returns to the first page.
        ]);
        using (CardSelectorStack.SetTestSelector(boxes))
        {
            await Play<DingHuoGu>(0);
            int beforeRepeat = Products();
            await Play<BaiZhanBuDaiGu>(0);
            Check(boxes.Valid && boxes.Screens.Count == 5 && will.DisplayAmount == 1 && Products() == beforeRepeat + 1 &&
                !boxes.Screens.SelectMany(page => page).Any(GridExclusions.IsDisabled) &&
                state.AllCards.OfType<JinXiuShiHeGu>().Count() == 1 && !SuiXinLianGu.Choices(player).Any(c => c is JinXiuShiHeGu) &&
                CombatGuPool.Candidates(player).Any(c => c is JinXiuShiHeGu), "repeat order, quota cost or shared pool leak");
        }
        GD.Print("[CombatCheck] Refine at Will: paid 3/2, back, skip, full hand, two orders per turn, once per name and automatic forging passed");

        await Reset();
        var forgeAttack = await Put<MoHua>();
        var guard = await Put<Gu.YuPiGu>();
        var sword = await Put<StartStab>();
        await Play<CuiHuoGu>(0);
        Check(sword.IsUpgraded && !guard.IsUpgraded && !forgeAttack.IsUpgraded && Damage() == 4 && Heat() == 1,
            "Stoke should upgrade another path's Attack, not a Skill or Refinement");
        await Play<WenLuGu>(0);
        await Use(forgeAttack, 0, false);
        Check(Damage() == 9 && Heat() == 0 && Products() == 1 && state.Energy == 3, "three free inputs make one blade");
        var blade = hand.Cards.OfType<ChiRenToken>().Single();
        await Use(blade, 0, true);
        Check(Damage() == 17 && Heat() == 0 && Products() == 1, "blade fueled itself");
        var blood = await Play<XueBenGu>(1, true);
        Check(blood.Rank == 7 && blade.Pile == hand && Products() == 1 && body.Block == 16 && Heat() == 1,
            "Blood Asset did not return the original blade");
        await Use(blade, 0, true);
        Check(Damage() == 25 && Heat() == 1 && Products() == 1, "recovered blade duplicated itself");

        await Reset();
        var expensive = await Put<JinLongGu>(PileType.Draw);
        var cheap = await Put<Strike>();
        var freeBellows = await Play<FengXiangGu>(0, true);
        Check(expensive.Pile == hand && expensive.EnergyCost.GetResolved() == 0 && cheap.EnergyCost.GetResolved() == 1,
            "Bellows+ must include the card it just drew");
        var earlier = await Play<XueBenGu>(1);
        Check(freeBellows.Pile == hand, "failed to recover a regular technique without products");
        // The parent rejects duplicate Immortal Gu. Inspect the real exhaust pile instead.
        Check(earlier.Pile == state.ExhaustPile && XueBenGu.Recoverable(state.ExhaustPile.Cards) == null && Products() == 0,
            "Blood Asset must not recover itself");

        await Reset(draw: 3);
        await Play<CuiHuoGu>(0, true);
        await Play<RongCaiGu>(0, true);
        Check(Damage() == 6 && Drawn() == 2 && Heat() == 2 && Products() == 0, "smelting or early forge");
        await Play<WenLuGu>(0, true);
        Check(body.Block == 6 && Heat() == 0 && Products() == 1, "skill finished furnace");
        await Use(hand.Cards.OfType<YuYiToken>().Single(), 0, true);
        Check(body.Block == 13 && Products() == 1 && Heat() == 0, "robe fueled itself or granted wrong Block");
        await Reset(draw: 4);
        var vital = await Put<ShengLianGu>();
        var fuel = await Put<WenLuGu>();
        await Choose<RongCaiGu>(false);
        Check(fuel.Pile == hand && Drawn() == 1, "skipping material must still draw one");
        await Choose<RongCaiGu>(false, 0);
        Check(vital.Pile == hand && fuel.Pile == state.ExhaustPile && Drawn() == 3, "bad material selection or draw");

        foreach (var plus in new[] { false, true })
        {
            await Reset(draw: 1);
            var protectedVital = await Put<ShengLianGu>();
            await Put<Strike>(plus: true);
            var left = await Put<CuiHuoGu>();
            var middle = await Put<WenLuGu>();
            var right = await Put<Strike>();
            var last = await Put<Strike>();
            await Play<NingCuiGu>(0, plus);
            Check(body.Block == 3 && !left.IsUpgraded && !middle.IsUpgraded && right.IsUpgraded && last.IsUpgraded == plus &&
                !protectedVital.IsUpgraded, $"condense +{plus}: upgrade priority");
            await Play<JingLianGu>(1, plus);
            Check(Damage() == 0 && Drawn() == (plus ? 4 : 3) && !protectedVital.IsUpgraded &&
                hand.Cards.Where(c => c != protectedVital).All(c => c.IsUpgraded) && Heat() == 1,
                "fine refinement must upgrade eligible cards including its draw");

            await Reset(draw: 4);
            await Play<DingHuoGu>(0, plus);
            var oldRobe = hand.Cards.OfType<YuYiToken>().Single();
            Check(Marks() == (plus ? 2 : 1) && Products() == 1 && Heat() == 0, "steady flame on an empty furnace");
            await Play<ShuiLianGu>(1, plus);
            Check(Marks() == (plus ? 4 : 3) && Products() == 2 && Drawn() == (plus ? 3 : 2) && Damage() == 0,
                "water refinement must forge once, draw and not attack");
            await Use(oldRobe, 0, true);
            Check(body.Block == (plus ? 11 : 10), "held robe ignored later marks");
        }

        await Reset(draw: 9);
        var spare = await Put<Strike>();
        var costly = await Put<JinLongGu>();
        var tied = await Put<ShanQiuJuKuiGu>();
        await Play<LengCuiGu>(0);
        Check(costly.ShouldRetainThisTurn && !tied.ShouldRetainThisTurn && !spare.ShouldRetainThisTurn && body.Block == 4,
            "cold quench should keep the most expensive, leftmost card");
        var frozen = PileType.Draw.GetPile(player).Cards.Take(2).ToArray();
        await Play<BingLian>(0, true);
        Check(Heat() == 1 && !spare.ShouldRetainThisTurn && frozen.All(c => c.Pile == hand && c.ShouldRetainThisTurn),
            "ice refinement must retain only the two drawn cards");
        await Play<LengCuiGu>(0, true);
        Check(tied.ShouldRetainThisTurn && body.Block == 11 && Heat() == 1, "quench wasted retention or consumed heat");
        await Play<WenLuGu>(0);
        await Play<FengXiangGu>(0);
        Check(costly.EnergyCost.GetResolved() == 1, "failed to discount a retained card");
        await CombatSmokeCheck.NextPlayerTurn(player, combat);
        Check(body.Block == 2 && spare.Pile?.Type == PileType.Discard && frozen.All(c => c.Pile == hand) &&
            costly.Pile == hand && tied.Pile == hand && costly.EnergyCost.GetResolved() == 2,
            "retention, warmth or the turn-only discount failed to expire");

        foreach (var shield in new[] { 0, 5, 15 })
        {
            await Reset();
            if (shield > 0) await CreatureCmd.GainBlock(enemy, shield, ValueProp.Unpowered, null);
            await Play<QiangLianGu>(1, shield == 15);
            Check(enemy.Block == Math.Max(0, shield - 10) && body.Block == Math.Min(shield, 10) && Damage() == 0 &&
                enemy.GetPower<WeakPower>()?.Amount == (shield == 15 ? 3 : 2) && Products() == 1 && hand.Cards.Single() is YuYiToken,
                $"forced refinement against {shield} Block");
        }
        GD.Print("[CombatCheck] Refinement pool: 13 free + 7 one-cost; no Vital, upgrades, draw, retention, theft and recovery passed");

        await Reset();
        var unrelated = await Put<Strike>();
        await Play<FanRanGu>(0);
        await Play<HuiRong>(1);
        Check(hand.Cards.Single() == unrelated && body.Block == 4 && Damage() == 14 && Heat() == 2 && Products() == 0,
            "missing ingredients must not block play, grant extra rewards or consume unrelated cards");
        await Reset();
        var cancelled = await Put<YueMangGu>();
        await Choose<FanRanGu>(false);
        Check(cancelled.Pile == hand && body.Block == 4 && Heat() == 1, "declined reversal consumed a product");

        async Task Reverse<T>(params Type[] extra) where T : RefinedGu
        {
            await Reset();
            var normal = await Put<Strike>();
            var first = await Put<YueMangGu>();
            var chosen = await Put<T>();
            await Choose<FanRanGu>(true, 1);
            var parts = hand.Cards.Where(c => c != normal && c != first).ToArray();
            var moon = parts.OfType<Gu.YueGuangGu>().Single();
            Check(normal.Pile == hand && first.Pile == hand && chosen.Pile == state.ExhaustPile && body.Block == 7 && Heat() == 1 &&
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
        await CreatureCmd.GainBlock(enemy, 20, ValueProp.Unpowered, null);
        await Choose<HuiRong>(false);
        Check(robe.Pile == hand && enemy.Block == 6 && body.Block == 6 && Drawn() == 1 && Heat() == 1,
            "declined remelt should still steal Block without drawing");
        await Choose<HuiRong>(true, 0);
        Check(robe.Pile == state.ExhaustPile && enemy.Block == 0 && Damage() == 11 && body.Block == 12 && Drawn() == 3 &&
            Heat() == 2 && Products() == 1, "remelt must steal before hitting and draw only after exhausting the robe");
        var recovered = await Play<XueBenGu>(1);
        Check(recovered.Rank == 6 && robe.Pile == hand && hand.Cards.OfType<YuYiToken>().Count() == 2 &&
            Products() == 2 && Heat() == 0 && body.Block == 20, "expected the same remelted robe plus one new robe");
        GD.Print("[CombatCheck] Refinement pool: four reversal recipes, no material, cancel, pay, recover and forge once passed");

        foreach (var hp in new[] { 1, 2, 3 })
        {
            await Reset(draw: 2);
            var held = await Put<Strike>();
            await CreatureCmd.SetCurrentHp(body, hp);
            await CreatureCmd.GainBlock(body, 4, ValueProp.Unpowered, null);
            await Play<XueLian>(0, hp == 3);
            Check(body.IsAlive && body.CurrentHp == (hp == 3 ? 1 : hp) && body.Block == 4 && !held.IsUpgraded &&
                Heat() == (hp == 3 ? 2 : 1) && Damage() == 0 && Drawn() == (hp == 3 ? 3 : 2) &&
                hand.Cards.Count(c => c.IsUpgraded) == (hp == 3 ? 2 : 0), $"blood refinement at {hp} HP");
        }
        await Reset();
        await Play<MoHua>(0);
        Check(Damage() == 5 && Heat() == 1, "unshielded piercing");
        await CreatureCmd.GainBlock(enemy, 15, ValueProp.Unpowered, null);
        await Play<MoHua>(0, true);
        Check(Damage() == 13 && enemy.Block == 15 && Heat() == 0 && Products() == 1 && hand.Cards.Single() is ChiRenToken,
            "shielded piercing lost Block or failed to finish an attack product");

        await Reset();
        await Play<LianJi>(0);
        Check(body.Block == 5 && Marks() == 1 && Heat() == 0 && Products() == 0, "cleanse minted Heat with no debuffs");
        await PowerCmd.Apply<WeakPower>(context, body, 2, enemy, null);
        await PowerCmd.Apply<VulnerablePower>(context, body, 1, enemy, null);
        await PowerCmd.Apply<FrailPower>(context, body, 1, enemy, null);
        await Play<LianJi>(0, true);
        Check(body.GetPower<WeakPower>()?.Amount == 1 && !body.HasPower<VulnerablePower>() && !body.HasPower<FrailPower>() &&
            body.Block == 13 && Marks() == 2 && Heat() == 0 && Products() == 1 && hand.Cards.Single() is YuYiToken,
            "cleanse must remove one of each before blocking, then forge once");
        await Play<LianJi>(0);
        Check(!body.HasPower<WeakPower>() && Heat() == 1 && Products() == 1 && Marks() == 3, "cleanse counted a spent debuff");

        await Reset();
        await Play<LeiLian>(1);
        Check(Damage() == 6 && Heat() == 1 && Products() == 0, "cold lightning gained a hit from its own Heat");
        await Reset(draw: 2);
        var other = await CreatureCmd.Add<BigDummy>(combat);
        var before = other.CurrentHp;
        var wind = await Play<FengMo>(1, true);
        Check(wind.Tags.Contains(GuZhenRenTags.FengDao) && Damage() == 8 && before - other.CurrentHp == 8 &&
            Heat() == 1 && Drawn() == 1, "wind grind dual path, group hit or draw");
        await Play<LeiLian>(1, true);
        Check(Damage() == 20 && before - other.CurrentHp == 20 && Heat() == 2 && Products() == 0,
            "hot lightning must strike each enemy three times, not add Heat per hit");
        Check(player.Deck.Cards.Select(c => (c, c.CurrentUpgradeLevel)).SequenceEqual(deck),
            "temporary upgrades, products or reversed ingredients changed the deck");
        GD.Print("[CombatCheck] Refinement pool: HP floor, piercing, cleanse, cold/hot lightning, two enemies and unchanged deck passed");
    }
}
#endif
