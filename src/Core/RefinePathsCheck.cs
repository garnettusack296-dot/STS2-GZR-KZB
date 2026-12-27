#if COMBAT_CHECK
using Godot;
using GZR_KZB.Cards;
using GZR_KZB.Powers;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Combat.History.Entries;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Monsters;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.ValueProps;
using Strike = MegaCrit.Sts2.Core.Models.Cards.StrikeIronclad;

namespace GZR_KZB.Core;

internal static class RefinePathsCheck
{
    internal static async Task Run(Player player, CombatState combat, RunState run)
    {
        var context = new ThrowingPlayerChoiceContext();
        var state = player.PlayerCombatState!;
        var hand = state.Hand;
        var body = player.Creature;
        var enemy = combat.Enemies.Single();
        var deck = player.Deck.Cards.Select(c => (c, c.CurrentUpgradeLevel)).ToArray();
        var played = new HashSet<Type>();
        var branches = new HashSet<string>();
        int Stacks<T>() where T : PowerModel => body.GetPower<T>()?.Amount ?? 0;
        int Foe<T>() where T : PowerModel => enemy.GetPower<T>()?.Amount ?? 0;
        int Drawn() => hand.Cards.OfType<Strike>().Count();
        int Products() => state.AllCards.OfType<RefinementToken>().Count();

        void Check(bool ok, string detail)
        {
            if (!ok) throw new InvalidOperationException($"RefinePaths: {detail}; enemy={enemy.CurrentHp}/{enemy.MaxHp}, " +
                $"block={body.Block}, hand={hand.Cards.Count}, heat={Refine.Heat(body)}, products={Products()}");
        }

        // Count individual hits on this target from this physical card, not incidental power damage.
        void Hits(CardModel card, int count, int amount, Creature? receiver = null)
        {
            var hits = CombatManager.Instance.History.Entries.OfType<DamageReceivedEntry>()
                .Where(e => e.CardSource == card && e.Receiver == (receiver ?? enemy))
                .Select(e => e.Result.UnblockedDamage).ToArray();
            Check(hits.Length == count && hits.All(h => h == amount),
                $"{card.Id}: wanted {count} x {amount}, got [{string.Join(',', hits)}]");
        }

        async Task<T> Put<T>(PileType pile = PileType.Hand, bool plus = false) where T : CardModel
        {
            var card = combat.CreateCard<T>(player);
            if (plus) { card.UpgradeInternal(silent: true); card.FinalizeUpgradeInternal(); }
            await CardPileCmd.Add(card, pile, CardPilePosition.Top, skipVisuals: true);
            Check(card.Pile?.Type == pile && card.IsUpgraded == plus, $"fixture {card.Id} did not reach {pile}");
            return card;
        }

        // Never let a previous mark, sword wound, temporary Strength or a reshuffled
        // product supply the effect under test. The permanent deck is left untouched.
        async Task Reset(int draw = 0)
        {
            await CardPileCmd.RemoveFromCombat(state.AllCards.ToArray(), skipVisuals: true);
            foreach (var unit in combat.Enemies.Append(body))
            {
                foreach (var power in unit.Powers.ToArray())
                    if (unit.Powers.Contains(power)) await PowerCmd.Remove(power);
                if (unit.Block > 0) await CreatureCmd.LoseBlock(context, unit, unit.Block, null);
                if (unit.CurrentHp < unit.MaxHp) await CreatureCmd.SetCurrentHp(unit, unit.MaxHp);
            }
            state.ResetEnergy();
            for (var i = 0; i < draw; i++) await Put<Strike>(PileType.Draw);
        }

        async Task<T> Play<T>(bool plus = false, T? held = null) where T : RefinedGu
        {
            var card = held ?? await Put<T>(plus: plus);
            var target = card.TargetType == TargetType.AnyEnemy ? enemy : null;
            Check(card.Pile == hand && card.CanPlayTargeting(target), $"unplayable {card.Id}");
            var heat = Refine.Heat(body);
            var products = Products();
            var cost = card is DouShuaiDengGu ? 0 : card is WanJiao ? 2 : 1;
            var before = state.Energy;
            var (energy, stars) = await card.SpendResources();
            Check(energy == cost && state.Energy == before - cost, $"{card.Id} paid {energy} instead of {cost}");
            var paid = new ResourceInfo { EnergySpent = energy, EnergyValue = energy, StarsSpent = stars, StarValue = stars };
            await card.OnPlayWrapper(context, target, false, paid, skipCardPileVisuals: true).WaitAsync(TimeSpan.FromSeconds(4));
            var exhaust = card is CaiJianGu or LingYaGu or FeiXueGu or DouShuaiDengGu or WanWoXianGu or WanJiao;
            Check(card.Pile?.Type == (exhaust ? PileType.Exhaust : PileType.Discard), $"{card.Id} went to {card.Pile?.Type}");
            if (card is BranchGu branch)
            {
                if (branch is DuanNianRenGu or MingJingGu)
                    Check(branch.SourcePath == "wisdom" && branch.Tags.SequenceEqual([GuZhenRenTags.ZhiDao, ExpansionDaoTags.LianDao]),
                        $"{card.Id} lost its Wisdom/Refinement tags");
                branches.Add(branch.SourcePath);
                heat++;
            }
            Check(Refine.Heat(body) == heat % 3 && Products() == products + heat / 3, $"{card.Id} heated the furnace incorrectly");
            played.Add(card.GetType());
            return card;
        }

        Check(player.RunState == run, "wrong run");
        await Reset();
        Hits(await Play<YueMangGu>(), 1, 14);
        Hits(await Play<YueNiShang>(true), 1, 9);
        Check(body.Block == 10, "upgraded Moon Raiment guard");
        await CreatureCmd.GainBlock(enemy, 16, ValueProp.Unpowered, null);
        Hits(await Play<YueXuanGu>(), 1, 10);
        Check(enemy.Block == 16, "wind moon spent the shield it should pierce");
        await Reset();
        Hits(await Play<YueHenGu>(true), 1, 9);
        Check(Foe<VulnerablePower>() == 2, "moon scar did not apply Vulnerable after the hit");

        await Reset(1);
        var meal = await Put<ManZhanGu>(PileType.Draw);
        var energy = state.Energy;
        await Play<DouShuaiDengGu>();
        Check(state.Energy == energy && meal.Pile == hand && hand.Cards.Count == 2 && hand.Cards.All(c => c.ShouldRetainThisTurn),
            "lamp must retain its draws but not use newly drawn food for energy");
        await Reset(3);
        await Play<LingYaGu>();
        Check(Stacks<HuiChunPower>() == 2 && body.Block == 9, "wood branch: Renewal or guard");
        var spare = await Put<Strike>();
        energy = state.Energy;
        await Play<DouShuaiDengGu>(true);
        Check(state.Energy == energy + 1 && Drawn() == 4 && !spare.ShouldRetainThisTurn &&
            hand.Cards.Count(c => c.ShouldRetainThisTurn) == 3, "supplied lamp energy or selective retention");
        GD.Print("[CombatCheck] RefinePaths: four Moon products, wood, supplied and unsupplied lamp passed");

        await Reset();
        Hits(await Play<DuanNianRenGu>(), 1, 10);
        Check(Stacks<YiPower>() == 1 && Foe<VulnerablePower>() == 0, "Wisdom blade above half HP");
        await CreatureCmd.SetCurrentHp(enemy, enemy.MaxHp / 2);
        Hits(await Play<DuanNianRenGu>(), 1, 15);
        Check(Stacks<YiPower>() == 1 && Foe<VulnerablePower>() == 1, "Wisdom blade did not expose before striking");

        // The blade checks HP before its hit, the bead afterwards. Crossing the threshold grants both.
        await Reset();
        var bead = (Relics.ShaYiNingZhu)ModelDb.Relic<Relics.ShaYiNingZhu>().ToMutable();
        player.AddRelicInternal(bead, silent: true);
        try
        {
            await CreatureCmd.SetCurrentHp(enemy, enemy.MaxHp / 2 + 10);
            Hits(await Play<DuanNianRenGu>(), 1, 10);
            Check(bead.PathTag == GuZhenRenTags.ZhiDao && Stacks<YiPower>() == 2 && Foe<VulnerablePower>() == 0,
                "Wisdom bead did not grant Will on reaching half HP");
            Hits(await Play<DuanNianRenGu>(), 1, 15);
            Check(Stacks<YiPower>() == 2, "Wisdom bead triggered twice in one turn");
        }
        finally { player.RemoveRelicInternal(bead, silent: true); }
        await Reset(1);
        Hits(await Play<LiFengDieGu>(), 2, 5);
        var wind = await Put<FengMo>(PileType.Draw);
        Hits(await Play<LiFengDieGu>(), 3, 5);
        Check(Drawn() == 1 && wind.Pile == hand, "wind branch did not draw the qualifying card");
        await Reset(1);
        await CreatureCmd.GainBlock(enemy, 3, ValueProp.Unpowered, null);
        await Play<KongNangGu>();
        Check(body.Block == 12 && enemy.Block == 0 && Drawn() == 0, "partial theft granted imaginary Block or drew");

        await Reset();
        await Play<ManZhanGu>();
        Check(Stacks<VigorPower>() == 4 && body.Block == 9, "food branch without meals");
        var ledger = (Relics.ShiDaoDiYun)ModelDb.Relic<Relics.ShiDaoDiYun>().ToMutable();
        player.AddRelicInternal(ledger, silent: true);
        try
        {
            ledger.Meals = 5;
            await Play<ManZhanGu>();
            Check(Stacks<VigorPower>() == 18, "4 existing Vigor + 4 base + 2 for all five meals");
        }
        finally { player.RemoveRelicInternal(ledger, silent: true); }

        foreach (var emerged in new[] { false, true })
        {
            await Reset(2);
            if (emerged) await Put<QingTongSheLiGu>(PileType.Exhaust);
            await Play<CaiJianGu>();
            Check(Drawn() == (emerged ? 2 : 1) && hand.Cards.All(c => c.IsUpgraded) && body.Block == 9,
                $"worm branch: earlier exhausted worm={emerged}");
        }
        await Reset(2);
        var lucky = await Put<ChaYunGu>();
        var miss = await Put<ZhuanFuGu>();
        miss.IncreaseBaseChance(-100);
        Hits(await Play(held: miss), 1, 10);
        Check(Drawn() == 0 && lucky.DynamicVars["Chance"].IntValue == 50, "failed roll did not improve the held card");
        var win = await Put<ZhuanFuGu>();
        win.IncreaseBaseChance(100);
        Hits(await Play(held: win), 1, 10);
        Check(Drawn() == 2 && lucky.DynamicVars["Chance"].IntValue == 50, "successful roll did not draw exactly two");
        await Reset();
        Hits(await Play<TieJiGu>(), 2, 5);
        Hits(await Play<LiangYiChiGu>(), 1, 10);
        Check(Stacks<StrengthPower>() == 2 && Stacks<FlexPotionPower>() == 2 && Foe<StrengthPower>() == -2 &&
            Foe<LuDaoStrengthDownPower>() == 2, "rule branch temporary Strength transfer");
        Hits(await Play<TieJiGu>(), 3, 7);
        Check(hand.Cards.Single() is ChiRenToken, "strong third play should make one blade, not one per hit");
        GD.Print("[CombatCheck] RefinePaths: Wisdom blade and bead, wind, theft, food, worms, forced rolls, rule and strength passed");

        await Reset(2);
        await CreatureCmd.GainBlock(body, 2, ValueProp.Unpowered, null);
        await Play<JinLinGu>();
        Check(body.Block == 11 && Drawn() == 1 && Stacks<JinDaoDaoHenPower>() == 1 && Stacks<PlatingPower>() == 1,
            "guarded metal branch: draw, mark or plating");
        Hits(await Play<HuanLinGu>(), 1, 10);
        Check(Stacks<BianHuaDaoDaoHenPower>() == 0 && Stacks<JinDaoDaoHenPower>() == 3 && Stacks<PlatingPower>() == 3,
            "guarded change must convert exactly two marks, preserving direct metal");
        // The theft draw fills the slot vacated by the played card. Its third spark
        // must still forge exactly one product, routed to discard by the game.
        for (var i = hand.Cards.Count; i < CardPile.MaxCardsInHand - 1; i++) await Put<Strike>();
        await Play<KongNangGu>();
        Check(Drawn() == CardPile.MaxCardsInHand && body.Block == 20 &&
            PileType.Discard.GetPile(player).Cards.OfType<YuYiToken>().Count() == 1, "empty theft or overflow robe");
        await Reset();
        Hits(await Play<CengLuanGu>(), 1, 10);
        Check(Stacks<JiTuPower>() == 5 && body.Block == 0, "earth counted its own first fortification");
        Hits(await Play<CengLuanGu>(true), 1, 13);
        Check(Stacks<JiTuPower>() == 10 && body.Block == 8, "fortified earth did not gain upgraded guard");
        await Reset();
        Hits(await Play<BaiGuZhenGu>(), 1, 12);
        Check(Stacks<GuDaoDaoHenPower>() == 1 && Stacks<ThornsPower>() == 2, "bone did not use actual granted Thorns");
        await PowerCmd.Apply<ThornsPower>(context, body, 10, body, null);
        Hits(await Play<BaiGuZhenGu>(), 1, 18);
        Check(Stacks<GuDaoDaoHenPower>() == 1 && Stacks<ThornsPower>() == 12, "bone duplicated its mark or spent Thorns");

        await Reset();
        var moon = await Put<YueMangGu>(PileType.Draw);
        var top = await Put<Strike>(PileType.Draw);
        await Play<LiuCaiGu>();
        Check(top.Pile?.Type == PileType.Draw && moon.Pile == hand && body.Block == 9 && Stacks<ShanYaoPower>() == 1,
            "light branch must fetch the first light attack, not simply draw");
        Hits(await Play(held: moon), 1, 21);
        Check(Stacks<ShanYaoPower>() == 0, "light bonus was not consumed");
        await Reset();
        var backlash = await PowerCmd.Apply<HouHuanSelfDelayPower>(context, body, 2, body, null);
        var countdown = await PowerCmd.Apply<KeHenDelayPower>(context, enemy, 2, body, null);
        var clock = await Play<DongShiGu>();
        Check(clock.Keywords.Contains(CardKeyword.Retain) && body.Block == 9 && backlash?.Amount == 3 && countdown?.Amount == 1,
            "time branch must postpone backlash while advancing enemy timers");
        GD.Print("[CombatCheck] RefinePaths: metal, change, overflow, earth, bone, light and time passed");

        foreach (var wise in new[] { false, true })
        {
            await Reset(2);
            if (wise) await PowerCmd.Apply<ZhiDaoDaoHenPower>(context, body, 1, body, null);
            var first = PileType.Draw.GetPile(player).Cards.First();
            await Play<MingJingGu>();
            Check(body.Block == 9 && Drawn() == (wise ? 2 : 1) && first.Pile == hand && first.ShouldRetainThisTurn &&
                hand.Cards.Count(c => c.ShouldRetainThisTurn) == 1, $"wisdom draw and retain, mark={wise}");
        }
        await Reset();
        await CreatureCmd.SetCurrentHp(body, body.MaxHp - 4);
        Hits(await Play<FeiXueGu>(), 1, 13);
        Check(Stacks<XueDaoDaoHenPower>() == 2 && body.CurrentHp == body.MaxHp - 3, "blood marks must heal on their own first hit");
        await Reset(1);
        Hits(await Play<QueFengGu>(), 1, 10);
        Check(Foe<JianHenPower>() == 3 && Drawn() == 0, "sword drew from its own first mark");
        Hits(await Play<QueFengGu>(), 1, 13);
        Check(Foe<JianHenPower>() == 6 && Drawn() == 1, "marked sword damage, stacking or draw");
        await Reset(1);
        await Play<MingDengGu>();
        Check(SoulPower.Current(body) == 3 && Drawn() == 0, "lamp checked pressure too late");
        await Play<MingDengGu>();
        Check(SoulPower.Current(body) == 6 && Drawn() == 1 && body.Block == 18, "soul lamp with pressure");
        await Reset();
        Hits(await Play<YuShouLingGu>(), 1, 8);
        Check(Stacks<SoulBeastPower>() == 1, "empty army did not rally a beast");
        await SoulBeastPower.Rally(context, body, 4);
        Hits(await Play<YuShouLingGu>(), 1, 16);
        Check(Stacks<SoulBeastPower>() == 5, "full army should count only four without consuming beasts");

        // Only one physical instance of each Immortal Gu. Isolate sword wounds
        // between the single-target technique and the six-hit group finisher.
        await Reset(2);
        spare = await Put<Strike>();
        await Play<BuGuaGuiXianGu>();
        Check(body.Block == 12 && Drawn() == 3 && !spare.ShouldRetainThisTurn && hand.Cards.Count(c => c.ShouldRetainThisTurn) == 2,
            "divination turtle must retain only the two draws");
        await Reset();
        await Play<WanWoXianGu>();
        Check(body.Block == 10 && hand.Cards.OfType<Gu.WoLiXuYing>().Count() == 2, "Myriad Self shadows or guard");
        await Reset();
        Hits(await Play<JianJiaoXianGu>(), 3, 5);
        Check(Foe<JianHenPower>() == 4, "sword dragon must mark after three hits");
        var other = await CreatureCmd.Add<BigDummy>(combat);
        await Reset();
        var fire = await Play<XinHuoDieGu>();
        // Both parents deal the first Burn tick immediately, using the same
        // card source. Require the two separate entries in the correct order.
        foreach (var foe in new[] { enemy, other })
        {
            var amounts = CombatManager.Instance.History.Entries.OfType<DamageReceivedEntry>()
                .Where(e => e.CardSource == fire && e.Receiver == foe).Select(e => e.Result.UnblockedDamage).ToArray();
            Check(amounts is [7, 2] && foe.GetPower<FenShaoPower>()?.Amount == 2,
                $"fire hit, initial burn and stack: [{string.Join(',', amounts)}]");
        }
        await Reset();
        var slaves = await Play<BaiBaShiNuXianGu>();
        Hits(slaves, 1, 10);
        Hits(slaves, 1, 10, other);
        Check(Stacks<SoulBeastPower>() == 2, "condensed enslavement did not rally two beasts");
        await Reset();
        var swarm = await Play<WanJiao>();
        Hits(swarm, 6, 7);
        Hits(swarm, 6, 7, other);
        Check(swarm.Keywords.Contains(CardKeyword.Retain) && combat.Enemies.All(e => e.GetPower<JianHenPower>()?.Amount == 5),
            "Myriad Dragons must mark both targets after all six hits");
        Check(played.Count == 31 && branches.Count == 20 && !branches.Contains("kill") &&
            played.SetEquals(ModelDb.AllCards.OfType<RefinedGu>().Select(c => c.GetType())),
            $"missing product coverage: {played.Count} played, {branches.Count} distinct source paths");
        Check(player.Deck.Cards.Select(c => (c, c.CurrentUpgradeLevel)).SequenceEqual(deck), "temporary products changed the permanent deck");
        GD.Print("[CombatCheck] RefinePaths: 31 paid products, 20 paths, both targets, four Immortals, Myriad Dragons and deck isolation passed");
    }
}
#endif
