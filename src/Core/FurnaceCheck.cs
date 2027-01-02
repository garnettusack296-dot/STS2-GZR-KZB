#if COMBAT_CHECK
using Godot;
using GZR_KZB.Cards;
using GZR_KZB.Recipes;
using HarmonyLib;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Models.Enchantments;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.Multiplayer;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.TestSupport;
using MegaCrit.Sts2.Core.Unlocks;
using Offering = MegaCrit.Sts2.Core.Models.Cards.Offering;

namespace GZR_KZB.Core;

internal static class FurnaceCheck
{
    private static void Check(bool ok, string detail)
    {
        if (!ok) throw new InvalidOperationException("Free furnace: " + detail);
    }

    internal static async Task Run()
    {
        var manager = RunManager.Instance;
        Check(TestMode.IsOn && !manager.IsInProgress, "requires idle TestMode");
        var player = Player.CreateForNewRun<FangYuanCharacter>(UnlockState.all, 1);
        var run = RunState.CreateForTest([player], seed: "CRUCIBLE");
        LocalContext.NetId = player.NetId;
        try
        {
            manager.SetUpTest(run, new NetSingleplayerGameService(), shouldSave: false);
            var other = Player.CreateForNewRun<Ironclad>(UnlockState.all, 2);
            var party = Player.CreateForNewRun<FangYuanCharacter>(UnlockState.all, 3);
            _ = RunState.CreateForTest([party, other], seed: "PARTY");
            var custom = Player.CreateForNewRun<FangYuanCharacter>(UnlockState.all, 4);
            _ = RunState.CreateForTest([custom], isCustomGame: true, seed: "CUSTOM");
            Check(Pilgrimage.Solo(player) && !Pilgrimage.Solo(other) && !Pilgrimage.Solo(party) &&
                !Pilgrimage.Solo(custom), "character, party or custom gating");
            await Exercise(player, run);
            GD.Print("[CombatCheck] Free furnace: 100 rolls, bonuses, same-tier deviation, curse removal, four cancellations, camp action, physical core and immortals passed");
        }
        finally { manager.CleanUp(); }
        await PartyCampCheck.Run();
    }

    // Replay an actual Rng seed for each integer outcome, not a statistical tolerance.
    private static void Intervals(FreeFurnace.Batch batch)
    {
        var seeds = Enumerable.Range(0, 2048).Select(i => (Seed: (ulong)i, Roll: new Rng((ulong)i).NextInt(100)))
            .DistinctBy(s => s.Roll).ToArray();
        Check(seeds.Length == 100 && batch.Others.Length > 0, "incomplete coverage");
        void Verify(bool refine, bool fortune, bool helper, bool canMiss, int hit, int miss, int fail)
        {
            var odds = FreeFurnace.Odds.For(refine, fortune, helper, canMiss);
            Check(odds == new FreeFurnace.Odds(hit, miss, fail), $"incorrect odds {odds}");
            var plan = batch with { Chances = odds, Others = canMiss ? batch.Others : [] };
            foreach (var (seed, roll) in seeds)
            {
                var result = plan.Draw(new Rng(seed));
                Check(roll < hit ? result == plan.Target : roll < hit + miss ? plan.Others.Contains(result) :
                    result is SpentGuMaterial, $"wrong result for roll {roll} at {odds}");
            }
        }
        Verify(false, false, false, true, 60, 25, 15);
        Verify(true, false, false, true, 75, 10, 15);
        Verify(false, true, false, true, 60, 35, 5);
        Verify(false, false, true, true, 65, 20, 15);
        Verify(true, true, true, true, 80, 15, 5);
        Verify(false, false, false, false, 85, 0, 15);
        Verify(true, true, true, false, 95, 0, 5);
    }

    // Simulate a veto before the real relic gets a chance to replace the curse.
    private static bool RefuseSlag(CardModel __1, ref AbstractModel __2, ref bool __result)
    {
        if (__1 is not SpentGuMaterial) return true;
        __2 = __1;
        __result = false;
        return false;
    }

    // Give an unrelated relic a test-only effect. The game records the swap
    // and runs the real Toxic Egg on the replacement, not the furnace product.
    private static void SwapForOffering(AbstractModel __instance, CardModel __0, ref CardModel? __1, ref bool __result)
    {
        if (__instance is not Anchor anchor || anchor.Owner != __0.Owner) return;
        __1 = anchor.Owner.RunState.CreateCard<Offering>(anchor.Owner);
        __1.FloorAddedToDeck = __0.FloorAddedToDeck;
        __result = true;
    }

    // Remove only the evidence, after the game really added the replacement.
    private static async Task<CardPileAddResult> LoseRecord(Task<CardPileAddResult> result)
    {
        var receipt = await result;
        Check(receipt.cardAdded is Offering && receipt.modifyingModels?.Any(m => m is Anchor) == true,
            "expected a recorded replacement before fault injection");
        receipt.modifyingModels = null;
        return receipt;
    }

    private static async Task Exercise(Player player, RunState run)
    {
        var deck = player.Deck;
        var path = ExpansionDaoTags.LianDao;
        CardModel target = ModelDb.Card<WenLuGu>();
        CardModel Add(CardModel canonical)
        {
            var card = run.CreateCard(canonical, player);
            deck.AddInternal(card, silent: true);
            return card;
        }
        void Detach(CardModel card)
        {
            deck.RemoveInternal(card, silent: true);
            run.RemoveCard(card);
        }
        void Floor(bool camp, int min, int max)
        {
            for (int i = 0; i < 256; ++i)
            {
                run.AppendToMapPointHistory(MapPointType.Monster, RoomType.Monster, null);
                int roll = FreeFurnace.Stream(player, camp).NextInt(100);
                if (roll >= min && roll < max) return;
            }
            throw new InvalidOperationException("Free furnace: no deterministic test floor");
        }
        var source = Add(ModelDb.Card<CuiHuoGu>());
        await FurnacePathCheck.Solo(player, source);
        FreeFurnace.Batch Plan(bool boost = false) => FreeFurnace.Plan(player, source, path, target, boost)
            ?? throw new InvalidOperationException($"Free furnace: missing route {source.Id} -> {target.Id}");
        var normal = Plan();
        Intervals(normal);
        Check(normal.Chances == new FreeFurnace.Odds(60, 25, 15) && Plan(true).Chances.Hit == 75 &&
            normal.Others.All(c => c.Id != source.Id && c.Id != target.Id && c.Rarity == target.Rarity &&
                c is GuZhenRenCardTemplate { Rank: > 0 and < 6 } && GuZhenRenTagRules.HasEffectiveTag(c, path)),
            "wrong inputs, path or tier");
        var prompt = FreeFurnace.Prompt(normal).GetFormattedText();
        Check(prompt.Contains(source.Title) && prompt.Contains(target.Title) && prompt.Contains("60%") &&
            prompt.Contains("25%") && prompt.Contains("15%") && !prompt.Contains('{'), "unresolved risk preview " + prompt);
        var vital = Add(ModelDb.Card<ShengLianGu>());
        Check(Plan().Chances.Hit == 75 && Plan(true).Chances.Hit == 75, "double refinery bonus");
        Detach(vital);
        vital = Add(ModelDb.Card<HongYunGu>());
        Check(Plan().Chances == new FreeFurnace.Odds(60, 35, 5), "Luck vital");
        Detach(vital);

        var loose = run.CreateCard(target, player);
        Check(!FreeFurnace.Material(player, loose) && !FreeFurnace.Material(player, target) &&
            FreeFurnace.Plan(player, source, path, loose) == null, "detached or preview model accepted");
        run.RemoveCard(loose);
        foreach (var model in new CardModel[] { ModelDb.Card<Gu.YueGuangGu>(), ModelDb.Card<ShengLianGu>(),
            ModelDb.Card<Gu.WanWo>(), ModelDb.Card<HuiRong>(), ModelDb.Card<FangWeiGu>(), ModelDb.Card<ChengGongGu>(),
            ModelDb.Card<YueNiShang>(), ModelDb.Card<ChiRenToken>(), ModelDb.Card<FurnaceTrial>(), ModelDb.Card<SpentGuMaterial>() })
        {
            var blocked = Add(model);
            Check(!FreeFurnace.Material(player, blocked), "forbidden core " + model.Id);
            Detach(blocked);
        }
        Check(FreeFurnace.Plan(player, source, GuZhenRenTags.YunDao, target) == null &&
            FreeFurnace.Plan(player, source, path, source.CanonicalInstance) == null &&
            FreeFurnace.Plan(player, source, path, ModelDb.Card<DingHuoGu>()) == null, "wrong path, self or higher rarity");
        var second = Add(source.CanonicalInstance);
        Check(Plan().Chances.Hit == 65 && !await FreeFurnace.Commit(player, normal, false) &&
            deck.Cards.Contains(source), "stale odds consumed core");
        var enchanted = Add(source.CanonicalInstance);
        CardCmd.Enchant<Sharp>(enchanted, 1);
        Check(!FreeFurnace.Material(player, enchanted), "enchanted core");
        Detach(enchanted);
        var eternal = Add(source.CanonicalInstance);
        eternal.AddKeyword(CardKeyword.Eternal);
        Check(!FreeFurnace.Material(player, eternal), "irremovable core");
        Detach(eternal);

        var selector = new TestCardSelector();
        using var scope = CardSelectorStack.SetTestSelector(selector);
        void Prepare(int steps, bool backtrack = false)
        {
            var paths = FreeFurnace.Menu(FreeFurnace.Targets(player, source));
            int route = Array.FindIndex(paths, p => p.Tag == path);
            int named = route < 0 ? -1 : Array.IndexOf(paths[route].Products, target);
            Check(route >= 0 && named >= 0, "missing picker entries");
            if (backtrack)
            {
                // Reopen the deck from paths, switch physical cores, go from
                // targets to paths, then from the odds page back to targets.
                selector.PrepareToSelect(new[] { second });
                selector.PrepareToSelect(Array.Empty<CardModel>());
                selector.PrepareToSelect(new[] { source });
                selector.PrepareToSelect(new[] { route });
                selector.PrepareToSelect(Array.Empty<int>());
                selector.PrepareToSelect(new[] { route });
                selector.PrepareToSelect(new[] { named == 0 ? 1 : 0 });
                selector.PrepareToSelect(Array.Empty<int>());
                selector.PrepareToSelect(new[] { named });
                selector.PrepareToSelect(new[] { 0 });
                return;
            }
            if (steps >= 1) selector.PrepareToSelect(new[] { source });
            if (steps >= 2) selector.PrepareToSelect(new[] { route });
            if (steps >= 3) selector.PrepareToSelect(new[] { named });
            if (steps >= 4) selector.PrepareToSelect(new[] { 0 });
        }
        Floor(true, 0, 60);
        var sync = RunManager.Instance.RestSiteSynchronizer;
        sync.BeginRestSite();
        var button = sync.GetOptionsForPlayer(player).OfType<FurnaceRestSiteOption>().Single();
        int index = sync.GetOptionsForPlayer(player).ToList().IndexOf(button);
        Check(button.IsEnabled && button.Description.GetFormattedText().Length > 0 &&
            sync.GetOptionsForPlayer(player).OfType<RefiningRestSiteOption>().Count() == 1, "camp options");
        var before = deck.Cards.ToArray();
        var control = new Rng(run.Rng.Niche.ToSerializable());
        var actions = run.CurrentMapPointHistoryEntry!.GetEntry(player.NetId).RestSiteChoices;
        int first = FreeFurnace.Stream(player, true).NextInt(100);
        for (int stage = 0; stage < 4; ++stage)
        {
            Prepare(stage);
            Check(!await sync.ChooseLocalOption(index) && actions.Count == 0 && deck.Cards.SequenceEqual(before) &&
                sync.GetOptionsForPlayer(player).Contains(button) && FreeFurnace.Stream(player, true).NextInt(100) == first,
                "cancel changed deck, action or roll at step " + stage);
        }
        Check(new Rng(run.Rng.Niche.ToSerializable()).NextFloat() == control.NextFloat(), "preview spent run RNG");
        var old = Plan();
        Prepare(4, backtrack: true);
        Check(await sync.ChooseLocalOption(index) && actions.SequenceEqual([button.OptionId]) &&
            deck.Cards.Count == before.Length && !deck.Cards.Contains(source) &&
            deck.Cards.Contains(second) && deck.Cards.Except(before).Single() is WenLuGu &&
            !sync.GetOptionsForPlayer(player).Any(o => o is FurnaceRestSiteOption or RefiningRestSiteOption) &&
            !await FreeFurnace.Commit(player, old, true), "camp cost, physical duplicate, repeated commit or result");
        sync.BeforeLocalRestSiteExited();

        source = second;
        Floor(false, 65, 85);
        before = deck.Cards.ToArray();
        var miss = Plan();
        Prepare(4);
        Check(await FreeFurnace.TryOpen(player) && miss.Others.Contains(deck.Cards.Except(before).Single().CanonicalInstance) &&
            deck.Cards.Count == before.Length && !deck.Cards.Contains(source), "wrong deviation");
        source = Add(ModelDb.Card<CuiHuoGu>());
        Floor(false, 85, 100);
        before = deck.Cards.ToArray();
        Prepare(4);
        Check(await FreeFurnace.TryOpen(player, boost: true) && !deck.Cards.Contains(source) && deck.Cards.Count == before.Length,
            "failed wager did not exchange exactly one core");
        var slag = deck.Cards.Except(before).Single();
        Check(slag is SpentGuMaterial && slag.Rarity == CardRarity.Curse && slag.Type == CardType.Curse &&
            slag.Keywords.Contains(CardKeyword.Unplayable) && slag.IsRemovable && !slag.IsUpgradable &&
            !slag.CanBeGeneratedByModifiers && !slag.CanBeGeneratedInCombat && !FreeFurnace.Material(player, slag) &&
            !Pilgrimage.Pool(player).Any(c => c is SpentGuMaterial or FurnaceTrial) &&
            CardModel.FromSerializable(slag.ToSerializable()) is SpentGuMaterial, "curse contract or save");
        await CardPileCmd.RemoveFromDeck(slag, showPreview: false);
        Check(!deck.Cards.Contains(slag) && before.Where(c => c != source).SequenceEqual(deck.Cards), "lost catalyst or stuck curse");

        source = Add(ModelDb.Card<CuiHuoGu>());
        var immortal = Add(ModelDb.Card<YinYunGu>());
        var unique = ModelDb.Card<YingYunGu>();
        var wager = FreeFurnace.Plan(player, immortal, GuZhenRenTags.YunDao, unique);
        Check(wager != null && FreeFurnace.Targets(player, immortal).All(c => c is GuZhenRenCardTemplate { Rank: >= 6 }) &&
            FreeFurnace.Plan(player, source, GuZhenRenTags.YunDao, unique) == null, "mortal / immortal leak");
        Add(unique);
        Check(!await FreeFurnace.Commit(player, wager!, false) && deck.Cards.Contains(immortal) &&
            !FreeFurnace.Targets(player, immortal).Contains(unique), "second immortal after stale pick");
        var luck = ModelDb.Card<ChaYunGu>();
        var prior = Add(luck);
        Check(!FreeFurnace.Targets(player, source).Contains(luck), "upgrade duplicate bypass");
        Detach(prior);
        var pending = FreeFurnace.Plan(player, source, GuZhenRenTags.YunDao, luck);
        await RelicCmd.Obtain<Anchor>(player);
        await RelicCmd.Obtain<ToxicEgg>(player);
        Check(pending != null && !await FreeFurnace.Commit(player, pending, false) && deck.Cards.Contains(source) &&
            !FreeFurnace.Targets(player, source).Contains(luck), "egg crossed the mortal boundary");

        void BeginTrial()
        {
            sync.BeginRestSite();
            index = sync.GetOptionsForPlayer(player).ToList().FindIndex(o => o is FurnaceRestSiteOption);
            actions = run.CurrentMapPointHistoryEntry!.GetEntry(player.NetId).RestSiteChoices;
            before = deck.Cards.ToArray();
        }

        var swap = new Harmony(Entry.ModId + ".FurnaceSwapCheck");
        try
        {
            swap.Patch(AccessTools.DeclaredMethod(typeof(AbstractModel), nameof(AbstractModel.TryModifyCardBeingAddedToDeck)),
                postfix: new HarmonyMethod(typeof(FurnaceCheck), nameof(SwapForOffering)));
            var add = AccessTools.DeclaredMethod(typeof(CardPileCmd), nameof(CardPileCmd.Add),
                [typeof(CardModel), typeof(PileType), typeof(CardPilePosition), typeof(AbstractModel), typeof(bool)]);
            foreach (var (low, high) in new[] { (95, 100), (0, 60), (80, 85) })
            {
                source = Add(ModelDb.Card<CuiHuoGu>());
                Floor(true, low, high);
                var batch = Plan();
                var original = batch.Draw(FreeFurnace.Stream(player, true));
                Check(low == 95 ? original is SpentGuMaterial : low == 0 ? original == target : batch.Others.Contains(original),
                    $"unexpected swap fixture: {low} -> {original.Id}");
                BeginTrial();
                if (original is SpentGuMaterial)
                {
                    swap.Patch(add, postfix: new HarmonyMethod(typeof(FurnaceCheck), nameof(LoseRecord)));
                    Prepare(4);
                    Check(!await sync.ChooseLocalOption(index) && actions.Count == 0 && deck.Cards.SequenceEqual(before),
                        "unrecorded swap kept a card or spent the core/action");
                    swap.Unpatch(add, HarmonyPatchType.Postfix, swap.Id);
                    GD.Print($"[FurnaceSwap] {ParentMod.Id} missing record: deck intact, spent=0");
                }
                Prepare(4);
                Check(await sync.ChooseLocalOption(index) && actions.SequenceEqual([FurnaceRestSiteOption.Id]),
                    $"recorded swap rejected or wrong cost: {original.Id}");
                Check(before.Except(deck.Cards).SequenceEqual([source]) && deck.Cards.Except(before).Single() is Offering
                    { IsUpgraded: true } gained && gained.Owner == player && run.ContainsCard(gained) &&
                    player.DiscoveredCards.Contains(gained.Id) && !await FreeFurnace.Commit(player, batch, true),
                    $"wrong core, replacement, upgrade or replay: {original.Id}");
                GD.Print($"[FurnaceSwap] {ParentMod.Id} {original.Id.Entry} -> Offering+, spent=1");
                sync.BeforeLocalRestSiteExited();
            }
        }
        finally { swap.UnpatchAll(swap.Id); }

        await RelicCmd.Obtain<Parent.Relics.FengXiongHuaJi>(player);
        path = GuZhenRenTags.GuangDao;
        target = ModelDb.Card<BaoYueGuangWangGu>();
        var twin = Add(ModelDb.Card<MuMeiGu>());
        foreach (bool fail in new[] { false, true })
        {
            source = Add(twin.CanonicalInstance);
            Floor(true, fail ? 95 : 0, fail ? 100 : 60);
            var batch = Plan();
            Check(batch.Draw(FreeFurnace.Stream(player, true)) == (fail ? ModelDb.Card<SpentGuMaterial>() : target),
                "unexpected Light furnace roll");
            BeginTrial();
            var rng = new Rng(run.Rng.UpFront.ToSerializable());
            string trial = $"Feng Xiong Hua Ji ({ParentMod.Id}, failedRoll={fail})";
            CardModel expected = target;
            if (fail)
            {
                var veto = new Harmony(Entry.ModId + ".FurnaceVetoCheck");
                try
                {
                    veto.Patch(AccessTools.DeclaredMethod(typeof(Hook), nameof(Hook.ShouldAddToDeck)),
                        prefix: new HarmonyMethod(typeof(FurnaceCheck), nameof(RefuseSlag)));
                    Prepare(4);
                    bool accepted = await sync.ChooseLocalOption(index);
                    Check(!accepted && actions.Count == 0 && deck.Cards.SequenceEqual(before),
                        $"{trial} veto: accepted={accepted}, actions={actions.Count}, intact={deck.Cards.SequenceEqual(before)}");
                }
                finally { veto.UnpatchAll(veto.Id); }
                // Predict the parent's one roll on a copy, independent of the furnace pool.
                expected = rng.NextItem(player.Character.CardPool.GetUnlockedCards(player.UnlockState, player.RunState.CardMultiplayerConstraint)
                    .Where(c => c.Rarity is CardRarity.Common or CardRarity.Uncommon or CardRarity.Rare))!;
            }
            Prepare(4);
            bool committed = await sync.ChooseLocalOption(index);
            Check(committed && actions.SequenceEqual([FurnaceRestSiteOption.Id]),
                $"{trial} committed={committed}, actions=[{string.Join(',', actions)}]");
            // RemoveFromDeck marks the card as removed, but keeps it in RunState._allCards.
            Check(source.HasBeenRemovedFromState && source.Pile == null && !deck.Cards.Contains(source),
                $"{trial} core removed={source.HasBeenRemovedFromState}, pile={source.Pile?.Type}, inDeck={deck.Cards.Contains(source)}");
            var missing = before.Where(c => c != source && !deck.Cards.Contains(c)).ToArray();
            Check(deck.Cards.Count == before.Length && deck.Cards.Contains(twin) && missing.Length == 0,
                $"{trial} deck={before.Length}->{deck.Cards.Count}, twin={deck.Cards.Contains(twin)}, lost={string.Join(',', missing.Select(c => c.Id.Entry))}");
            Check(!await FreeFurnace.Commit(player, batch, true), $"{trial} replay accepted for a spent core");
            var gained = deck.Cards.Except(before).Single();
            Check(gained.Id == expected.Id && gained.Owner == player && run.ContainsCard(gained) && player.DiscoveredCards.Contains(gained.Id),
                $"{trial} actual={gained.Id}, expected={expected.Id}, owner={gained.Owner.NetId}, inRun={run.ContainsCard(gained)}, seen={player.DiscoveredCards.Contains(gained.Id)}");
            var next = new Rng(run.Rng.UpFront.ToSerializable()).NextFloat();
            var predicted = rng.NextFloat();
            Check(next == predicted, $"{trial} next UpFront={next}, predicted={predicted}");
            GD.Print($"[FurnaceLuck] {ParentMod.Id} {target.Id.Entry}, failedRoll={fail}, kept={gained.Id.Entry}, spent=1");
            sync.BeforeLocalRestSiteExited();
        }
    }
}
#endif
