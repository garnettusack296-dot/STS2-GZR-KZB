#if COMBAT_CHECK
using Godot;
using GZR_KZB.Cards;
using GZR_KZB.Recipes;
using HarmonyLib;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.RestSite;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Encounters.Mocks;
using MegaCrit.Sts2.Core.Nodes.RestSite;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.TestSupport;
using STS2RitsuLib.Interactions.RightClick;

namespace GZR_KZB.Core;

internal static class FutureCampCheck
{
    private static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException("Future/Camp: " + message);
    }

    private static T Add<T>(Player player) where T : RelicModel
    {
        var relic = (T)ModelDb.Relic<T>().ToMutable();
        player.AddRelicInternal(relic, silent: true);
        return relic;
    }

    internal static async Task Run(Player player, CombatState combat, RunState run)
    {
        var recipe = Add<RecipeDuRiRuNian>(player);
        var native = Add<Parent.Relics.RecipeGuangYinFeiRen>(player);
        var self = Add<Parent.Relics.RecipeWeiLaiShen>(player);
        var other = Add<RecipeHunYa>(player);
        var plain = Add<Relics.ShouPiGu>(player);
        var trigger = new ModRightClickTrigger { Source = ModRightClickSource.Relic };
        bool Click(RelicModel relic) => ModRightClickRegistry.TryDispatch(new(player, relic, trigger));
        Check(!Click(recipe), "borrow without Future Self");
        var future = Add<Parent.Relics.WeiLaiShenRelic>(player);
        await future.AfterObtained();
        other.IsCrafted = true;
        Check(!Click(other) && !Click(self) && !Click(plain), "crafted, Future Self or ordinary relic accepted");
        other.IsCrafted = false;

        async Task Dispatch(RelicModel relic)
        {
            Check(Click(relic), "right-click not dispatched: " + relic.Id);
            await RunManager.Instance.ActionExecutor.FinishedExecutingActions().WaitAsync(TimeSpan.FromSeconds(3));
        }

        for (var battle = 1; battle <= 3; battle++)
        {
            if (battle > 1) combat = await CombatSmokeCheck.EnterEncounter<MockMonsterEncounter>(run);
            var deck = player.Deck.Cards.ToArray();
            var hand = player.PlayerCombatState!.Hand.Cards;
            var count = hand.Count;
            RelicModel first = battle switch { 1 => recipe, 2 => native, _ => other };
            CardModel expected = battle switch { 1 => recipe.RewardCard, 2 => ModelDb.Card<Gu.GuangYinFeiRen>(), _ => other.RewardCard };
            await Dispatch(first);
            var borrowed = hand.SingleOrDefault(c => c.Id == expected.Id);
            GD.Print($"[CombatCheck] Future {battle}: hand={count}->{hand.Count}, borrowed={borrowed?.Id}, duration={future.Counter}");
            Check(hand.Count == count + 1 && borrowed is { IsUpgraded: false, DeckVersion: null } &&
                borrowed.Owner == player && borrowed.CombatState == combat &&
                borrowed.Keywords.Contains(CardKeyword.Exhaust) == expected.Keywords.Contains(CardKeyword.Exhaust),
                "missing or modified combat copy");
            await Dispatch(first);
            await Dispatch(first == native ? recipe : native);
            Check(hand.Count == count + 1 && player.Deck.Cards.SequenceEqual(deck) && future.Counter == 4 - battle &&
                !recipe.IsCrafted && !native.IsCrafted && !other.IsCrafted, "duplicate, separate charge, or recipe consumed");
            await future.AfterCombatVictory((CombatRoom)run.CurrentRoom!);
        }
        Check(player.GetRelic<Parent.Relics.WeiLaiShenRelic>() == null && !Click(recipe) &&
            player.Deck.Cards.OfType<Gu.WeiLaiShen>().Count() == 1, "Future Self did not expire and return");
        player.RemoveRelicInternal(self, silent: true);
        player.RemoveRelicInternal(other, silent: true);
        player.RemoveRelicInternal(plain, silent: true);
        await CheckCamp(player, run, recipe, native);
        await Craft<RecipeXinJinHuoChuan, Gu.TunHuoGu, Gu.YuHuo>(player, run);
        await Craft<RecipeTouDeGuangYin, ShunBuZhuan, SanGengGu>(player, run);
        GD.Print("[CombatCheck] Breakthroughs: both new recipes consumed exactly two ingredients and made one unupgradable move each");
        await SmithRelicCheck.Run(player, run);
    }

    private static async Task Craft<TRecipe, TCore, TAux>(Player player, RunState run)
        where TRecipe : ExtensionRecipeRelicBase where TCore : CardModel where TAux : CardModel
    {
        var recipe = Add<TRecipe>(player);
        var core = run.CreateCard<TCore>(player);
        core.UpgradeInternal(silent: true);
        core.FinalizeUpgradeInternal();
        var aux = run.CreateCard<TAux>(player);
        var deck = player.Deck;
        deck.AddInternal(core, silent: true);
        deck.AddInternal(aux, silent: true);
        int before = deck.Cards.Count;
        var sync = RunManager.Instance.RestSiteSynchronizer;
        sync.BeginRestSite();
        var index = sync.GetOptionsForPlayer(player).ToList().FindIndex(o => o is AssembleExtensionShaZhaoRestSiteOption && o.IsEnabled);
        Check(index >= 0, "new recipe unavailable: " + recipe.Id);
        var selector = new TestCardSelector();
        selector.PrepareToSelect(new[] { recipe.RewardCard });
        selector.PrepareToSelect(new CardModel[] { core });
        selector.PrepareToSelect(new CardModel[] { aux });
        using (CardSelectorStack.SetTestSelector(selector)) await sync.ChooseLocalOption(index);
        Check(recipe.IsCrafted && !deck.Cards.Contains(core) && !deck.Cards.Contains(aux) && deck.Cards.Count == before - 1 &&
            !deck.Cards.Single(c => c.Id == recipe.RewardCard.Id).IsUpgradable, "failed synthesis: " + recipe.Id);
        sync.BeforeLocalRestSiteExited();
    }

    internal static RestSiteOption[] Visible(IReadOnlyList<RestSiteOption> options)
    {
#if MY_GUZHENREN
        // A detached room skips VFX and button creation but still runs Kai's patched UI filter.
        var room = new NRestSiteRoom();
        try
        {
            var choices = new Control { Name = "ChoicesContainer" };
            room.AddChild(choices);
            choices.Owner = room;
            choices.UniqueNameInOwner = true;
            foreach (var option in options) choices.AddChild(new NRestSiteButton { Option = option });
            AccessTools.Method(typeof(NRestSiteRoom), "UpdateRestSiteOptions").Invoke(room, null);
            return choices.GetChildren().OfType<NRestSiteButton>().Select(b => b.Option).ToArray();
        }
        finally { room.Free(); }
#else
        return options.ToArray();
#endif
    }

    private static async Task CheckCamp(Player player, RunState run, RecipeDuRiRuNian recipe, RelicModel native)
    {
        var sync = RunManager.Instance.RestSiteSynchronizer;
        var selector = new TestCardSelector();
        using var selection = CardSelectorStack.SetTestSelector(selector);
        IReadOnlyList<RestSiteOption> Options() => sync.GetOptionsForPlayer(player);
        Task<bool> Choose<T>() where T : RestSiteOption => sync.ChooseLocalOption(Options().ToList().FindIndex(o => o is T));

        sync.BeginRestSite();
        Check(await Choose<HealRestSiteOption>(), "mixed rest did not complete");
        var mixed = Visible(Options());
#if MY_GUZHENREN
        Check(mixed.Length == 2 && mixed.OfType<Parent.RestSite.AssembleShaZhaoRestSiteOption>().Any() &&
            mixed.OfType<AssembleExtensionShaZhaoRestSiteOption>().Any(), "mixed options after rest");
#else
        Check(mixed.Length == 0, "extra mixed options after rest");
#endif
        sync.BeforeLocalRestSiteExited();
        Check(Options().Count == 0, "exit kept options");
        player.RemoveRelicInternal(native, silent: true);

        var bonus = Add<Parent.Relics.XianGuCanHai>(player);
        var spare = player.Deck.Cards.First(c => c.IsUpgradable);
        var core = run.CreateCard<RiGu>(player);
        var aux = run.CreateCard<GuangYinGu>(player);
        player.Deck.AddInternal(core, silent: true);
        player.Deck.AddInternal(aux, silent: true);
        sync.BeginRestSite();
        Check(!Options().OfType<AssembleExtensionShaZhaoRestSiteOption>().Single().IsEnabled, "core already upgraded");
        selector.PrepareToSelect(new[] { spare });
        Check(await Choose<SmithRestSiteOption>() && bonus.Counter == 0 &&
            Visible(Options()).OfType<SmithRestSiteOption>().Count() == 1, "lost or duplicated bonus smith");
        selector.PrepareToSelect(new CardModel[] { core });
        Check(await Choose<SmithRestSiteOption>() && core.IsUpgraded, "smith did not upgrade ingredient");
        var remaining = Visible(Options());
        GD.Print($"[CombatCheck] Camp: mixed={mixed.Length}, after smith={string.Join(',', remaining.Select(o => o.OptionId))}");
#if MY_GUZHENREN
        Check(remaining is [AssembleExtensionShaZhaoRestSiteOption { IsEnabled: true }], "not craft-only after smith");
#else
        Check(remaining.Length == 0, "extra action after smith");
        sync.BeginRestSite(); // original parent ends the camp after smith; craft first at the next one
#endif
        var hp = player.Creature.CurrentHp;
        var before = player.Deck.Cards.ToArray();
        selector.PrepareToSelect(new[] { recipe.RewardCard });
        selector.PrepareToSelect(new CardModel[] { core });
        Check(!await Choose<AssembleExtensionShaZhaoRestSiteOption>() && !recipe.IsCrafted &&
            player.Deck.Cards.SequenceEqual(before) && Options().OfType<AssembleExtensionShaZhaoRestSiteOption>().Single().IsEnabled,
            "backing out spent recipe, ingredients or camp option");
        // Auxiliary -> core -> recipe -> core -> auxiliary, all in one camp action.
        selector.PrepareToSelect(new[] { recipe.RewardCard });
        selector.PrepareToSelect(new CardModel[] { core });
        selector.PrepareToSelect(Array.Empty<CardModel>());
        selector.PrepareToSelect(Array.Empty<CardModel>());
        selector.PrepareToSelect(new[] { recipe.RewardCard });
        selector.PrepareToSelect(new CardModel[] { core });
        selector.PrepareToSelect(new CardModel[] { aux });
        Check(!await Choose<AssembleExtensionShaZhaoRestSiteOption>() && recipe.IsCrafted &&
            !player.Deck.Cards.Contains(core) && !player.Deck.Cards.Contains(aux) && player.Creature.CurrentHp == hp &&
            player.Deck.Cards.Count(c => c.Id == recipe.RewardCard.Id) == 1, "craft cost, outcome or action result");
#if !MY_GUZHENREN
        Check(Options().OfType<SmithRestSiteOption>().Count() == 1, "craft consumed ordinary action");
#endif
        sync.BeforeLocalRestSiteExited();
        sync.BeginRestSite();
        Check(!Options().OfType<AssembleExtensionShaZhaoRestSiteOption>().Any() && await Choose<HealRestSiteOption>() &&
            Options().Count == 0, "crafted relic granted a repeat action");
        sync.BeforeLocalRestSiteExited();
        player.RemoveRelicInternal(bonus, silent: true);
        GD.Print("[CombatCheck] Camp: bonus smith, ordinary action, crafting, consumption and exit passed");
    }
}
#endif
