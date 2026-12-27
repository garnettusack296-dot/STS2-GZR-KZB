#if COMBAT_CHECK
using System.Text.Json;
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
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Encounters.Mocks;
using MegaCrit.Sts2.Core.Models.Monsters;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Saves.Runs;
using MegaCrit.Sts2.Core.TestSupport;

namespace GZR_KZB.Core;

internal static class RealmSmokeCheck
{
    private static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException("Soul realm: " + message);
    }

    internal static async Task Run(Player player, CombatState combat, RunState run)
    {
        var selector = new TestCardSelector();
        using var tests = CardSelectorStack.SetTestSelector(selector);
        var context = new ThrowingPlayerChoiceContext();
        var body = player.Creature;
        SoulLedger Ledger() => player.GetRelic<SoulLedger>()!;
        CardModel Material<T>(bool upgraded = false) where T : CardModel
        {
            var card = run.CreateCard<T>(player);
            if (upgraded) { card.UpgradeInternal(silent: true); card.FinalizeUpgradeInternal(); }
            player.Deck.AddInternal(card, silent:true);
            return card;
        }
        async Task Play<T>(CardModel? existing = null) where T : CardModel
        {
            var c = existing ?? combat.CreateCard<T>(player);
            var state = player.PlayerCombatState!;
            foreach (var spare in state.Hand.Cards.Where(card => card != c).Skip(5).ToArray()) await CardPileCmd.Add(spare, PileType.Draw, skipVisuals:true);
            if (c.Pile != state.Hand) await CardPileCmd.Add(c, PileType.Hand, skipVisuals:true);
            var target = c.TargetType == TargetType.AnyEnemy ? combat.Enemies.First() : null;
            Check(c.Pile == state.Hand && c.CanPlayTargeting(target), "cannot play " + c.Id);
            var (energy, stars) = await c.SpendResources();
            var paid = new ResourceInfo { EnergySpent = energy, EnergyValue = energy, StarsSpent = stars, StarValue = stars };
            await c.OnPlayWrapper(context, target, false, paid, skipCardPileVisuals:true).WaitAsync(TimeSpan.FromSeconds(4));
            Check(c.Pile != state.PlayPile, "stalled " + c.Id);
        }

        var core = Material<GuiLianGu>();
        var aux = Material<GuiHuoGu>(true);
        var vital = Material<HunGu>();
        var ledger = await RelicCmd.Obtain<SoulLedger>(player);
        ledger.Sessions = 6; // also the maximum of the previous release
        selector.PrepareToSelect(new[] { 0 });
        combat = await CombatSmokeCheck.EnterEncounter<MockEliteEncounter>(run);
        var recipe = player.GetRelic<RecipeYanDi>();
        Check(ledger.Inherited && recipe != null && player.GetRelic<YouHunZhenChuan>() != null && SoulPower.Current(body) == 3,
            "existing 6-point save did not receive the craftable recipe");
        var trial = player.PlayerCombatState!.Hand.Cards.OfType<YanDi>().Single();
        Check(trial.DeckVersion == null && !trial.IsUpgraded && trial.Keywords.Contains(CardKeyword.Exhaust) &&
            trial.EnergyCost.GetResolved() == 2 && !player.ToSerializable().Deck.Any(c => c.Id == trial.Id),
            "Yama trial changed cost or leaked into the save before crafting");
        Check(ExtensionRecipeCraftSystem.GetCraftableRecipes(player).Single() == recipe, "wrong recipe offered");
        selector.PrepareToSelect(new[] { 0 });
        selector.PrepareToSelect(new[] { 0 });
        selector.PrepareToSelect(new[] { 0 });
        var health = body.CurrentHp;
        Check(await ExtensionRecipeCraftSystem.TryCraft(player) && recipe!.IsCrafted && player.Deck.Cards.OfType<YanDi>().Count() == 1 &&
            player.Deck.Cards.Contains(vital) && !player.Deck.Cards.Contains(core) && !player.Deck.Cards.Contains(aux) && body.CurrentHp == health,
            "Yama craft: incorrect deck or vital removal penalty");
        Check(!await ExtensionRecipeCraftSystem.TryCraft(player), "duplicate recipe");
        var priorEnergy = player.PlayerCombatState!.Energy;
        selector.PrepareToSelect(new[] { 0 });
        await Play<YanDi>(trial);
        Check(player.PlayerCombatState.Energy == priorEnergy - 1 && body.HasPower<YamaPower>() &&
            trial.Pile?.Type == PileType.Exhaust, "Yama trial, destination or inheritance energy refund");
        await Play<HunYa>();
        Check(player.PlayerCombatState.Energy == priorEnergy - 2, "inheritance refunded twice");
        await Play<LingChiGu>();
        await CombatSmokeCheck.NextPlayerTurn(player, combat);
        Check(ledger.Sessions == 8 && ledger.SettledThisCombat && player.Relics.OfType<ExtensionRecipeRelicBase>().Count() == 1,
            "elite progression or duplicate inheritance");
        GD.Print("[CombatCheck] Realm: inherited craftable Yama, two materials consumed, Vital safe, first move refund and elite +2 passed");

        ledger.Sessions = 10;
        selector.PrepareToSelect(new[] { 0 });
        combat = await CombatSmokeCheck.EnterEncounter<MockMonsterEncounter>(run);
        var crafted = player.PlayerCombatState!.AllCards.OfType<YanDi>().Single();
        Check(crafted.DeckVersion is YanDi && !crafted.Keywords.Contains(CardKeyword.Exhaust), "trial repeated or modified crafted Yama");
        Check(SoulPower.Current(body) == 4 && SoulPower.Capacity(body) == 7 && ledger.Legacy == 1 &&
            body.GetPower<JianDaoDaoHenPower>()?.Amount == 2, "million-man milestone");
        // Upgrade the actual deck copy to respect the parent mod's uniqueness rule.
        var ninth = player.PlayerCombatState!.AllCards.OfType<HunGu>().Single();
        for (int i = 0; i < 8 && ninth.Rank < 9; i++) { ninth.UpgradeInternal(silent:true); ninth.FinalizeUpgradeInternal(); }
        Check(ninth.Rank == 9, "failed to reach rank nine");
        if (ninth.Pile?.Type != PileType.Hand) await CardPileCmd.Add(ninth, PileType.Hand, skipVisuals: true);
        var (cost, stars) = await ninth.SpendResources();
        await ninth.OnPlayWrapper(context, null, false, new ResourceInfo { EnergySpent = cost, EnergyValue = cost,
            StarsSpent = stars, StarValue = stars }, skipCardPileVisuals:true);
        Check(body.GetPower<JianDaoDaoHenPower>()?.Amount == 4, "ninth rank did not echo legacy");
        ledger.Legacy = 0;
        selector.PrepareToSelect(new[] { 1 });
        combat = await CombatSmokeCheck.EnterEncounter<MockMonsterEncounter>(run);
        Check(ledger.Legacy == 2 && body.GetPower<ZhiDaoDaoHenPower>()?.Amount == 1, "wisdom legacy");
        ledger.Legacy = 0;
        selector.PrepareToSelect(new[] { 2 });
        ledger.Sessions = 14;
        combat = await CombatSmokeCheck.EnterEncounter<MockBossEncounter>(run);
        Check(ledger.Legacy == 3 && body.GetPower<JinDaoDaoHenPower>()?.Amount == 2, "metal legacy");
        GD.Print("[CombatCheck] Realm: sword, wisdom, metal and rank 9 reunion passed");
        await Play<LingChiGu>();
        selector.PrepareToSelect(new[] { 0 });
        await CombatSmokeCheck.NextPlayerTurn(player, combat);
        Check(ledger.Sessions == 15, "breakthrough cap");
        if (ledger.SoulForm == 0) combat = await CombatSmokeCheck.EnterEncounter<MockMonsterEncounter>(run);
        Check(ledger.SoulForm == 1 && body.HasPower<HumanSoulPower>() && !body.HasPower<DesolateSoulPower>(), "human choice");
        var start = body.Block;
        int DrawCount() => CombatManager.Instance.History.Entries.OfType<CardDrawnEntry>().Count();
        var draws = DrawCount();
        await Play<GuiHuoGu>();
        await Play<GuiHuoGu>();
        Check(body.Block == start + 8 && DrawCount() == draws + 1,
            $"human once per turn: block {body.Block - start} draws {DrawCount() - draws}");
        var info = JsonSerializationUtility.GetTypeInfo<SerializablePlayer>();
        var saved = JsonSerializer.Deserialize(JsonSerializer.Serialize(player.ToSerializable(), info), info)!;
        player.SyncWithSerializedPlayer(saved);
        Check(Ledger() is { Sessions: 15, Inherited: true, Legacy: 3, SoulForm: 1 } && player.GetRelic<RecipeYanDi>()!.IsCrafted,
            "form, progression or recipe lost on save");
        var pathText = Ledger().DynamicDescription.GetFormattedText();
        Check(pathText.Contains(ModelDb.Card<QinBaiShengFenHun>().Title) && pathText.Contains(ModelDb.Card<RenHunGuShou>().Title) &&
            !pathText.Contains('{'), "missing chosen path after save: " + pathText);
        combat = await CombatSmokeCheck.EnterEncounter<MockMonsterEncounter>(run);
        Check(body.HasPower<HumanSoulPower>() && SoulPower.Current(body) == 5 && SoulPower.Capacity(body) == 8 &&
            player.Relics.OfType<ExtensionRecipeRelicBase>().Count() == 1, "restore human without another choice");
        // Fork the same temporary player at the pre-choice boundary; never offer a respec in game.
        Ledger().SoulForm = 0;
        selector.PrepareToSelect(new[] { 1 });
        combat = await CombatSmokeCheck.EnterEncounter<MockMonsterEncounter>(run);
        Check(Ledger().SoulForm == 2 && body.HasPower<DesolateSoulPower>() && !body.HasPower<HumanSoulPower>(), "desolate choice");
        var other = await CreatureCmd.Add<BigDummy>(combat);
        var hp = other.CurrentHp;
        await Play<Gu.YueGuangGu>();
        await Play<Gu.YueGuangGu>();
        Check(other.CurrentHp == hp && SoulPower.Current(body) == 5, "first attack preempted a manual burn");
        await CombatSmokeCheck.NextPlayerTurn(player, combat);
        Check(other.CurrentHp == hp - 12 && SoulPower.Current(body) == 3, "desolate end-turn payment");
        await Play<Gu.YueGuangGu>();
        await CombatSmokeCheck.NextPlayerTurn(player, combat);
        Check(other.CurrentHp == hp - 24 && SoulPower.Current(body) == 1, "desolate next turn");
        await Play<Gu.YueGuangGu>();
        await CombatSmokeCheck.NextPlayerTurn(player, combat);
        Check(other.CurrentHp == hp - 24 && SoulPower.Current(body) == 1, "unpaid desolate trigger");
        Check(!player.Deck.Cards.Any(c => c is SoulOrder or SoulDestiny), "selection leaked into deck");
        GD.Print("[CombatCheck] Realm: 10/15 milestones, mutually exclusive forms, turn limits and saved choices passed");

        await RelicCmd.Obtain<DangHunShan>(player);
        await RelicCmd.Obtain<MiHunHu>(player);
        await RelicCmd.Obtain<HunHe>(player);
        combat = await CombatSmokeCheck.EnterEncounter<MockMonsterEncounter>(run);
        var pcs = player.PlayerCombatState!;
        var initial = pcs.Energy;
        var firstBlock = body.Block;
        await Play<LingChiGu>();
        Check(pcs.AllCards.OfType<DanShiGu>().Count() == 1 && pcs.Energy == initial && body.Block == firstBlock + 5,
            "mountain or lake");
        await Play<GuiHuoGu>();
        await Play<GuiHuoGu>();
        Check(body.GetPower<SoulBeastPower>()?.Amount == 1 && pcs.AllCards.OfType<DanShiGu>().Count() == 1,
            "core or duplicate mountain");
        GD.Print("[CombatCheck] Realm: Dang Hun Mountain, Bewitching Lake, Soul Core and True Inheritance passed");
    }
}
#endif
