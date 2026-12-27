#if COMBAT_CHECK
using Godot;
using GZR_KZB.Cards;
using GZR_KZB.Powers;
using GZR_KZB.Recipes;
using GZR_KZB.Relics;
using GZR_KZB.Shazhao;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.TestSupport;
using Strike = MegaCrit.Sts2.Core.Models.Cards.StrikeIronclad;

namespace GZR_KZB.Core;

internal static class HumanRouteCheck
{
    private static void Check(bool ok, string reason)
    {
        if (!ok) throw new InvalidOperationException("Human route: " + reason);
    }

    internal static async Task Run(Player player, CombatState combat, RunState run)
    {
        var path = ExpansionDaoTags.RenDao;
        var legacy = new GzrKzbSettings { ResonancePath = "gu" };
        Check(legacy.ResonancePath == "human" && ModSettingsPage.ResolvePath(legacy.ResonancePath) == path &&
            ModSettingsPage.ResolvePath("gu") == GuZhenRenTags.GuChongDao, "legacy setting or internal material key");
        for (uint seed = 0; seed < 32; seed++)
        {
            var draft = BenMingGuBridge.Draft(new Rng(seed,"human"), path);
            Check(draft.Count == 3 && draft.OfType<XiWangGu>().Count() == 1 && draft.DistinctBy(c => c.Id).Count() == 3,
                "Hope missing in draft " + seed);
        }
        var cards = player.Character.CardPool.AllCards.ToArray();
        var regular = MainDaoResonanceSystem.GetCandidates(player, cards, [path], []);
        Check(regular.DistinctBy(c => c.Id).Count() == 9 && regular.All(c => c is HumanCard) &&
            cards.OfType<WormPathCard>().Count() == 5 && cards.OfType<WormPathCard>().All(c =>
                c.Tags.SequenceEqual([GuZhenRenTags.GuChongDao]) && MainDaoResonanceSystem.IsStandardDroppableCard(c)),
            "ordinary and legacy pools: " + string.Join(',',regular.Select(c => c.Id.Entry)));
        Check(ModelDb.Relic<LianGuDing>().PathTag == path &&
            MainDaoResonanceSystem.WithHeirlooms(_ => true,[path])(ModelDb.Relic<LianGuDing>()), "cauldron affinity");
        var hope = run.CreateCard<XiWangGu>(player);
        player.Deck.AddInternal(hope,silent:true);
        Check(hope.Tags.SequenceEqual([path]) && OpeningDecks.For(hope)!.Count(c => c.Tags.Contains(path)) == 7,
            "opening composition");
        if (ModSettingsPage.PreferredTag() == null)
            Check(MainDaoResonanceSystem.GetPlayerMainDaoTags(player)?.SetEquals([path]) == true, "following Hope");
        var recipes = ExtensionRecipeRegistry.ResolveAll().OfType<ExtensionRecipeRelicBase>()
            .Where(r => r.RewardCard.Tags.Contains(path)).ToArray();
        Check(recipes.Length == 4, "recipe count");
        static CardModel Plus(CardModel source)
        {
            var card = source.ToMutable();
            card.UpgradeInternal(silent:true);
            card.FinalizeUpgradeInternal();
            return card;
        }
        foreach (var recipe in recipes)
        {
            var mats = recipe.Ingredients;
            var cores = cards.Where(mats[0].Matches).ToArray();
            Check(cores.Length == 2 && cores.All(c => c is HumanCard) &&
                ExtensionRecipeCraftSystem.CanMatchIngredients(mats, [cores[0],Plus(cores[1])],0) &&
                !ExtensionRecipeCraftSystem.CanMatchIngredients(mats, [Plus(cores[0])],0) &&
                !mats[1].Matches(Plus(ModelDb.Card<StartRelic>())) && !mats[1].Matches(Plus(ModelDb.Card<XiWangGu>())) &&
                mats[1].Matches(Plus(ModelDb.Card<BaiYuGu>())) == (recipe is RecipeTianGuangLunZhuan), recipe.Id.Entry);
        }
        GD.Print("[CombatCheck] Human: legacy choice -> Hope, 32 drafts, 9 regular, 5 miscellaneous, 4 formulas passed");

        var ctx = new ThrowingPlayerChoiceContext();
        var state = player.PlayerCombatState!;
        var body = player.Creature;
        var original = player.Deck.Cards.Select(c => (c, c.CurrentUpgradeLevel)).ToArray();
        async Task<T> Put<T>(PileType pile = PileType.Hand) where T : CardModel
        {
            var card = combat.CreateCard<T>(player);
            await CardPileCmd.Add(card, pile, skipVisuals:true);
            return card;
        }
        async Task Play<T>(int expected) where T : CardModel
        {
            var card = await Put<T>();
            Check(card.CanPlayTargeting(null), "unplayable " + card.Id);
            var (energy,stars) = await card.SpendResources();
            var paid = new ResourceInfo {EnergySpent=energy,EnergyValue=energy,StarsSpent=stars,StarValue=stars};
            await card.OnPlayWrapper(ctx,null,false,paid,true).WaitAsync(TimeSpan.FromSeconds(4));
            Check(card.Pile == state.ExhaustPile && energy == expected, $"{card.Id} cost={energy}, pile={card.Pile?.Type}");
        }
        await CardPileCmd.RemoveFromCombat(state.AllCards.ToArray(),skipVisuals:true);
        var offPath = await Put<DaoGuangGu>();
        var heldHope = await Put<XiWangGu>();
        await Play<QingTongSheLiGu>(0);
        Check(body.Block == 7 && offPath.IsUpgraded && !heldHope.IsUpgraded, "Copper must skip Vital");
        var filler = await Put<Strike>(PileType.Draw);
        await Play<ChiTieSheLiGu>(0);
        Check(filler.Pile == state.Hand && !filler.IsUpgraded && body.GetPowerAmount<VigorPower>() == 8,
            "Red Iron fallback or Vigor");
        var selector = new TestCardSelector();
        using var scope = CardSelectorStack.SetTestSelector(selector);
        for (var i=0;i<6;i++) await Put<Strike>(PileType.Draw);
        selector.PrepareToSelect(new[] {1});
        await Play<BaiYinSheLiGu>(1);
        Check(state.Hand.Cards.Count == 6 && state.Hand.Cards.OfType<Strike>().Count(c => c.IsUpgraded) == 1 &&
            !heldHope.IsUpgraded, "Silver draw or manual training");
        selector.PrepareToSelect(new[] {0});
        await Play<HuangJinSheLiGu>(1);
        Check(body.GetPowerAmount<StrengthPower>() == 2 && state.Hand.Cards.OfType<Strike>().Count(c => c.IsUpgraded) == 2,
            "Gold Strength or training");
        await Play<ZiJingSheLiGu>(1);
        Check(state.Hand.Cards.Count == 9 && state.Hand.Cards.Where(c => c != heldHope).All(c => c.IsUpgraded) &&
            !heldHope.IsUpgraded && state.Energy == 0 && player.Deck.Cards.Select(c => (c,c.CurrentUpgradeLevel)).SequenceEqual(original),
            "Crystal did not train the hand or altered permanent upgrades");
        GD.Print("[CombatCheck] Human: Copper 7, Iron 8 with fallback, Silver 3, Gold 2, Crystal 3; no permanent or Vital upgrades");

        var core = run.CreateCard<DaXiaGu>(player);
        var aux = run.CreateCard<ChiTieSheLiGu>(player);
        aux.UpgradeInternal(silent:true); aux.FinalizeUpgradeInternal();
        player.Deck.AddInternal(core,silent:true);
        player.Deck.AddInternal(aux,silent:true);
        if (ModSettingsPage.PreferredTag() == null && ModSettingsPage.EnableMainDaoRecipePriority)
        {
            var offers = recipes.Cast<RelicModel>().ToList();
            MainDaoResonanceSystem.GetUnownedRecipesPostfix(player,ref offers);
            Check(offers is [RecipeRenZhongHaoJie], "craftable Heroes should outrank a core without an auxiliary");
        }
        var formula = await RelicCmd.Obtain<RecipeRenZhongHaoJie>(player);
        for (var i=0;i<3;i++) selector.PrepareToSelect(new[]{0});
        Check(await ExtensionRecipeCraftSystem.TryCraft(player) && formula.IsCrafted &&
            player.Deck.Cards.OfType<RenZhongHaoJie>().Count() == 1 && player.Deck.Cards.Contains(hope) &&
            !player.Deck.Cards.Contains(core) && !player.Deck.Cards.Contains(aux), "craft and material removal");
        GD.Print("[CombatCheck] Human: prioritized and crafted Heroes with Hero Gu + upgraded Iron; Hope intact");
    }
}
#endif
