#if COMBAT_CHECK
using Godot;
using GZR_KZB.Cards;
using GZR_KZB.Powers;
using GZR_KZB.Recipes;
using GZR_KZB.Relics;
using GZR_KZB.Shazhao;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Combat.History.Entries;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Encounters.Mocks;
using MegaCrit.Sts2.Core.Models.Monsters;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.TestSupport;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Interactions.RightClick;

namespace GZR_KZB.Core;

internal static class QiMoveCheck
{
    private static void Check(bool ok, string reason)
    {
        if (!ok) throw new InvalidOperationException("Qi moves: " + reason);
    }

    private static CardModel Upgrade(CardModel card)
    {
        card.UpgradeInternal(silent: true);
        card.FinalizeUpgradeInternal();
        return card;
    }

    private static void Recipes(Player player, RunState run)
    {
        var qi = ExpansionDaoTags.QiDao;
        var pool = player.Character.CardPool.AllCards.Where(c => c.Tags.Contains(qi)).ToArray();
        var recipes = ExtensionRecipeRegistry.ResolveAll().OfType<ExtensionRecipeRelicBase>()
            .Where(r => r.RewardCard.Tags.Contains(qi)).ToArray();
        Check(recipes.Length == 8 && recipes.Select(r => r.RewardCard.Id).Distinct().Count() == 8, "recipe registry");
        // The original fragment pair against all finished recipes. New fragments have their own fixture.
        var source = CardCreationOptions.ForRoom(player, RoomType.Monster).WithFilter(c =>
            c is QiWallFragment or QiShearFragment || c is ExtensionShaZhaoCardBase && c.Tags.Contains(qi));
        var drops = CardFactory.CreateForReward(player, 3, source).Select(r => r.Card).ToArray();
        Check(drops.Length == 2 && drops.Any(c => c is QiWallFragment) && drops.Any(c => c is QiShearFragment) &&
            drops.All(c => c.MaxUpgradeLevel == 1 && MainDaoResonanceSystem.IsStandardDroppableCard(c)), "fragment reward split");

        var wildcard = Upgrade(ModelDb.Card<FangWeiGu>().ToMutable());
        var wall = Upgrade(ModelDb.Card<QiWallFragment>().ToMutable());
        var shear = Upgrade(ModelDb.Card<QiShearFragment>().ToMutable());
        void Verify<TMove, TCore, TAux>(bool needsUpgrade) where TMove : ExtensionShaZhaoCardBase
            where TCore : QiCard where TAux : QiCard
        {
            var recipe = recipes.Single(r => r.RewardCard is TMove);
            var move = recipe.RewardCard;
            var core = ModelDb.Card<TCore>();
            var aux = ModelDb.Card<TAux>();
            var parts = recipe.Ingredients;
            bool Match(params CardModel[] cards) => ExtensionRecipeCraftSystem.CanMatchIngredients(parts, [.. cards], 0);
            Check(pool.Contains(move) && !move.IsUpgradable && !move.CanBeGeneratedInCombat && !move.CanBeGeneratedByModifiers &&
                !MainDaoResonanceSystem.IsStandardDroppableCard(move), "ordinary move leak: " + move.Id);
            Check(parts.Count == 2 && parts[0].Matches(core) && Match(core, aux) == !needsUpgrade &&
                Match(Upgrade(aux.ToMutable()), core) && Match(core, wildcard) && !Match(Upgrade(core.ToMutable())) &&
                !Match(core, wall) && !Match(core, shear) && !Match(core, Upgrade(ModelDb.Card<StartQiFist>().ToMutable())) &&
                !Match(core, move) && !Match(core, ModelDb.Card<XiaoJiaZiQiGu>()), "material rules: " + recipe.Id);
            bool ordinary = move is not (XiXi or HuAng);
            Check(recipe.CanAssemble(player) == ordinary, "domain prerequisite: " + recipe.Id);
            if (!ordinary) return;
            var owned = run.CreateCard(move, player);
            player.Deck.AddInternal(owned, silent: true);
            Check(!recipe.CanAssemble(player), "duplicate assembly: " + recipe.Id);
            player.Deck.RemoveInternal(owned, silent: true);
            run.RemoveCard(owned);
        }
        Verify<QiWall, QiJiaGu, YingQiGu>(false);
        Verify<QiShear, FengQiGu, BaoQiGu>(false);
        Verify<YiQiDaQinNa, BaoQiGu, YingQiGu>(true);
        Verify<WuLiangQiHai, DaQiXianGu, QiJiaGu>(true);
        Verify<XiXi, YangMeiTuQiGu, ZhaoQiGu>(true);
        Verify<HuAng, HuaQiXianGu, BaoQiGu>(true);
        GD.Print("[CombatCheck] Qi moves: six formulas, distinct ingredients, duplicate gates and two real fragment rewards passed");
    }

    internal static async Task Run(Player player, CombatState combat, RunState run)
    {
        Recipes(player, run);
        var ctx = new ThrowingPlayerChoiceContext();
        var body = player.Creature;
        var state = player.PlayerCombatState!;
        var enemy = combat.Enemies.Single();
        async Task<T> Put<T>(PileType pile = PileType.Hand) where T : CardModel
        {
            var card = combat.CreateCard<T>(player);
            await CardPileCmd.Add(card, pile, CardPilePosition.Bottom, skipVisuals: true);
            Check(card.Pile?.Type == pile, $"could not place {card.Id} in {pile}");
            return card;
        }
        async Task Play(CardModel card, int cost, Creature? target = null)
        {
            Check(card.Pile == state.Hand && card.CanPlayTargeting(target), $"unplayable {card.Id} at {state.Energy} energy");
            var before = state.Energy;
            var (energy, stars) = await card.SpendResources();
            Check(energy == cost && state.Energy == before - cost, $"{card.Id} paid {energy}, expected {cost}");
            var paid = new ResourceInfo { EnergySpent = energy, EnergyValue = energy, StarsSpent = stars, StarValue = stars };
            await card.OnPlayWrapper(ctx, target, false, paid, skipCardPileVisuals: true).WaitAsync(TimeSpan.FromSeconds(4));
            Check(card is WuLiangQiHai ? card.Pile == null : card.Pile == (card is XiXi or HuAng ? state.ExhaustPile : state.DiscardPile),
                $"{card.Id} went to {card.Pile?.Type}");
        }
        bool Locked(CardModel card) => state.Energy >= 3 && card.Pile == state.Hand && !card.CanPlayTargeting(enemy) &&
            Enum.GetValues<AutoPlayType>().Where(t => t != AutoPlayType.None).All(t => !card.ShouldPlay(card, t));
        async Task Fresh()
        {
            combat = await CombatSmokeCheck.EnterEncounter<MockMonsterEncounter>(run);
            state = player.PlayerCombatState!;
            enemy = combat.Enemies.Single();
            Check(!QiSea.BurstUsed(player) && QiSea.Count(player) == 0 && QiSea.Charges(player) == 0 &&
                !body.HasPower<WuLiangQiHaiPower>() && !body.HasPower<QiDaoDaoHenPower>(), "combat carryover");
        }

        await CardPileCmd.RemoveFromCombat(state.AllCards.ToArray(), skipVisuals: true);
        await PlayerCmd.GainEnergy(20, player);
        await CreatureCmd.SetCurrentHp(enemy, 200);
        await Play(await Put<QiWall>(), 1);
        await Play(await Put<QiShear>(), 1);
        Check(body.Block == 10 && enemy.CurrentHp == 193, "empty sea: 10 Block and 7 damage");
        CardModel[] four = [await Put<StartQiFist>(PileType.Draw), await Put<StartFinish>(PileType.Draw),
            await Put<StartQiGuard>(PileType.Draw), await Put<StartPoint>(PileType.Draw)];
        await QiSea.Swallow(ctx, player, four);
        await Play(await Put<QiWall>(), 1);
        await CreatureCmd.GainBlock(enemy, 9, ValueProp.Unpowered, null);
        var capture = await Put<YiQiDaQinNa>();
        capture.UpdateDynamicVarPreview(CardPreviewMode.Normal, enemy, capture.DynamicVars);
        Check(capture.DynamicVars.Damage.PreviewValue == 28 && capture.DynamicVars["Slam"].PreviewValue == 20, "capture preview");
        await Play(capture, 2, enemy);
        Check(body.Block == 32 && enemy.CurrentHp == 165 && enemy.Block == 9, "four cards: 22 Block or 28 piercing");
        var second = await CreatureCmd.Add<BigDummy>(combat);
        await CreatureCmd.SetCurrentHp(second, 200);
        // Headless combat has no targeting arrow. Supply the second pick to the real resolution path.
        var slam = await Put<YiQiDaQinNa>();
        await slam.Slam(ctx, new CardPlay { Card = slam, Player = player, Target = enemy, ResultPile = PileType.Discard,
            Resources = default, IsAutoPlay = false, PlayIndex = 0, PlayCount = 1 }, second);
        Check(enemy.Block == 0 && enemy.CurrentHp == 154 && second.CurrentHp == 180, "20 to each, first target blocks 9");
        await Play(await Put<QiShear>(), 1);
        Check(enemy.CurrentHp == 141 && second.CurrentHp == 167 && QiSea.Held(player).SequenceEqual(four), "two kinds, not four cards");

        CardModel[] more = [await Put<StartLining>(PileType.Draw), await Put<StartBud>(PileType.Draw), await Put<StartGust>(PileType.Draw)];
        await QiSea.Swallow(ctx, player, more);
        await PowerCmd.Apply<YingQiPower>(ctx, body, 6, body, null);
        await Play(await Put<QiWallFragment>(), 1);
        await Play(await Put<QiShearFragment>(), 1);
        Check(body.Block == 46 && enemy.CurrentHp == 132 && second.CurrentHp == 158 && body.HasPower<YingQiPower>(),
            "fragments must cap at 14/9 and must not spend Hard Qi");
        await Play(await Put<QiWall>(), 1);
        await Play(await Put<QiShear>(), 1);
        Check(body.Block == 80 && !body.HasPower<YingQiPower>() && enemy.CurrentHp == 110 && second.CurrentHp == 136 &&
            QiSea.Count(player) == 7 && !QiSea.CanKeep(player), "full moves: 28 + 6 Block, 22 AoE or consumed sea");
        var ocean = await Put<WuLiangQiHai>();
        ocean.BaseReplayCount = 1;
        await Play(ocean, 2);
        Check(QiSea.Charges(player) == 4 && body.GetPowerAmount<WuLiangQiHaiPower>() == 1 && QiSea.CanKeep(player), "ocean replay");
        await QiSea.ManualVent(ctx, player, enemy, keep: true);
        Check(enemy.CurrentHp == 89 && !QiSea.CanKeep(player) && !QiSea.CanVent(player) &&
            QiSea.Held(player).SequenceEqual([four[0], four[1], .. more]) && four.Skip(2).All(c => c.Pile == state.DiscardPile) &&
            body.Block == 80 && QiSea.Charges(player) == 4, "keep earliest per kind, full 21 damage, no Hu bonuses");
        GD.Print("[CombatCheck] Qi moves: empty, four and seven cards, capture 28/20, fragments vs full moves, replay and keep passed");

        await Fresh();
        await CardPileCmd.RemoveFromCombat(state.AllCards.ToArray(), skipVisuals: true);
        await PlayerCmd.GainEnergy(10, player);
        var xi = await Put<XiXi>();
        var hu = await Put<HuAng>();
        var spare = await Put<StartQiGuard>(PileType.Draw);
        var xiRecipe = await RelicCmd.Obtain<RecipeXiXi>(player);
        var huRecipe = await RelicCmd.Obtain<RecipeHuAng>(player);
        var future = ModelDb.Relic<Parent.Relics.WeiLaiShenRelic>().ToMutable();
        player.AddRelicInternal(future, silent: true);
        await future.AfterObtained();
        var trigger = new ModRightClickTrigger { Source = ModRightClickSource.Relic };
        bool Borrow(RelicModel recipe) => ModRightClickRegistry.TryDispatch(new(player, recipe, trigger));
        Check(Locked(xi) && Locked(hu) && !Borrow(xiRecipe) && !Borrow(huRecipe), "missing domains allowed play or loan");
        var xiLand = await RelicCmd.Obtain<XiDi>(player);
        Check(xiLand.MoveGranted && xi.CanPlayTargeting(enemy) && Locked(hu) && !Borrow(huRecipe) &&
            player.Deck.Cards.OfType<XiXi>().Count() == 1 && !player.Deck.Cards.OfType<HuAng>().Any(), "Xi taught the wrong move");
        var huLand = await RelicCmd.Obtain<HuDi>(player);
        Check(huLand.MoveGranted && hu.CanPlayTargeting(enemy) && player.Deck.Cards.OfType<HuAng>().Count() == 1 &&
            state.AllCards.Count(c => c is XiXi or HuAng) == 2 && !ExtensionRecipeCraftSystem.GetAvailableRecipes(player).Any(),
            "domain award duplicated into combat or enabled duplicate synthesis");
        xiLand.IsMelted = huLand.IsMelted = true;
        Check(Locked(xi) && Locked(hu) && !Borrow(xiRecipe) && !Borrow(huRecipe), "melted domains still active");
        xiLand.IsMelted = huLand.IsMelted = false;
        Check(Borrow(xiRecipe), "owning Xi Xi incorrectly forbids a temporary loan");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions().WaitAsync(TimeSpan.FromSeconds(3));
        var loan = state.Hand.Cards.OfType<XiXi>().Single(c => c != xi);
        Check(loan.DeckVersion == null && !xiRecipe.IsCrafted && player.Deck.Cards.OfType<XiXi>().Count() == 1, "permanent loan");
        player.RemoveRelicInternal(future, silent: true);

        await CardPileCmd.Add(spare, PileType.Discard, skipVisuals: true);
        var older = await Put<StartGust>(PileType.Discard);
        var middle = await Put<StartQiFist>(PileType.Discard);
        var newest = await Put<StartFinish>(PileType.Discard);
        Check(Locked(hu) && !QiSea.BurstUsed(player), "empty burst must not count discard");
        await CreatureCmd.GainBlock(enemy, 11, ValueProp.Unpowered, null);
        await Play(xi, 1, enemy);
        Check(enemy.Block == 3 && QiSea.Held(player).SequenceEqual([newest, middle]) && QiSea.Charges(player) == 1,
            "Xi Xi: remove eight, take two newest and grant one");
        await Play(loan, 1, enemy);
        Check(enemy.Block == 0 && QiSea.Count(player) == 2 && QiSea.Charges(player) == 2, "three Block is not an unarmored target");
        await Play(await Put<XiXi>(), 1, enemy);
        Check(QiSea.Held(player).SequenceEqual([newest, middle, older]) && state.DiscardPile.Cards.Single() == spare &&
            QiSea.Charges(player) == 3 && hu.CanPlayTargeting(enemy), "unarmored Xi Xi or sea-only burst");
        GD.Print("[CombatCheck] Qi domains: permanent award, no duplicate synthesis, melt and loan gates, Xi Xi 11/3/0 Block passed");

        // Selected enemy is not first. Its 3 Block + 9 HP leave 16; the next 2 + 6 leave 8 for the original enemy.
        await CreatureCmd.Add<BigDummy>(combat);
        await CreatureCmd.Add<BigDummy>(combat);
        var order = combat.HittableEnemies.ToArray();
        var start = (Array.IndexOf(order, enemy) + 1) % order.Length;
        var first = order[start];
        var next = order[(start + 1) % order.Length];
        await CreatureCmd.SetCurrentHp(first, 9);
        await CreatureCmd.SetCurrentHp(next, 6);
        await CreatureCmd.GainBlock(first, 3, ValueProp.Unpowered, null);
        await CreatureCmd.GainBlock(next, 2, ValueProp.Unpowered, null);
        await PowerCmd.Apply<QiDaoDaoHenPower>(ctx, body, 3, body, null);
        CardModel[] fuel = [await Put<QiJiaGu>(PileType.Draw), await Put<StartLining>(PileType.Draw),
            await Put<StartQiGuard>(PileType.Draw), await Put<StartQiFist>(PileType.Draw)];
        var history = CombatManager.Instance.History;
        var historyStart = history.Entries.Count();
        var hp = enemy.CurrentHp;
        await Play(hu, 3, first);
        var hits = history.Entries.Skip(historyStart).OfType<DamageReceivedEntry>().Select(e => e.Result).ToArray();
        Check(hits.Select(h => h.Receiver).SequenceEqual([first, next, enemy]) && hits[0].OverkillDamage == 16 &&
            hits[1].OverkillDamage == 8 && first.IsDead && next.IsDead && enemy.CurrentHp == hp - 8,
            "burst order or overkill: " + string.Join(',', hits.Select(h => $"{h.TotalDamage}/{h.OverkillDamage}")));
        Check(QiSea.BurstUsed(player) && QiSea.Count(player) == 0 && state.DrawPile.IsEmpty &&
            state.DiscardPile.Cards.ToHashSet().SetEquals([spare, newest, middle, older, .. fuel]) && body.Block == 4 &&
            body.GetPowerAmount<QiDaoDaoHenPower>() == 1 && QiSea.Charges(player) == 3, "burst entry, return, marks or ordinary vent bonus");
        await Put<StartQiFist>(PileType.Draw);
        Check(Locked(await Put<HuAng>()), "a second copy bypassed the combat limit");
        await CombatSmokeCheck.NextPlayerTurn(player, combat);
        await Put<StartQiFist>(PileType.Draw);
        Check(Locked(await Put<HuAng>()), "turn change reset the combat limit");

        await Fresh();
        var learned = state.AllCards.OfType<HuAng>().Single();
        Check(learned.DeckVersion == player.Deck.Cards.OfType<HuAng>().Single(), "missing learned move in next combat");
        await CardPileCmd.RemoveFromCombat(state.AllCards.Where(c => c != learned).ToArray(), skipVisuals: true);
        if (learned.Pile != state.Hand) await CardPileCmd.Add(learned, PileType.Hand, skipVisuals: true);
        await Put<StartFinish>(PileType.Draw);
        await PowerCmd.Apply<QiDaoDaoHenPower>(ctx, body, 1, body, null);
        hp = enemy.CurrentHp;
        await Play(learned, 3, enemy);
        Check(enemy.CurrentHp == hp - 4 && body.GetPowerAmount<QiDaoDaoHenPower>() == 0, "fresh burst or one-mark floor");
        GD.Print("[CombatCheck] Hu Ang: 3 + 4 cards, 28 -> 16 -> 8 actual overkill, once per combat and mark floor passed");

        // A granted move blocks synthesis even with both materials. Removing it reopens only that formula.
        var core = run.CreateCard<YangMeiTuQiGu>(player);
        var aux = Upgrade(run.CreateCard<ZhaoQiGu>(player));
        player.Deck.AddInternal(core, silent: true);
        player.Deck.AddInternal(aux, silent: true);
        Check(!ExtensionRecipeCraftSystem.GetCraftableRecipes(player).Any(), "materials bypassed ownership");
        await CardPileCmd.RemoveFromDeck(player.Deck.Cards.OfType<XiXi>().Single(), showPreview: false);
        xiLand.IsMelted = true;
        Check(!ExtensionRecipeCraftSystem.GetAvailableRecipes(player).Any(), "melted Xi enabled recovery");
        xiLand.IsMelted = false;
        Check(ExtensionRecipeCraftSystem.GetCraftableRecipes(player).Single() == xiRecipe, "lost move not recoverable");
        var selector = new TestCardSelector();
        selector.PrepareToSelect(new[] { xiRecipe.RewardCard });
        selector.PrepareToSelect(new CardModel[] { core });
        selector.PrepareToSelect(new[] { aux });
        using var choices = CardSelectorStack.SetTestSelector(selector);
        Check(await ExtensionRecipeCraftSystem.TryCraft(player) && xiRecipe.IsCrafted && !huRecipe.IsCrafted &&
            !player.Deck.Cards.Contains(core) && !player.Deck.Cards.Contains(aux) && player.GetRelic<XiDi>() == xiLand &&
            player.Deck.Cards.OfType<XiXi>().Count() == 1, "recovery must consume only the two cards and formula");
        GD.Print("[CombatCheck] Qi moves: lost Xi Xi reassembled once, domain retained");
    }
}
#endif
