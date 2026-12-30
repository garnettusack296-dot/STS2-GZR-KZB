#if COMBAT_CHECK
using System.Text.Json;
using Godot;
using GZR_KZB.Cards;
using GZR_KZB.Powers;
using GZR_KZB.Relics;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Combat.History.Entries;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Encounters.Mocks;
using MegaCrit.Sts2.Core.Models.Monsters;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Saves.Runs;
using MegaCrit.Sts2.Core.TestSupport;
using MegaCrit.Sts2.Core.ValueProps;
using Strike = MegaCrit.Sts2.Core.Models.Cards.StrikeIronclad;

namespace GZR_KZB.Core;

internal sealed class SoulSmokeCheck(Player player, CombatState combat)
{
    private readonly ThrowingPlayerChoiceContext _context = new();
    private Creature Body => player.Creature;
    private int Souls => SoulPower.Current(Body);
    private SoulLedger Ledger => player.GetRelic<SoulLedger>()!;

    private static void Require(bool ok, string reason)
    {
        if (!ok) throw new InvalidOperationException("Soul: " + reason);
    }

    private async Task Play(CardModel card, Creature? target = null, int upgrades = 0)
    {
        var state = player.PlayerCombatState!;
        foreach (var spare in state.Hand.Cards.Where(c => c != card).Skip(5).ToArray())
            await CardPileCmd.Add(spare, PileType.Draw, skipVisuals: true);
        for (int i = 0; i < upgrades; i++) { card.UpgradeInternal(silent: true); card.FinalizeUpgradeInternal(); }
        if (card.Pile != state.Hand) await CardPileCmd.Add(card, PileType.Hand, skipVisuals: true);
        Require(card.Pile == state.Hand && card.CanPlayTargeting(target), $"Cannot play {card.Id} from {card.Pile?.Type} with {state.Energy} energy");
        var (energy, stars) = await card.SpendResources();
        var paid = new ResourceInfo { EnergySpent = energy, EnergyValue = energy, StarsSpent = stars, StarValue = stars };
        await card.OnPlayWrapper(_context, target, false, paid, skipCardPileVisuals: true).WaitAsync(TimeSpan.FromSeconds(3));
        Require(card.Pile?.Type != PileType.Play, "Stalled " + card.Id);
    }

    private Task Play<T>(Creature? target = null, int upgrades = 0) where T : CardModel =>
        Play(combat.CreateCard<T>(player), target, upgrades);

    private async Task CheckCrush<T>(Creature enemy, int expected) where T : CardModel
    {
        var card = combat.CreateCard<T>(player);
        var souls = Souls;
        var hp = enemy.CurrentHp;
        await CardPileCmd.Add(card, PileType.Hand, skipVisuals: true);
        for (var i = 0; i < 4; i++)
        {
            card.UpdateDynamicVarPreview(CardPreviewMode.Normal, i % 2 == 0 ? null : enemy, card.DynamicVars);
            var hit = card.DynamicVars.Damage.PreviewValue;
            Require((int)hit == expected && Souls == souls, $"{card.Id} at {souls}: preview {i} was {hit}, expected {expected}");
        }
        await Play(card, enemy);
        Require(hp - enemy.CurrentHp == expected && Souls == souls,
            $"{card.Id} at {souls}: dealt {hp - enemy.CurrentHp}, expected {expected}, remaining Soul {Souls}");
    }

    internal async Task Run(RunState run)
    {
        if (ModSettingsPage.ResolvePath("enslavement") is { } command)
        {
            var wolf = ModelDb.Card<LangHunGu>();
            Require(MainDaoResonanceSystem.GetCandidates(player, [wolf, wolf, wolf], [command], []).Count == 0,
                "three copies of one dual-tagged card must not trigger forced resonance");
            var pool = player.Character.CardPool.AllCards;
            var legal = MainDaoResonanceSystem.GetCandidates(player, pool, [command], []);
            Require(legal.All(c => c is not AbstractBenMingGuCard), "vital leaked into resonance");
#if !MY_GUZHENREN
            Require(legal.DistinctBy(c => c.Id).Count() == 4, "original wolf reward coverage");
#else
            Require(legal.Count == 0, "isolated Kai Wolf Soul forced into rewards");
#endif
        }
        var enemy = combat.Enemies.Single();
        var hp = enemy.CurrentHp;
        int Draws() => CombatManager.Instance.History.Entries.OfType<CardDrawnEntry>().Count();
        Require(SoulPower.Threshold(Body) == 3 && Souls == 0 && SoulPower.Capacity(Body) == 6, "initial state");
        await Play<HunGu>();
        Require(Souls == 3 && SoulPower.Capacity(Body) == 7 && SoulPower.Pressure(Body), "rank one");
        await CreatureCmd.GainBlock(enemy, 20, ValueProp.Unpowered, null);
        var eye = player.PlayerCombatState!.Hand.Cards.OfType<MuJiGu>().Single();
        var energy = player.PlayerCombatState.Energy;
        Require(eye.EnergyCost.GetResolved() == 0 && combat.CreateCard<MuJiGu>(player).EnergyCost.GetResolved() == 1,
            "Eye discount must only apply to the generated card");
        await Play(eye, enemy);
        Require(hp - enemy.CurrentHp == 12 && enemy.Block == 20 && Souls == 3 && player.PlayerCombatState.Energy == energy &&
            eye.EnergyCost.GetResolved() == 1, "pressure must pierce for free exactly once");
        var beforeGuts = Draws();
        await Play<DanShiGu>();
        Require(Souls == 7 && Draws() == beforeGuts + 1, "Guts must replace itself");
        var cleanse = combat.CreateCard<JingHunGu>(player);
        await Play(cleanse);
        Require(Souls == 4 && Ledger.Pending && Ledger.Sessions == 0, "first refinement");
        // Replay the physical card, not a new copy forbidden by immortal uniqueness.
        await Play(cleanse);
        Require(Souls == 4, "pending refinement spent twice");
        var draws = Draws();
        await CombatSmokeCheck.NextPlayerTurn(player, combat);
        Require(Souls == 7 && SoulPower.Capacity(Body) == 8 && !Body.HasPower<SoulRefinePower>() &&
            Ledger.Sessions == 1 && !Ledger.Pending && Draws() >= draws + 6, $"settle: {Souls}, {Ledger.Sessions}, drew {Draws() - draws}");
        await Play(cleanse);
        await CombatSmokeCheck.NextPlayerTurn(player, combat);
        Require(Ledger.Sessions == 1 && Souls == 7, "farmable progression or missing Soul refund");
        var info = JsonSerializationUtility.GetTypeInfo<SerializablePlayer>();
        var saved = JsonSerializer.Deserialize(JsonSerializer.Serialize(player.ToSerializable(), info), info)!;
        var before = Ledger;
        player.SyncWithSerializedPlayer(saved);
        Require(before != Ledger && Ledger.Sessions == 1 && Ledger.SettledThisCombat, "ledger save/load");
        GD.Print("[CombatCheck] Soul: paid opening, pressure, refine, extra draw, once-per-room and save round trip passed");

        combat = await CombatSmokeCheck.EnterEncounter<MockEliteEncounter>(run);
        Require(Souls == 1 && SoulPower.Threshold(Body) == 5 && !Ledger.SettledThisCombat, "elite carry");
        await Play<DanShiGu>();
        Require(Souls == 5 && SoulPower.Pressure(Body), "build before pressure");
        await Play<GuiJiaoGu>();
        Require(Souls == 5 && combat.Enemies.All(c => c.HasPower<WeakPower>()), "pressure wail");
        enemy = combat.Enemies.First();
        hp = enemy.CurrentHp;
        var howl = combat.CreateCard<HunXiaoGu>(player);
        await Play(howl);
        Require(Souls == 2 && hp - enemy.CurrentHp == 17 && !SoulPower.Pressure(Body), "burn and release pressure");
        await PlayerCmd.GainEnergy(2, player);
        hp = enemy.CurrentHp;
        await Play(howl);
        Require(Souls == 2 && hp - enemy.CurrentHp == 7, "insufficient Soul");
        await Play<GuiJiaoGu>();
        Require(Souls == 3, "wail must add Soul below the pressure threshold");
        await Play<DanShiGu>(upgrades: 1);
        Require(Souls == 6, "base cap");
        await PlayerCmd.GainEnergy(1, player);
        await CheckCrush<StartKnock>(enemy, 8); // 7 × 1.2, Elite threshold 5
        await Play<JingHunGu>();
        await Ledger.AfterCombatVictory((CombatRoom)run.CurrentRoom!);
        Require(Ledger.Sessions == 2 && !Ledger.Pending, "early victory settlement");
        GD.Print("[CombatCheck] Soul: elite 5, wail, burn 17/7, carry and victory settlement passed");

        combat = await CombatSmokeCheck.EnterEncounter<MockMonsterEncounter>(run);
        enemy = combat.Enemies.Single();
        await Play<LingChiGu>(enemy);
        var choice = new TestCardSelector();
        var burst = combat.CreateCard<HunXiaoGu>(player);
        hp = enemy.CurrentHp;
        using (CardSelectorStack.SetTestSelector(choice))
        {
            choice.PrepareToSelect(Array.Empty<int>());
            await Play(burst);
            Require(Ledger.Pending && Body.HasPower<SoulRefinePower>() && enemy.CurrentHp == hp - 7, "declining broke refinement");
            choice.PrepareToSelect(new[] { 0 });
            await Play(burst);
            Require(!Ledger.Pending && !Body.HasPower<SoulRefinePower>() && Souls == 1 && enemy.CurrentHp == hp - 24,
                "break seal did not spend the reserved Soul");
        }
        await CombatSmokeCheck.NextPlayerTurn(player, combat);
        await Ledger.AfterCombatVictory((CombatRoom)run.CurrentRoom!);
        Require(Ledger.Sessions == 2 && Souls == 1, "refunded broken seal");
        GD.Print("[CombatCheck] Soul: skip protects training; emergency burn gives no refund, no victory progress");

        combat = await CombatSmokeCheck.EnterEncounter<MockBossEncounter>(run);
        Require(Souls == 1 && SoulPower.Threshold(Body) == 7, "Boss carry");
        await Play<HunGu>(upgrades: 8);
        Require(Souls == 6 && !SoulPower.Pressure(Body) && Body.GetPower<SplitSoulPower>()?.Amount == 9, "ninth rank");
        var unusedEye = player.PlayerCombatState!.Hand.Cards.OfType<MuJiGu>().Single();
        var extra = await CreatureCmd.Add<BigDummy>(combat);
        enemy = combat.Enemies.First();
        hp = extra.CurrentHp;
        await Play<Strike>(enemy);
        await Play<Strike>(enemy);
        Require(Souls == 7 && hp - extra.CurrentHp == 5 && SoulPower.Pressure(Body), "ninth rank echo limit");
        await CombatSmokeCheck.NextPlayerTurn(player, combat);
        Require(unusedEye.EnergyCost.GetResolved() == 1, "unused free Eye survived the end of turn");
        await Play<Strike>(enemy);
        Require(hp - extra.CurrentHp == 10, "next turn echo");
        await SoulMarkPower.Gain(_context, Body, 20, null);
        await SoulPower.Gain(_context, Body, 20, null);
        Require(Souls == 12 && Body.GetPower<SoulMarkPower>()?.Amount == 6 && Body.GetPower<SoulPower>()?.Amount == 12, "hard cap");
        await CheckCrush<StartKnock>(extra, 14);
        GD.Print("[CombatCheck] Soul: Boss 7, ninth-rank echoes and capacity 12 passed");

        foreach (var rank in new[] { 6, 7 })
        {
            combat = await CombatSmokeCheck.EnterEncounter<MockMonsterEncounter>(run);
            enemy = combat.Enemies.Single();
            extra = await CreatureCmd.Add<BigDummy>(combat);
            await CreatureCmd.SetCurrentHp(extra, 20);
            await Play<HunGu>(upgrades: rank - 1);
            await Play<Strike>(enemy);
            Require(Souls == 7 && extra.CurrentHp == (rank == 6 ? 20 : 16), $"rank {rank} devour and split");
        }
        GD.Print("[CombatCheck] Soul: rank 6 devour, rank 7 lowest-target pursuit and sparse pools passed");

        combat = await CombatSmokeCheck.EnterEncounter<MockMonsterEncounter>(run);
        enemy = combat.Enemies.Single();
        await PlayerCmd.GainEnergy(6, player);
        await PowerCmd.Apply<StrengthPower>(_context, Body, 3, Body, null);
        await SoulMarkPower.Gain(_context, Body, 6, null);
        await SoulPower.Gain(_context, Body, 3 - Souls, null);
        Require(Souls == 3, "ordinary pressure setup");
        // (7 + 3 Strength) × 1.0, 1.2, ... 2.0. The sixth surplus Soul cannot raise the cap.
        foreach (int hit in new[] { 10, 12, 14, 16, 18, 20, 20 })
        {
            await CheckCrush<StartKnock>(enemy, hit);
            if (Souls < 9) await SoulPower.Gain(_context, Body, 1, null);
        }
        await CheckCrush<Strike>(enemy, 9);
        var soul = Body.GetPower<SoulPower>()!;
        var attack = combat.CreateCard<StartKnock>(player);
        var skill = combat.CreateCard<StartShield>(player);
        await CardPileCmd.Add(attack, PileType.Hand, skipVisuals: true);
        await CardPileCmd.Add(skill, PileType.Hand, skipVisuals: true);
        Require(soul.ModifyDamageMultiplicative(enemy, 7, ValueProp.Move, Body, attack, null) == 2m &&
            soul.ModifyDamageMultiplicative(enemy, 7, ValueProp.Move | ValueProp.Unpowered, Body, attack, null) == 1m &&
            soul.ModifyDamageMultiplicative(enemy, 7, ValueProp.Move, Body, skill, null) == 1m &&
            soul.ModifyDamageMultiplicative(enemy, 7, ValueProp.Move, enemy, attack, null) == 1m,
            "Soul Crush must exclude fixed damage, skills and other dealers");
        GD.Print("[CombatCheck] Soul Crush: room thresholds, previews, paid hits 10/12/14/16/18/20/20, off-path 9 and exclusions passed");

        combat = await CombatSmokeCheck.EnterEncounter<MockMonsterEncounter>(run);
        await Play<LangHunGu>();
        Require(Souls == 3, "wolf soul without enslavement");
#if MY_GUZHENREN
        if (ParentMod.FindType("Cards.NuLiGu") is { } native)
        {
            var model = ModelDb.AllCards.Single(c => c.GetType() == native);
            var deck = player.RunState.CreateCard(model, player);
            player.Deck.AddInternal(deck, silent: true);
            enemy = combat.Enemies.Single();
            var untouched = await CreatureCmd.Add<BigDummy>(combat);
            int Marks(Creature c) => c.Powers.FirstOrDefault(p => p.GetType() == ParentMod.FindType("Powers.NuYiPower"))?.Amount ?? 0;
            Require(Marks(enemy) == 0, "Wolf Soul created an enslavement mark");
            await Play(combat.CreateCard(model, player), enemy);
            Require(Marks(enemy) == 3, "native rank 1 changed");
            await Play<LangHunGu>();
            Require(Marks(enemy) == 6 && Marks(untouched) == 0 && Souls == 5, "Kai native enslavement interaction");
            GD.Print("[CombatCheck] Kai: only native enslavement, marked 3 -> 6, unmarked 0");
        }
#else
        Require(Body.GetPower<WolfPackPower>()?.Amount == 1, "Wolf Soul missing rally");
        combat = await CombatSmokeCheck.EnterEncounter<MockMonsterEncounter>(run);
        await WolfSmokeCheck.Run(player, combat);
#endif
    }
}
#endif
