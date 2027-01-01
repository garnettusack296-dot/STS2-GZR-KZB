#if COMBAT_CHECK
using Godot;
using GZR_KZB.Cards;
using GZR_KZB.Shazhao;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Combat.History.Entries;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.TestSupport;
using Base = MegaCrit.Sts2.Core.Models.Cards;

namespace GZR_KZB.Core;

// Opt-in, no-save comparison against the installed game's cards. Same owner, rank 1,
// no free plays, no external powers, no end-turn effects. Never count a draw as damage.
internal static class BalanceSmokeCheck
{
    private readonly record struct Result(int Damage, int Block, int Draw, int EnergyLeft);

    private static void Require(bool ok, string label)
    {
        if (!ok) throw new InvalidOperationException(label);
    }

    private static void Compare(Result original, Result extension, string label)
    {
        Require(extension.Damage > original.Damage && extension.Block >= original.Block &&
            extension.Draw >= original.Draw && extension.EnergyLeft == original.EnergyLeft,
            $"{label}: {extension} did not beat {original}");
    }

    private static void CheckGrowth()
    {
        var vitals = ModelDb.AllCards.Where(c => c is PathVitalGu or GuangYinGu).ToArray();
        Require(vitals.Length == (ParentMod.Id == "GuZhenRen" ? 16 : 15) && vitals.Count(c => c is ShengLianGu) == 1 &&
            vitals.Count(c => c is XiaoJiaZiQiGu) == 1, $"Expansion vital count or missing Refinement/Qi Vital Gu: {vitals.Length}");
        foreach (var model in vitals)
        {
            var card = (Gu.AbstractBenMingGuCard)model.ToMutable();
            for (int rank = 1; rank <= 9; rank++)
            {
                if (rank > 1)
                {
                    var before = card.DynamicVars.ToDictionary(v => v.Key, v => v.Value.BaseValue);
                    card.UpgradeInternal(silent: true);
                    card.FinalizeUpgradeInternal();
                    foreach (var (key, amount) in before)
                        Require(card.DynamicVars[key].BaseValue >= amount, $"{card.Id} rank {rank}: {key} decreased");
                }
                Require(card.Rank == rank && card.Keywords.Contains(CardKeyword.Innate) == (rank >= 8) &&
                    !card.GetDescriptionForPile(PileType.None).Contains('{'), $"{card.Id} rank {rank}");
            }
        }
        GD.Print($"[CombatCheck] {vitals.Length} vitals x 9 ranks: non-decreasing, Innate at 8");
    }

    internal static async Task Run(Player player, CombatState combat)
    {
        CheckGrowth();
        var context = new ThrowingPlayerChoiceContext();
        var owner = player.Creature;
        var target = combat.Enemies.Single();
        var state = player.PlayerCombatState!;
        static CardModel C<T>() where T : CardModel => ModelDb.Card<T>();
        static int DrawCount() => CombatManager.Instance.History.Entries.OfType<CardDrawnEntry>().Count();

        async Task Play(CardModel card)
        {
            var enemy = card.TargetType == TargetType.AnyEnemy ? target : null;
            Require(card.CanPlayTargeting(enemy), $"Cannot play {card.Id} with {state.Energy} energy");
            var (energy, stars) = await card.SpendResources();
            var paid = new ResourceInfo { EnergySpent = energy, EnergyValue = energy, StarsSpent = stars, StarValue = stars };
            await card.OnPlayWrapper(context, enemy, false, paid, skipCardPileVisuals: true).WaitAsync(TimeSpan.FromSeconds(3));
            Require(state.PlayPile.IsEmpty, $"Stalled {card.Id}");
        }

        async Task<Result> PlayHand(IEnumerable<CardModel> hand, IEnumerable<CardModel> draw,
            IEnumerable<CardModel> line, bool upgrade)
        {
            await CardPileCmd.RemoveFromCombat(state.AllCards.ToArray(), skipVisuals: true);
            foreach (var creature in new[] { owner, target })
            {
                foreach (var power in creature.Powers.ToArray())
                    if (creature.Powers.Contains(power)) await PowerCmd.Remove(power);
                if (creature.Block > 0) await CreatureCmd.LoseBlock(context, creature, creature.Block, null);
            }
            state.ResetEnergy();
            Require(state.Energy == 3, "Expected 3 starting energy");

            if (target.CurrentHp < target.MaxHp) await CreatureCmd.SetCurrentHp(target, target.MaxHp);
            var hp = target.CurrentHp;
            foreach (var model in hand)
            {
                var card = combat.CreateCard(model, player);
                if (upgrade)
                {
                    card.UpgradeInternal(silent: true);
                    card.FinalizeUpgradeInternal();
                }
                await CardPileCmd.Add(card, PileType.Hand, skipVisuals: true);
            }
            foreach (var model in draw)
                await CardPileCmd.Add(combat.CreateCard(model, player), PileType.Draw, skipVisuals: true);
            Require(state.Hand.Cards.Count == 5 && state.DrawPile.Cards.Count == 5, "Expected five out of ten cards");

            // A card returned to the draw pile (Rewind) is not a negative draw.
            int before = DrawCount();
            foreach (var model in line)
                await Play(state.Hand.Cards.First(c => c.Id == model.Id));
            return new Result(hp - target.CurrentHp, owner.Block, DrawCount() - before, state.Energy);
        }

        async Task<Result> Turn(string label, bool upgrade, params CardModel[] line)
        {
            // Tokens must actually be generated. Other slots contain neutral attacks, not combo pieces.
            var fillers = Enumerable.Repeat(C<Base.StrikeIronclad>(), 5);
            var hand = line.Where(m => m is not (SuiYingToken or ShunXiToken)).Concat(fillers).Take(5);
            var result = await PlayHand(hand, fillers, line, upgrade);
            GD.Print($"[CombatCheck] {label}{(upgrade ? "+" : "")}: {result}");
            return result;
        }

        // Compare deck consistency, not just a perfect draw. Every 5-card hand from 4 strikes,
        // 3 defends and 3 different commons. Identical basics share one run, weighted by n choose k.
        async Task<Result> Openings(string label, CardModel strike, CardModel defend, params CardModel[] commons)
        {
            int[] waysToDrawStrikes = [1, 4, 6, 4, 1], waysToDrawDefends = [1, 3, 3, 1];
            int hands = 0, damage = 0, block = 0, drawn = 0;
            for (int mask = 0; mask < 8; mask++)
            {
                var picked = commons.Where((_, i) => (mask & (1 << i)) != 0).ToArray();
                for (int s = 0; s <= 4; s++)
                {
                    int d = 5 - s - picked.Length;
                    if (d is < 0 or > 3) continue;
                    int weight = waysToDrawStrikes[s] * waysToDrawDefends[d];
                    // Same policy: play the commons in order, then one defend if possible, then attacks.
                    // Don't play bonus draws; count those cards separately.
                    CardModel[] hand = [..picked, ..Enumerable.Repeat(defend, Math.Min(1, d)),
                        ..Enumerable.Repeat(strike, s), ..Enumerable.Repeat(defend, Math.Max(0, d - 1))];
                    CardModel[] draw = [..commons.Except(picked), ..Enumerable.Repeat(strike, 4 - s), ..Enumerable.Repeat(defend, 3 - d)];
                    var result = await PlayHand(hand, draw, hand.Take(3), false);
                    Require(result.EnergyLeft == 0, label + " did not spend three energy");
                    hands += weight;
                    damage += weight * result.Damage;
                    block += weight * result.Block;
                    drawn += weight * result.Draw;
                }
            }
            Require(hands == 252, label + " missing hands");
            GD.Print($"[CombatCheck] {label} {hands} openings: damage {damage}, block {block}, draws {drawn}");
            return new Result(damage, block, drawn, 0);
        }

        foreach (var plus in new[] { false, true })
        {
            var iron = await Turn("Ironclad", plus, C<Base.TwinStrike>(), C<Base.IronWave>(), C<Base.ShrugItOff>());
            var metal = await Turn("Metal", plus, C<JinZhenGu>(), C<TieShouGu>(), C<YanChiGu>());
            var defect = await Turn("Defect", plus, C<Base.MomentumStrike>(), C<Base.SweepingBeam>(), C<Base.Leap>());
            var wind = await Turn("Wind", plus, C<XuanFengGu>(), C<LongJuanGu>(), C<FengHuaGu>());
            var burst = await Turn("Ironclad burst", plus, C<Base.SetupStrike>(), C<Base.TwinStrike>(), C<Base.SwordBoomerang>());
            var mixed = await Turn("Mixed burst", plus, C<SuoHouGu>(), C<JiuNangHuaGu>(), C<JinZhenGu>());
            Compare(iron, metal, "Metal");
            Compare(defect, wind, "Wind");
            Compare(burst, mixed, "Mixed burst");
            var dragon = await Turn("Golden Dragon", plus, C<JinGangGu>(), C<JinLongGu>());
            var hill = await Turn("Giant Hill", plus, C<ShaKengGu>(), C<ShanQiuJuKuiGu>(), C<PanShiGu>());
            Require(dragon.Damage == (plus ? 45 : 35) && dragon.Block >= 8, "Dragon: fortified charge");
            Require(hill.Damage == (plus ? 34 : 28) && hill.Draw == 1, "Hill: two hits and draw");
            var year = await Turn("Year", plus, C<NianGu>(), C<SuiYingToken>(), C<SuiYingToken>());
            Require(year.Damage == (plus ? 22 : 16) && state.Hand.Cards.All(c => c is not SuiYingToken), "First Year Gu");
            var alone = await Turn("Prime alone", plus, C<NianFuLiQiang>());
            Require(alone.Damage == (plus ? 18 : 14) && owner.GetPower<StrengthPower>() == null, "Prime without shadows");
            var prime = await Turn("Prime with two shadows", plus, C<NianGu>(), C<NianFuLiQiang>());
            Require(prime.Damage == (plus ? 50 : 38) && owner.GetPower<StrengthPower>()?.Amount == (plus ? 6 : 4) &&
                state.ExhaustPile.Cards.OfType<SuiYingToken>().Count() == 2, "Prime must consume both shadows");
            var goldenRain = await Turn("Golden Rain", plus, C<JinGangGu>(), C<JinDingNiuMao>());
            Require(goldenRain.Damage == (plus ? 35 : 30), "Golden Rain: five hits");
            var champions = await Turn("Wind Champions", plus, C<GangRouFengKui>());
            Require(champions.Damage == (plus ? 33 : 27) && champions.Draw == 3, "Wind Champions: three draws and three hits");
            var form = await Turn("Year Beast form", plus, C<ShangGuNianShouBian>(), C<SuiYingToken>());
            Require(form.Damage == 8 && form.Block == (plus ? 7 : 5), "Year Beast form: immediate shadow");
        }
        var ironDeck = await Openings("Ironclad", C<Base.StrikeIronclad>(), C<Base.DefendIronclad>(),
            C<Base.TwinStrike>(), C<Base.IronWave>(), C<Base.ShrugItOff>());
        var metalDeck = await Openings("Metal", C<Gu.YueGuangGu>(), C<Gu.YuPiGu>(), C<JinZhenGu>(), C<TieShouGu>(), C<YanChiGu>());
        Compare(ironDeck, metalDeck, "Average opening");
        var burstDeck = await Openings("Ironclad burst", C<Base.StrikeIronclad>(), C<Base.DefendIronclad>(),
            C<Base.SetupStrike>(), C<Base.TwinStrike>(), C<Base.SwordBoomerang>());
        var mixedDeck = await Openings("Mixed burst", C<Gu.YueGuangGu>(), C<Gu.YuPiGu>(), C<SuoHouGu>(), C<JiuNangHuaGu>(), C<JinZhenGu>());
        Compare(burstDeck, mixedDeck, "Average burst opening");

        var will = await Turn("Will", false, C<ShaXinGu>(), C<AnShaGu>());
        Require(will is { Damage: 18, Block: 9, EnergyLeft: 1 }, "Will follow-up");
        var flurry = await Turn("Will flurry", false, C<ShaXinGu>(), C<ShaNianGu>(), C<BaiShaGu>());
        Require(flurry is { Damage: 35, Block: 9, Draw: 1, EnergyLeft: 0 }, "Two Will should add two hits");
        var sheath = await Turn("Hidden Edge", false, C<CangFengGu>());
        var sword = await Turn("Hidden Edge + Sword", false, C<ShangGuJianJiaoBian>(), C<CangFengGu>());
        Require(sheath is { Block: 11, Draw: 0 } && sword is { Block: 11, Draw: 1 }, "Hidden Edge needs Sword marks");
        var bone = await Turn("Bone", false, C<GuRouTuanYuanGu>(), C<GuYiGu>(), C<SongGuGu>());
        Require(bone is { Block: 22, Draw: 2 }, "Bone defense");
        var light = await Turn("Light", false, C<GuangYuanGu>(), C<GuangHongGu>(), C<BaoYueGuangWangGu>(), C<Gu.YueGuangGu>());
        // Rainbow Light no longer spends Shine. Moon King hits for 28, Moonlight for 7.
        Require(light is { Damage: 35, Block: 10, Draw: 4 }, "Light discount, mobility, Shine and Refraction after Moon King");
        var blades = await Turn("Light blades", false, C<StartBeam>(), C<StartPrism>(), C<DaoGuangGu>());
        Require(blades is { Damage: 25, Block: 10, Draw: 1, EnergyLeft: 0 }, "Beam, Prism and twin blades");
        var bare = await Turn("Wood before planting", false, C<CaoMuJieBingGu>(), C<QingTengGu>());
        var wood = await Turn("Wood after planting", false, C<QingTengGu>(), C<CaoMuJieBingGu>());
        Require(bare.Damage == 26 && wood.Damage == 34, "Count the discarded Vine once, never a Vine still in hand");
        var food = await Turn("Food", false, C<QiXiangJiuChong>(), C<JiuNangHuaGu>(), C<ChiKui>(), C<FanDaiCaoGu>());
        Require(food is { Damage: 22, Block: 9, Draw: 2, EnergyLeft: 1 }, "Food supplies and stacked vigor");
        var theft = await Turn("Theft", false, C<JianMianBuXiangShi>(), C<QieXiGu>(), C<WuXiangShou>());
        Require(theft is { Damage: 24, EnergyLeft: 1 } && state.Hand.Cards.OfType<StolenMove>().Count() == 2,
            "Theft refund, two double hits against Vulnerable and two independent steals");
        var luck = await Turn("Luck", false, C<HongYunGu>(), C<LianYunGu>(), C<DuanYunGu>());
        Require(luck is { Damage: 29, Draw: 1, EnergyLeft: 0 }, "Luck opener");
        var rule = await Turn("Rule", false, C<GongPingGu>(), C<GuiGu>(), C<JuGu>());
        Require(rule is { Damage: 12, Block: 21, Draw: 2 }, "Paired rules");
        var refine = await Turn("Refinement", false, C<XiWangGu>(), C<BaiYuGu>(), C<JinCanGu>(), C<FengGu>());
        Require(refine is { Damage: 36, Block: 18, Draw: 1 }, "Hope passes the torch and still fuels old Gu");
        var human = await Turn("Human", false, C<XiWangGu>(), C<DaXiaGu>(), C<StartHatch>(), C<StartCocoon>());
        Require(human is { Damage: 22, Block: 11, Draw: 1, EnergyLeft: 0 }, "Hope upgrades Hero, then Hatch");
        var change = await Turn("Transformation", false, C<JiaoJingGu>(), C<JiaoJiaoGu>(), C<JiaoZhuaGu>(), C<LingJiaGu>());
        Require(change is { Damage: 33, Block: 15, Draw: 3 }, "Transformation marks and refund");
        var start = await Turn("Time without delays", false, C<GuangYinGu>(), C<ShunXiToken>(), C<Gu.YueGuangGu>(), C<Gu.YueGuangGu>());
        Require(start is { Block: 5, Damage: 12, EnergyLeft: 0 }, "Instant must work without a countdown");
        var time = await Turn("Time", false, C<GuangYinGu>(), C<KeGu>(), C<ShunXiToken>(), C<RiGu>());
        Require(time is { Block: 5, Damage: 41 }, "Time Mark damage and trigger");
        var beast = await Turn("Year Beast", false, C<NianShouLinGu>(), C<NianShouTongGu>(), C<SuiYingToken>(), C<KeGu>());
        Require(beast is { Damage: 27, Block: 7, Draw: 2 }, "Year Beast extra draw");

        var selector = new TestCardSelector();
        selector.PrepareToSelect(new int[] { 0 });
        using (CardSelectorStack.SetTestSelector(selector))
        {
            var rewind = await Turn("Rewind", true, C<Gu.YueGuangGu>(), C<HuiSuGu>());
            Require(rewind.Draw == 0, "Rewind should return a card, not draw it");
        }
        var recovered = state.DrawPile.Cards.Single(c => c is Gu.YueGuangGu);
        recovered.EnergyCost.EndOfTurnCleanup();
        await CardPileCmd.Draw(context, 1, player);
        Require(recovered.Pile == state.Hand && recovered.EnergyCost.GetResolved() == 0, "Rewind discount expired too early");
        await Play(recovered);
        Require(recovered.EnergyCost.GetResolved() == 1, "Rewind discount lasted more than one play");
    }
}
#endif
