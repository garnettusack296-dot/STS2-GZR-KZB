#if COMBAT_CHECK
using Godot;
using GZR_KZB.Cards;
using GZR_KZB.Powers;
using GZR_KZB.Recipes;
using GZR_KZB.Shazhao;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.RestSite;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Encounters.Mocks;
using MegaCrit.Sts2.Core.Models.Monsters;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.TestSupport;

namespace GZR_KZB.Core;

internal static class RulePathCheck
{
    private static void Check(bool ok, string detail)
    {
        if (!ok) throw new InvalidOperationException("Rule Path: " + detail);
    }

    internal static async Task Run(Player player, CombatState combat, RunState run)
    {
        Check(RuleIntent.CapReady && RuleIntent.SingleReady, "intent hooks not installed");
        var deck = player.Deck.Cards.Select(c => (c.Id, c.CurrentUpgradeLevel)).ToArray();
        var pool = ModelDb.AllCards.OfType<RulePathCard>().ToArray();
        Check(pool.Length == 21 && pool.All(MainDaoResonanceSystem.IsStandardDroppableCard), "regular pool");
        foreach (var model in pool.Cast<CardModel>().Append(ModelDb.Card<GongPingGu>()).Append(ModelDb.Card<DaErHuaXiao>()).Append(ModelDb.Card<YiRuoShengQiang>()).Append(ModelDb.Card<QianJie>()))
        {
            var card = model.ToMutable();
            for (var i = 0; i <= card.MaxUpgradeLevel; i++)
            {
                if (i > 0) { card.UpgradeInternal(silent: true); card.FinalizeUpgradeInternal(); }
                var (title, text) = CombatSmokeCheck.DisplayCard(card, PileType.None);
                Check(!string.IsNullOrWhiteSpace(title) && !text.Contains('{') && !text.Contains("GZR_KZB_") &&
                    card.Portrait is { } portrait && portrait.GetWidth() > 0 &&
                    !card.HoverTips.OfType<HoverTip>().Any(h => h.Description.Contains('{')), $"{model.Id} +{i}: {text}");
                if (card is GuiGu or JuGu)
                {
                    var tips = card.HoverTips.OfType<HoverTip>().ToArray();
                    Check(card is RulePathCard { Rank: 9, MaxUpgradeLevel: 1, Rarity: CardRarity.Common } &&
                        card.EnergyCost.Canonical == 1 && card.Tags.Contains(GuZhenRenTags.LuDao) &&
                        tips.Any(t => t.Id.Contains(ParentMod.Keyword + "PIN_JIE_9.title")) &&
                        tips.Any(t => t.Id.Contains(ParentMod.Keyword + "XIAN_GU.title")), $"rank or tips {card.Id} +{i}");
                    Check(card is GuiGu ? card.DynamicVars.Block.BaseValue == 10 + 3 * i :
                        card.DynamicVars.Damage.BaseValue == 12 + 3 * i, $"upgrade {card.Id} +{i}");
                    Check(ModelDb.Relic<RecipeDaErHuaXiao>().Ingredients[1].Matches(card) == (i == 1),
                        $"Great to Small needs an upgraded auxiliary: {card.Id} +{i}");
                }
            }
        }
        foreach (var power in new PowerModel[] { ModelDb.Power<RuleChainPower>(), ModelDb.Power<RuleFloorPower>(),
                     ModelDb.Power<RuleEchoPower>(), ModelDb.Power<RuleSinglePower>(), ModelDb.Power<RuleLimitPower>(),
                     ModelDb.Power<RuleStrongPower>(), ModelDb.Power<RuleWeakPower>(), ModelDb.Power<UnderdogPower>(),
                     ModelDb.Power<RuleMightPower>(), ModelDb.Power<RuleDiminishPower>(), ModelDb.Power<QianJieSealPower>(),
                     ModelDb.Power<RuleNextHitPower>(), ModelDb.Power<RuleAmplifyPower>(), ModelDb.Power<RuleGatePower>(),
                     ModelDb.Power<RuleLinkPower>() })
            Check(power.Icon?.GetWidth() == 88, "power icon " + power.Id);
        GD.Print("[CombatCheck] Rule Path: 21 regular cards, Vital and three finishers, upgraded panels and 15 icons passed");

        await RuleLimitCheck.Run(player, combat);
        await RuleOffenseCheck.Run(player, await CombatSmokeCheck.EnterEncounter<MockMonsterEncounter>(run));
        await RuleParityCheck.Run(player, await CombatSmokeCheck.EnterEncounter<MockMonsterEncounter>(run));
        await RuleSequenceCheck.Run(player, await CombatSmokeCheck.EnterEncounter<MockMonsterEncounter>(run));
        await UnravelCheck.Run(player, await CombatSmokeCheck.EnterEncounter<MockMonsterEncounter>(run));
        await Hands(player, await CombatSmokeCheck.EnterEncounter<MockMonsterEncounter>(run));
        Check(player.Deck.Cards.Select(c => (c.Id, c.CurrentUpgradeLevel)).SequenceEqual(deck), "combat changed deck");
        await NativeRecipe(player, run);
    }

    private static async Task NativeRecipe(Player player, RunState run)
    {
        var selector = new TestCardSelector();
        using var tests = CardSelectorStack.SetTestSelector(selector);
        var core = run.CreateCard<Gu.Xian>(player);
        await CardPileCmd.Add(core, PileType.Deck, skipVisuals: true);
        var recipe = await RelicCmd.Obtain<Parent.Relics.RecipeWuJinXuanGuangQi>(player);
        selector.PrepareToSelect(new CardModel[] { core });
        Check(await new SmithRestSiteOption(player).OnSelect() && core.IsUpgraded, "smith Limit");

        // Missing binds the workshop's actual ingredient predicates, not our own recipe rules.
        var candidates = Pilgrimage.Missing(player).Where(x => x.Move is Gu.WuJinXuanGuangQi)
            .Select(x => x.Material).Where(c => !c.IsUpgraded).ToArray();
        Check(candidates.Any(c => c is GuiGu) && candidates.Any(c => c is JuGu) &&
            !candidates.Any(c => c is GuiJuGu), "Five Restrictions: both real Gu, not the combined technique");
        var compass = run.CreateCard<GuiGu>(player);
        var square = run.CreateCard<JuGu>(player);
        await CardPileCmd.Add(compass, PileType.Deck, skipVisuals: true);
        await CardPileCmd.Add(square, PileType.Deck, skipVisuals: true);
        Check(compass.Pile == player.Deck && square.Pile == player.Deck &&
            !Pilgrimage.Pool(player).Any(c => c is GuiGu or JuGu), "both immortals must coexist and leave the reward pool");
        var craft = new Parent.RestSite.AssembleShaZhaoRestSiteOption(player);
        Check(craft.IsEnabled, "Five Restrictions unavailable");
        // The game's selector drains the model queue before any index choices.
        selector.PrepareToSelect(new CardModel[] { ModelDb.Card<Gu.WuJinXuanGuangQi>() });
        selector.PrepareToSelect(new CardModel[] { core });
        selector.PrepareToSelect(new CardModel[] { compass });
        await craft.OnSelect(); // The parent can return false even after successful synthesis.
        Check(recipe.IsCrafted && player.Deck.Cards.Count(c => c is Gu.WuJinXuanGuangQi) == 1 &&
            !player.Deck.Cards.Contains(core) && !player.Deck.Cards.Contains(compass) && player.Deck.Cards.Contains(square),
            "Five Restrictions consumed the wrong materials");
        Check(Pilgrimage.Pool(player).Where(c => c is GuiGu or JuGu).ToArray() is [GuiGu],
            "only the consumed immortal should return to the reward pool");
        GD.Print("[CombatCheck] Rule Path: rank-nine Compass and Square, native Five Restrictions crafted with Limit+ and Compass; Square kept");
    }

    private static async Task Hands(Player player, CombatState combat)
    {
        var body = player.Creature;
        var enemy = combat.Enemies.Single();
        var state = player.PlayerCombatState!;
        var ctx = new ThrowingPlayerChoiceContext();
        await CardPileCmd.RemoveFromCombat(state.AllCards.ToArray(), skipVisuals: true);
        state.ResetEnergy();
        Check(!body.HasPower<RuleChainPower>() && !body.HasPower<RuleEchoPower>(), "carried over a previous combat");

        async Task<T> Put<T>(PileType pile = PileType.Hand) where T : CardModel
        {
            var c = combat.CreateCard<T>(player);
            await CardPileCmd.Add(c, pile, skipVisuals: true);
            Check(c.Pile?.Type == pile, "place " + c.Id);
            return c;
        }
        async Task Use(CardModel c, int cost)
        {
            var aim = c.TargetType == TargetType.AnyEnemy ? enemy : null;
            Check(c.Pile == state.Hand && c.CanPlayTargeting(aim), "play " + c.Id);
            var (energy, stars) = await c.SpendResources();
            Check(energy == cost, $"{c.Id}: paid {energy}, expected {cost}");
            var paid = new ResourceInfo { EnergySpent = energy, EnergyValue = energy, StarsSpent = stars, StarValue = stars };
            await c.OnPlayWrapper(ctx, aim, false, paid, skipCardPileVisuals: true).WaitAsync(TimeSpan.FromSeconds(4));
            Check(c.Pile != state.PlayPile, "stalled " + c.Id);
        }

        var start = enemy.CurrentHp;
        await Use(await Put<GongPingGu>(), 1);
        var fist = await Put<StartFlurry>();
        await Use(fist, 1);
        await Use(await Put<StartStraighten>(), 0);
        Check(fist.Pile == state.Hand && start - enemy.CurrentHp == 6, "Set Right did not return the same Flurry");
        await Use(fist, 1);
        Check(state.Energy == 0 && start - enemy.CurrentHp == 16 && body.Block == 11, "Fairness / Flurry / Set Right / Flurry");
        GD.Print("[CombatCheck] Rule Path: 3 Energy, 3x2 then 5x2, 11 Block, original Flurry returned");

        state.ResetEnergy();
        await PowerCmd.Remove<RuleChainPower>(body);
        var add = await Put<JiaFaGu>();
        await Use(add, 0);
        Check(add.Pile == state.ExhaustPile && fist.Pile == state.Hand, "Add did not return the attack");
        await Use(fist, 1);
        Check(start - enemy.CurrentHp == 26, "Add must start a chain without Fairness");
        var measure = await Put<StartSquare>();
        var compass = await Put<GuiGu>();
        var catchable = await Put<JuGu>(PileType.Draw);
        await Put<StartStoneSkin>(PileType.Draw);
        await Use(compass, 1);
        Check(catchable.Pile == state.Hand && state.Hand.Cards.Any(c => c is StartStoneSkin), "starter did not complete Compass");
        await Use(measure, 1);
        Check(start - enemy.CurrentHp == 35, "real Compass did not complete Measure");

        await CardPileCmd.RemoveFromCombat(state.AllCards.ToArray(), skipVisuals: true);
        state.ResetEnergy();
        var circle = await Put<StartCircle>();
        var square = await Put<JuGu>();
        var prize = await Put<GuiGu>(PileType.Draw);
        var block = body.Block;
        await Use(circle, 1);
        await Use(square, 1);
        Check(body.Block == block + 8 && prize.Pile == state.Hand, "Circle and Square pairing");
        var vital = await Put<GongPingGu>();
        var practice = await Put<StartSquare>();
        await Use(await Put<GuiJuGu>(), 1);
        Check(!vital.IsUpgraded && practice.IsUpgraded && body.GetPower<RuleChainPower>()?.Amount == 3, "combined rules upgraded Vital or lost Combo");

        await CardPileCmd.RemoveFromCombat(state.AllCards.ToArray(), skipVisuals: true);
        state.ResetEnergy();
        var big = await Put<JinLongGu>(PileType.Draw);
        await Use(await Put<YiShuGu>(), 1);
        Check(big.Pile == state.Hand && big.EnergyCost.GetResolved() == 1 && enemy.HasPower<RuleSinglePower>(), "One did not change both sides");
        await Use(big, 1);
        Check(big.EnergyCost.GetResolved() == 2, "One discount leaked");
        await Use(await Put<XiaoGu>(), 1);
        Check(enemy.GetPower<RuleLimitPower>()?.Amount == 6, "Small failed");
        var other = await CreatureCmd.Add<BigDummy>(combat);
        var intent = new MultiAttackIntent(30, 4);
        Check(intent.GetTotalDamage([body], enemy) == 8 && intent.GetTotalDamage([body], other) == 120, "limits leaked to another enemy");
        state.ResetEnergy();
        var move = await Put<DaErHuaXiao>();
        await Use(move, 1);
        Check(move.Pile == state.ExhaustPile && intent.GetTotalDamage([body], other) == 8 &&
            enemy.GetPower<RuleLimitPower>()?.Amount == 18 && other.GetPower<RuleLimitPower>()?.Amount == 12, "finisher or stack");
        var hp = other.CurrentHp;
        block = body.Block;
        await DamageCmd.Attack(30).FromMonster(other.Monster!).WithHitCount(4).WithNoAttackerAnim().Execute(ctx);
        Check(block - body.Block == 8 && hp - other.CurrentHp == 12, "actual hit or backlash differs from the finisher preview");
        GD.Print("[CombatCheck] Rule Path: mixed pairs, Add, One discount, Small and Great to Small 30x4 -> 8x1 + 12 recoil passed");

        await CardPileCmd.RemoveFromCombat(state.AllCards.ToArray(), skipVisuals: true);
        state.ResetEnergy();
        var aperture = ModelDb.Relic<Parent.Relics.KongQiao2>().ToMutable();
        player.AddRelicInternal(aperture, silent: true);
        try
        {
            await Use(await Put<GuiGu>(), 1);
            await Use(await Put<JuGu>(), 1);
            await Use(await Put<Gu.YueGuangGu>(), 0);
            await Use(await Put<Gu.YueGuangGu>(), 1);
        }
        finally { player.RemoveRelicInternal(aperture, silent: true); }
    }
}
#endif
