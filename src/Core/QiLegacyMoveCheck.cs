#if COMBAT_CHECK
using Godot;
using GZR_KZB.Cards;
using GZR_KZB.Powers;
using GZR_KZB.Recipes;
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
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Models.Powers.Mocks;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.TestSupport;
using MegaCrit.Sts2.Core.ValueProps;

namespace GZR_KZB.Core;

internal static class QiLegacyMoveCheck
{
    private static void Check(bool ok, string reason)
    {
        if (!ok) throw new InvalidOperationException("Qi legacy moves: " + reason);
    }

    private static async Task Formula<TMove, TCore, TAux>(Player player, RunState run)
        where TMove : ExtensionShaZhaoCardBase where TCore : QiCard where TAux : QiCard
    {
        var model = ExtensionRecipeRegistry.ResolveAll().OfType<ExtensionRecipeRelicBase>().Single(r => r.RewardCard is TMove);
        var move = model.RewardCard;
        var core = run.CreateCard<TCore>(player);
        var aux = run.CreateCard<TAux>(player);
        bool Match(params CardModel[] cards) => ExtensionRecipeCraftSystem.CanMatchIngredients(model.Ingredients, [.. cards], 0);
        Check(model.Ingredients.Count == 2 && model.Ingredients[0].Matches(core) && model.Ingredients[1].Matches(aux) &&
            Match(aux, core) && !Match(core) && !Match(aux) && !Match(core, core) && !Match(aux, aux) &&
            !Match(core, ModelDb.Card<QiShearFragment>()) && !Match(core, ModelDb.Card<QiWallFragment>()) &&
            !Match(core, ModelDb.Card<QiJiaGu>()) && !Match(core, move), "materials for " + move.Id);
        Check(!move.IsUpgradable && move.Rarity == CardRarity.Ancient && move.Tags.Contains(ExpansionDaoTags.QiDao) &&
            !move.IsAllowedInBlitz && !move.CanBeGeneratedInCombat && !move.CanBeGeneratedByModifiers &&
            !CardFactory.FilterForCombat([move]).Any() && !MainDaoResonanceSystem.IsStandardDroppableCard(move), "pool leak: " + move.Id);

        var recipe = (ExtensionRecipeRelicBase)model.ToMutable();
        player.AddRelicInternal(recipe, silent: true);
        player.Deck.AddInternal(core, silent: true);
        Check(!ExtensionRecipeCraftSystem.GetCraftableRecipes(player).Contains(recipe), "craft without auxiliary");
        player.Deck.AddInternal(aux, silent: true);
        Check(ExtensionRecipeCraftSystem.GetCraftableRecipes(player).Contains(recipe), "unupgraded Gu not accepted");
        var selector = new TestCardSelector();
        selector.PrepareToSelect(new[] { move });
        selector.PrepareToSelect(new CardModel[] { core });
        selector.PrepareToSelect(new CardModel[] { aux });
        using var choices = CardSelectorStack.SetTestSelector(selector);
        Check(await ExtensionRecipeCraftSystem.TryCraft(player) && recipe.IsCrafted &&
            !player.Deck.Cards.Contains(core) && !player.Deck.Cards.Contains(aux) &&
            player.Deck.Cards.OfType<TMove>().Count() == 1 && !model.CanAssemble(player), "assembly: " + move.Id);
    }

    internal static async Task Run(Player player, CombatState combat, RunState run)
    {
        var ctx = new ThrowingPlayerChoiceContext();
        var body = player.Creature;
        var state = player.PlayerCombatState!;
        int Marks() => body.GetPowerAmount<QiDaoDaoHenPower>();
        async Task Fresh()
        {
            combat = await CombatSmokeCheck.EnterEncounter<MockMonsterEncounter>(run);
            state = player.PlayerCombatState!;
            await CardPileCmd.RemoveFromCombat(state.AllCards.ToArray(), skipVisuals: true);
            await PlayerCmd.GainEnergy(10, player);
            Check(Marks() == 0 && !combat.Enemies.Single().HasPower<BreathlessPower>(), "combat carryover");
        }
        async Task<T> Put<T>() where T : CardModel
        {
            var card = combat.CreateCard<T>(player);
            await CardPileCmd.Add(card, PileType.Hand, skipVisuals: true);
            Check(card.Pile == state.Hand, "card missing: " + card.Id);
            return card;
        }
        async Task Play(CardModel card, int cost, Creature? enemy = null)
        {
            Check(card.CanPlayTargeting(enemy), "unplayable: " + card.Id);
            var (energy, stars) = await card.SpendResources();
            Check(energy == cost, "energy: " + card.Id);
            var paid = new ResourceInfo { EnergySpent = energy, EnergyValue = energy, StarsSpent = stars, StarValue = stars };
            await card.OnPlayWrapper(ctx, enemy, false, paid, skipCardPileVisuals: true).WaitAsync(TimeSpan.FromSeconds(5));
            Check(card.Pile == (card is GuiHaiQiZong ? state.ExhaustPile : state.DiscardPile), "destination: " + card.Id);
        }
        async Task<Creature> Extra(int hp)
        {
            var target = await CreatureCmd.Add<BigDummy>(combat);
            await CreatureCmd.SetCurrentHp(target, hp);
            return target;
        }
        bool Locked(CardModel card) => state.Energy >= 2 && !card.CanPlayTargeting(null) &&
            Enum.GetValues<AutoPlayType>().Where(t => t != AutoPlayType.None).All(t => !card.ShouldPlay(card, t));

        await CardPileCmd.RemoveFromCombat(state.AllCards.ToArray(), skipVisuals: true);
        await PlayerCmd.GainEnergy(10, player);
        var original = combat.Enemies.Single();
        var marked = await Extra(100);
        await CreatureCmd.SetCurrentHp(original, 100);
        await PowerCmd.Apply<ArtifactPower>(ctx, original, 1, original, null);
        var hit = await Put<ShangQiBuJieXiaQi>();
        Check(hit.TargetType == TargetType.AnyEnemy && !hit.CanPlayTargeting(null), "Breathless not targeted");
        await Play(hit, 1, original);
        Check(original.CurrentHp == 90 && !original.HasPower<ArtifactPower>() && !original.HasPower<BreathlessPower>() &&
            marked.CurrentHp == 100, "Artifact, initial hit or wrong target");

        // Both applications hit Block. The 6 left over still protects the first tick.
        await CreatureCmd.GainBlock(marked, 26, ValueProp.Unpowered, null);
        await Play(await Put<ShangQiBuJieXiaQi>(), 1, marked);
        var breath = marked.GetPower<BreathlessPower>();
        Check(breath != null && breath.Applier == body && marked.Block == 16 && marked.CurrentHp == 100, "blocked application");
        await Play(await Put<ShangQiBuJieXiaQi>(), 1, marked);
        Check(marked.GetPower<BreathlessPower>() == breath && breath!.Amount == 1 && marked.Block == 6, "stacked or replaced debuff");
        await breath!.BeforeSideTurnStart(ctx, CombatSide.Player, [body], combat);
        await breath.BeforeSideTurnStart(ctx, CombatSide.Enemy, [original], combat);
        Check(marked.Block == 6 && marked.CurrentHp == 100, "ally or unrelated participant caused a tick");
        await PowerCmd.Apply<StrengthPower>(ctx, body, 5, body, null);
        int beforeTurn = CombatManager.Instance.History.Entries.Count();
        await CombatSmokeCheck.NextPlayerTurn(player, combat);
        var ticks = CombatManager.Instance.History.Entries.Skip(beforeTurn).OfType<DamageReceivedEntry>()
            .Where(e => e.Receiver == marked).ToArray();
        Check(marked.CurrentHp == 96 && original.CurrentHp == 90 && ticks.Length == 1 && ticks[0].Dealer == body &&
            ticks[0].Result.BlockedDamage == 6 && ticks[0].Result.UnblockedDamage == 4, "first tick, attribution or Block");
        await CombatSmokeCheck.NextPlayerTurn(player, combat);
        Check(marked.CurrentHp == 86 && marked.HasPower<BreathlessPower>(), "duration or Strength scaled tick");
        await PowerCmd.Remove(breath);
        await CombatSmokeCheck.NextPlayerTurn(player, combat);
        Check(marked.CurrentHp == 86 && !marked.HasPower<BreathlessPower>(), "cleanse left a timer");
        GD.Print("[CombatCheck] Breathless: Artifact, blocked hit, no stacks, owner, three enemy turns 4/10/0 passed");

        await Fresh();
        var sweep = await Put<GuiHaiQiZong>();
        int health = body.CurrentHp;
        await CreatureCmd.SetCurrentHp(body, 5);
        Check(Locked(sweep), "lethal HP cost allowed");
        await CreatureCmd.SetCurrentHp(body, health);
        await CreatureCmd.GainBlock(body, 7, ValueProp.Unpowered, null);
        var largest = combat.Enemies.Single();
        await CreatureCmd.SetCurrentHp(largest, 65);
        await CreatureCmd.GainBlock(largest, 20, ValueProp.Unpowered, null);
        var rival = await Extra(70);
        var victim = await Extra(12);
        await CreatureCmd.GainBlock(victim, 3, ValueProp.Unpowered, null);
        var minion = await Extra(21);
        await PowerCmd.Apply<MinionPower>(ctx, minion, 1, minion, null);
        var revived = await Extra(2);
        await PowerCmd.Apply<MockPreventDeathPower>(ctx, revived, 90, revived, null);
        sweep.BaseReplayCount = 1;
        await Play(sweep, 2);
        // 10 overkill from a true kill + 4 from a Minion. The 23 prevented by
        // revival neither pays out nor targets the freshly revived 90 HP phase.
        Check(body.CurrentHp == health - 5 && body.Block == 7 && victim.IsDead && minion.IsDead && Marks() == 3 &&
            largest.CurrentHp == 46 && rival.CurrentHp == 45 && revived.CurrentHp == 90 && !QiSea.BurstUsed(player),
            $"sweep: hp={body.CurrentHp}, Block={body.Block}, marks={Marks()}, targets={largest.CurrentHp}/{rival.CurrentHp}/{revived.CurrentHp}");
        Check(Locked(await Put<GuiHaiQiZong>()), "copy reset once-per-combat");
        await CombatSmokeCheck.NextPlayerTurn(player, combat);
        Check(Locked(await Put<GuiHaiQiZong>()) && Marks() == 3, "turn reset cast or Dao Marks");

        await Fresh();
        var untouched = combat.Enemies.Single();
        await CreatureCmd.SetCurrentHp(untouched, 31);
        var receiver = await Extra(40);
        var source = await Extra(2);
        await Play(await Put<GuiHaiQiZong>(), 2);
        Check(source.IsDead && receiver.IsDead && untouched.CurrentHp == 6 && Marks() == 6,
            "second kill must pay once without passing its 8 excess onward");
        GD.Print("[CombatCheck] Return to the Qi Sea: price, Block, replay, Minion, revival, 14 overkill, 2 kills and reset passed");

        await Formula<GuiHaiQiZong, TianQiXianGu, DiQiXianGu>(player, run);
        await Formula<ShangQiBuJieXiaQi, ShangQiXianGu, XiaQiXianGu>(player, run);
        GD.Print("[CombatCheck] Qi legacy: both recipes assembled from separate unupgraded Gu; pool and duplicate gates passed");
    }
}
#endif
