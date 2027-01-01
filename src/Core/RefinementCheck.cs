#if COMBAT_CHECK
using System.Text.Json;
using Godot;
using GZR_KZB.Cards;
using GZR_KZB.Recipes;
using GZR_KZB.Shazhao;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.RestSite;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Acts;
using MegaCrit.Sts2.Core.Models.Encounters.Mocks;
using MegaCrit.Sts2.Core.Multiplayer;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Saves.Runs;
using MegaCrit.Sts2.Core.TestSupport;
using MegaCrit.Sts2.Core.Unlocks;

namespace GZR_KZB.Core;

internal static class RefinementCheck
{
    internal static async Task Run(string filter)
    {
        if (filter == "refineevents") { await RefinementEventCheck.Run(); return; }
        var player = Player.CreateForNewRun<FangYuanCharacter>(UnlockState.all, 1);
        LocalContext.NetId = player.NetId;
        var run = RunState.CreateForTest([player], [ModelDb.Act<Overgrowth>()], seed: "SPRING");
        RunManager.Instance.SetUpTest(run, new NetSingleplayerGameService(), shouldSave: false);
        var combat = await CombatSmokeCheck.EnterEncounter<MockMonsterEncounter>(run);
        switch (filter)
        {
            case "refine": await RefineVitalCheck.Run(player, combat, run); break;
            case "refinecamp": await Camp(player, run); break;
            case "refinepool": await RefinePoolCheck.Run(player, combat, run); break;
            case "refinemoves": await RefineMovesCheck.Run(player, combat, run); break;
            case "refinepaths": await RefinePathsCheck.Run(player, combat, run); break;
            case "refineroad": await RefineRoadCheck.Run(player, combat, run); break;
            default: throw new ArgumentException(filter);
        }
    }

    private static void Check(bool ok, string detail)
    {
        if (!ok) throw new InvalidOperationException("RefineCamp: " + detail);
    }

    // A replayable inventory for the player atlas, sourced from the same gate
    // as the UI. Only test fixtures, no saves or user data. Pipe-separated to
    // avoid reflection-based JSON metadata in the game's AOT environment.
    private static void TraceTree(Player player, bool dualCore = false)
    {
        string[] keys = ["wind", "theft", "food", "human", "gu", "luck", "rule", "metal", "wood", "earth", "bone", "light",
            "time", "change", "wisdom", "strength", "blood", "fire", "sword", "soul", "enslavement", "refine", "qi"];
        foreach (var card in player.Deck.Cards.OfType<GuZhenRenCardTemplate>().Where(c => !c.IsUpgraded).DistinctBy(c => c.Id))
        {
            if (dualCore != (card is WanWoXianGu or JianJiaoXianGu)) continue;
            var paths = string.Join(',', keys.Where(k => ModSettingsPage.ResolvePath(k) is { } tag && card.Tags.Contains(tag)));
            foreach (var target in PromotionSystem.Options(player, card).OfType<GuZhenRenCardTemplate>())
            {
                string catalyst = (card, target) switch
                {
                    (_, YueMangGu) => ModelDb.Card<Gu.XiaoGuangGu>().Title,
                    (Gu.YuPiGu, YueNiShang) => ModelDb.Card<Gu.YueGuangGu>().Title,
                    (_, YueNiShang) => ModelDb.Card<Gu.YuPiGu>().Title,
                    (_, YueHenGu) => ModelDb.Card<PanShiGu>().Title,
                    (_, YueXuanGu) => ModelDb.Card<XuanFengGu>().Title,
                    (WanWoXianGu, WanJiao) => ModelDb.Card<JianJiaoXianGu>().Title,
                    (JianJiaoXianGu, WanJiao) => ModelDb.Card<WanWoXianGu>().Title,
                    _ => ""
                };
                GD.Print($"[RefineTree] {ParentMod.Id}|{card.Title}|{target.Title}|{card.GetType().Name}|{target.GetType().Name}|{paths}|{catalyst}|{card.Rank}|{target.Rank}");
            }
        }
    }

    private static void LightRecipe()
    {
        var recipe = ModelDb.Relic<RecipeQiShaHongGuang>();
        var materials = recipe.Ingredients;
        var extra = ModelDb.Card<LvYaoGu>().ToMutable();
        Check(recipe.RewardCard is QiShaHongGuang && recipe.RewardCard.Tags.SequenceEqual([GuZhenRenTags.GuangDao]) &&
            materials.Count == 2 && !materials[1].Matches(extra), "rainbow path or upgrade requirement");
        extra.UpgradeInternal(silent: true);
        extra.FinalizeUpgradeInternal();
        foreach (var core in new CardModel[] { ModelDb.Card<GuangHongGu>(), ModelDb.Card<BaoYueGuangWangGu>() })
            Check(ExtensionRecipeCraftSystem.CanMatchIngredients(materials, [core, extra], 0), "missing Light core " + core.Id);
        foreach (var former in new CardModel[] { ModelDb.Card<ShaXinGu>(), ModelDb.Card<ShaNianGu>() })
        {
            var upgraded = former.ToMutable();
            upgraded.UpgradeInternal(silent: true);
            upgraded.FinalizeUpgradeInternal();
            Check(!materials[0].Matches(former) && !materials[1].Matches(upgraded), "former rainbow material accepted " + former.Id);
        }
    }

    private static async Task Camp(Player player, RunState run)
    {
        LightRecipe();
        var deck = player.Deck;
        foreach (var printed in new CardModel[] { ModelDb.Card<ShengLianGu>(), ModelDb.Card<CuiHuoGu>(),
            ModelDb.Card<HuiRong>(), ModelDb.Card<LangHunGu>(), ModelDb.Card<MingDengGu>(), ModelDb.Card<YingXue>() })
        {
            var (title, text) = CombatSmokeCheck.DisplayCard(printed.ToMutable(), PileType.None);
            var head = text.Split('\n')[0];
            if (printed is not LangHunGu) Check(head.Split('。').Count(word => word == "炼道") == 1,
                "missing or doubled Refinement header: " + title + " " + head);
            if (printed is MingDengGu or LangHunGu) Check(head.Contains("魂道"), "lost original path on " + title);
            Check(!text.Contains('{') && !text.Contains("GZR_KZB_"), "missing card text: " + title);
            GD.Print($"[CombatCheck] Refinement header: {title} → {head}");
        }
        CardModel Add(CardModel model)
        {
            var card = run.CreateCard(model, player);
            deck.AddInternal(card, silent: true);
            return card;
        }
        var other = Player.CreateForNewRun<MegaCrit.Sts2.Core.Models.Characters.Ironclad>(UnlockState.all, 7);
        _ = RunState.CreateForTest([other], [ModelDb.Act<Overgrowth>()], seed: "OFFPATH");
        Check(!PromotionSystem.HasRoutes(other) && !RefiningRestSite.CanOffer(other), "wrong character");
        var vital = Add(ModelDb.Card<ShengLianGu>());
        var gold = player.Gold;
        var hp = player.Creature.CurrentHp;
        var before = deck.Cards.ToArray();
        var moon = before.First(c => c is Gu.YueGuangGu);
        var light = before.Single(c => c is Gu.XiaoGuangGu);
        Check(!PromotionSystem.Options(player, vital).Any() && !PromotionSystem.Options(player, light).Any(), "vital or catalyst as source");
        Check(PromotionSystem.Options(player, moon).ToList() is [YueMangGu, YueNiShang], "starter outcomes");
        Check(!await PromotionSystem.Commit(player, moon, ModelDb.Card<WanJiao>()), "ineligible output");
        await RefinePickerCheck.Run(player);
        var sync = RunManager.Instance.RestSiteSynchronizer;
        var selector = new TestCardSelector();
        using var scope = CardSelectorStack.SetTestSelector(selector);
        sync.BeginRestSite();
        var button = sync.GetOptionsForPlayer(player).OfType<RefiningRestSiteOption>().Single();
        var index = sync.GetOptionsForPlayer(player).ToList().IndexOf(button);
        Check(button.IsEnabled && !string.IsNullOrWhiteSpace(button.Description.GetFormattedText()), "no available option");
        Check(!await sync.ChooseLocalOption(index), "paid for cancellation");
        selector.PrepareToSelect(new[] { moon });
        Check(!await sync.ChooseLocalOption(index) && deck.Cards.SequenceEqual(before) && player.Gold == gold,
            "cancelled preview charged or altered deck");
        // Preview a different core, go back to the deck, then finish with Moonlight.
        var skin = before.First(c => c is Gu.YuPiGu);
        selector.PrepareToSelect(new[] { skin });
        selector.PrepareToSelect(Array.Empty<CardModel>());
        selector.PrepareToSelect(new[] { moon });
        selector.PrepareToSelect(new[] { 0 });
        Check(await sync.ChooseLocalOption(index), "failed to refine");
        Check(!deck.Cards.Contains(moon) && deck.Cards.Contains(skin) && deck.Cards.Contains(light) && deck.Cards.Count == before.Length &&
            deck.Cards.Count(c => c is YueMangGu) == 1 && !sync.GetOptionsForPlayer(player).OfType<RefiningRestSiteOption>().Any(),
            "wrong cost, output, or repeated action");
        sync.BeforeLocalRestSiteExited();
        Check(!await PromotionSystem.Commit(player, moon, ModelDb.Card<YueNiShang>()), "detached core accepted");
        Add(ModelDb.Card<XuanFengGu>());
        Add(ModelDb.Card<PanShiGu>());
        Add(ModelDb.Card<YueNiShang>());
        Add(ModelDb.Card<YueXuanGu>());
        Add(ModelDb.Card<YueHenGu>());
        Add(ModelDb.Card<DouShuaiDengGu>());
        Check(PromotionSystem.Options(player, deck.Cards.First(c => c is Gu.YueGuangGu)).Count() == 4, "missing Moon fork");
        var armor = Add(ModelDb.Card<JinGangGu>());
        armor.UpgradeInternal(silent: true);
        armor.FinalizeUpgradeInternal();
        Check(await PromotionSystem.Commit(player, armor, ModelDb.Card<JinZhongZhaoGu>()) &&
            deck.Cards.Single(c => c is JinZhongZhaoGu).IsUpgraded, "upgrade lost");
        var paths = new HashSet<string>();
        foreach (var model in ModelDb.AllCards.Where(c => c is GuZhenRenCardTemplate { Rank: >= 0 and <= 5 } &&
                     MainDaoResonanceSystem.IsStandardDroppableCard(c) && c is not AbstractGuWuCard))
        {
            var card = Add(model);
            var targets = PromotionSystem.Options(player, card).ToArray();
            foreach (var branch in targets.OfType<BranchGu>()) paths.Add(branch.SourcePath);
            Check(targets.DistinctBy(c => c.Id).Count() == targets.Length && targets.All(c => c.Id != card.Id), "bad choice " + card.Id);
            if (card is LangHunGu && ModSettingsPage.ResolvePath("enslavement") != null)
                Check(targets.Any(c => c is MingDengGu) && targets.Any(c => c is YuShouLingGu), "lost wolf fork");
            if (card is HumanCard or WormPathCard)
                Check(targets.Any(c => c is CaiJianGu), "lost Human/legacy cocoon route " + card.Id);
        }
        var expectedPaths = ModSettingsPage.ResolvePath("enslavement") == null ? 19 : 20;
        Check(paths.Count == expectedPaths && !paths.Contains("kill"), "reachable paths " + string.Join(',', paths));
        foreach (var gu in new RulePathCard[] { ModelDb.Card<GuiGu>(), ModelDb.Card<JuGu>() })
            Check(!PromotionSystem.Options(player, Add(gu)).Any(), "rank-nine Gu offered for promotion: " + gu.Id);
        Check(PromotionSystem.Options(player, deck.Cards.OfType<GuiJuGu>().First()).Any(c => c is LiangYiChiGu),
            "combined rules lost the Rule Path branch");
        var edges = PromotionRoutes.Steps().ToList();
        Check(edges.Count == (ParentMod.Id == "GuZhenRen" ? 95 : 92), "unexpected promotion route count " + edges.Count);
        Check(edges.Any(e => e.Source is QiJiaGu && e.Result is YingQiGu) &&
            edges.Any(e => e.Source is FengQiGu && e.Result is ZhaoQiGu), "missing Qi Gu routes");
        Check(edges.Any(e => e.Source is AnShaGu && e.Result is BaiShaGu), "missing direct Wisdom finisher");
        foreach (var (source, target) in edges)
        {
            Check(source is not RetiredKillCard && target is not RetiredKillCard &&
                !source.Tags.Contains(GuZhenRenTags.ShaDao) && !target.Tags.Contains(GuZhenRenTags.ShaDao),
                $"retired promotion route {source.Id} -> {target.Id}");
            var card = deck.Cards.FirstOrDefault(c => c.Id == source.Id && !c.IsUpgraded);
            Check(card != null && PromotionSystem.Options(player, card).Contains(target), $"unreachable {source.Id} -> {target.Id}");
        }
        var originals = new (CardModel Move, CardModel Product)[]
        {
            (ModelDb.Card<Gu.WanWo>(), ModelDb.Card<WanWoXianGu>()),
            (ModelDb.Card<ShangGuJianJiaoBian>(), ModelDb.Card<JianJiaoXianGu>()),
            (ModelDb.Card<BuGuaGuiBianHua>(), ModelDb.Card<BuGuaGuiXianGu>()),
            (ModelDb.Card<BaiBaShiNu>(), ModelDb.Card<BaiBaShiNuXianGu>())
        };
        foreach (var (move, _) in originals) Add(move);
        TraceTree(player);
        var heart = deck.Cards.First(c => c is ShaXinGu);
        var thought = deck.Cards.First(c => c is ShaNianGu);
        foreach (var core in new[] { heart, thought })
        {
            var options = PromotionSystem.Options(player, core).ToArray();
            Check(options.Where(c => c is not BranchGu).ToArray() is [AnShaGu] &&
                options.Any(c => c is DuanNianRenGu) && options.Any(c => c is MingJingGu),
                "expected assassination instead of concealed edge, plus both Wisdom choices on " + core.Id);
        }
        Check(await PromotionSystem.Commit(player, heart, ModelDb.Card<DuanNianRenGu>()) &&
            !PromotionSystem.Options(player, thought).Any(c => c is DuanNianRenGu) &&
            await PromotionSystem.Commit(player, thought, ModelDb.Card<MingJingGu>()), "Wisdom branches must be unique independently");
        foreach (var (move, product) in originals)
        {
            Check(await PromotionSystem.Commit(player, deck.Cards.First(c => c.Id == move.Id), product), "condensation " + move.Id);
            var duplicate = Add(move);
            Check(!await PromotionSystem.Commit(player, duplicate, product) && deck.Cards.Contains(duplicate), "duplicate immortal");
        }
        var self = deck.Cards.Single(c => c is WanWoXianGu);
        var dragon = deck.Cards.Single(c => c is JianJiaoXianGu);
        TraceTree(player, dualCore: true);
        Check(await PromotionSystem.Commit(player, self, ModelDb.Card<WanJiao>()) && deck.Cards.Contains(dragon) &&
            !deck.Cards.Contains(self) && player.Creature.CurrentHp == hp && deck.Cards.Contains(vital), "two-core or vital safety");
        var info = JsonSerializationUtility.GetTypeInfo<SerializablePlayer>();
        player.SyncWithSerializedPlayer(JsonSerializer.Deserialize(JsonSerializer.Serialize(player.ToSerializable(), info), info)!);
        Check(deck.Cards.OfType<GuiGu>().Single().Rank == 9 && deck.Cards.OfType<JuGu>().Single().Rank == 9,
            "rank-nine Compass and Square must coexist after reload");
        Check(deck.Cards.Count(c => c is WanJiao) == 1 && deck.Cards.Count(c => c is JianJiaoXianGu) == 1 &&
            deck.Cards.Any(c => c is JinZhongZhaoGu && c.IsUpgraded) && deck.Cards.Any(c => c is YueMangGu), "save round trip");
        GD.Print($"[CombatCheck] RefineCamp: {paths.Count} source paths, {edges.Count} ordinary steps, Light recipe, both Wisdom branches, four lunar recipes, 4 condensations, Myriad Dragons, cancellation and saved upgrades passed");
    }
}
#endif
