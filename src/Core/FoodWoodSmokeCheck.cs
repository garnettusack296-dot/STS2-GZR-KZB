#if COMBAT_CHECK
using System.Text.Json;
using Godot;
using GZR_KZB.Cards;
using GZR_KZB.Powers;
using GZR_KZB.Relics;
using GZR_KZB.Shazhao;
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
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Saves.Runs;

namespace GZR_KZB.Core;

// Real room hooks, paid card plays and the game's player-save JSON, all in a disposable run.
internal sealed class FoodWoodSmokeCheck(Player player, CombatState combat)
{
    private readonly ThrowingPlayerChoiceContext _context = new();
    private Creature Owner => player.Creature;
    private int Energy => player.PlayerCombatState!.Energy;
    private int Amount<T>() where T : PowerModel => Owner.GetPower<T>()?.Amount ?? 0;
    private static int Draws() => CombatManager.Instance.History.Entries.OfType<CardDrawnEntry>().Count();
    private int Spring => Amount<HuiChunPower>();
    private ShiDaoDiYun Ledger => player.Relics.OfType<ShiDaoDiYun>().Single();

    private static void Require(bool ok, string detail)
    {
        if (!ok) throw new InvalidOperationException(detail);
    }

    private async Task Play<T>(Creature? target = null, bool plus = false) where T : CardModel
    {
        var hand = PileType.Hand.GetPile(player);
        foreach (var extra in hand.Cards.Skip(5).ToArray())
            await CardPileCmd.Add(extra, PileType.Draw, skipVisuals: true);
        var card = combat.CreateCard<T>(player);
        if (plus) { card.UpgradeInternal(silent: true); card.FinalizeUpgradeInternal(); }
        await CardPileCmd.Add(card, hand, skipVisuals: true);
        Require(card.Pile == hand && card.CanPlayTargeting(target), $"Cannot play {card.Id} with {Energy} energy");
        var (energy, stars) = await card.SpendResources();
        var paid = new ResourceInfo { EnergySpent = energy, EnergyValue = energy, StarsSpent = stars, StarValue = stars };
        await card.OnPlayWrapper(_context, target, false, paid, skipCardPileVisuals: true).WaitAsync(TimeSpan.FromSeconds(3));
        // The game stops moving cards to combat piles once the last enemy has died.
        if (combat.Enemies.Any(e => e.IsAlive))
            Require(card.Pile?.Type != PileType.Play, "Stalled " + card.Id);
    }

    private async Task<Creature> ExtraTarget(int hp)
    {
        var creature = await CreatureCmd.Add<BigDummy>(combat);
        await CreatureCmd.SetCurrentHp(creature, hp);
        return creature;
    }

    internal async Task Feast(RunState run)
    {
        var start = Owner.MaxHp;
        void CheckLedger(int meals, int hp, (int points, int parts) might, (int points, int parts) agility, string step)
        {
            var ledger = Ledger;
            Require(ledger.Meals == meals && ledger.HealthGained == hp && Owner.MaxHp == start + hp &&
                (ledger.Might, ledger.MightParts) == might && (ledger.Agility, ledger.AgilityParts) == agility,
                $"{step}: {ledger.Meals} meals, +{ledger.HealthGained} HP, " +
                $"Might {ledger.Might}+{ledger.MightParts}/3, Agility {ledger.Agility}+{ledger.AgilityParts}/3");
        }
        void CheckStats(int strength, int dexterity, string step) =>
            Require(Amount<StrengthPower>() == strength && Amount<DexterityPower>() == dexterity,
                $"{step}: Strength {Amount<StrengthPower>()}, Dexterity {Amount<DexterityPower>()}");
        bool OnlyTaste() => PileType.Hand.GetPile(player).Cards.Count(c => c is PinChang) == 1 &&
            !PileType.Hand.GetPile(player).Cards.Any(c => c is ChiKu or ChiKui or ChiJi);

        var survivor = combat.Enemies.Single();
        await Play<ChiKu>(survivor);
        Require(survivor.IsAlive && Owner.MaxHp == start && player.GetRelic<ShiDaoDiYun>() == null, "Nonlethal Bitter gave a meal");
        var minion = await ExtraTarget(1);
        await PowerCmd.Apply<MinionPower>(_context, minion, 1, minion, null);
        await Play<ChiKui>(minion);
        Require(minion.IsDead && Owner.MaxHp == start && player.GetRelic<ShiDaoDiYun>() == null, "Minion gave a meal");
        var beforeWine = Energy;
        await Play<QiXiangJiuChong>();
        Require(OnlyTaste() && Energy == beforeWine + 1 && Amount<VigorPower>() == 5 && Amount<ShiDaoDaoHenPower>() == 1,
            "Seven Aromas must give Taste, 1 energy, 5 Vigor and 1 Food mark, not a finisher");
        Require(ModelDb.Card<ChiKu>().Keywords.Contains(CardKeyword.Retain), "Bitter cannot wait");
        await Play<ChiKu>(await ExtraTarget(16));
        CheckLedger(1, 1, (0, 1), (0, 0), "Normal Bitter with Vigor");
        await Play<ChiJi>(await ExtraTarget(1));
        CheckLedger(2, 3, (0, 1), (0, 1), "Two different finishers in one ordinary fight");
        Require(Amount<YunDaoDaoHenPower>() == 3, "Chicken luck marks");
        CheckStats(0, 0, "First room");

        combat = await CombatSmokeCheck.EnterEncounter<MockMonsterEncounter>(run);
        CheckStats(0, 0, "One part must not grant stats");
        await Play<ChiKu>(await ExtraTarget(11));
        await Play<ChiJi>(await ExtraTarget(1));
        CheckLedger(4, 6, (0, 2), (0, 2), "Second ordinary fight");

        combat = await CombatSmokeCheck.EnterEncounter<MockEliteEncounter>(run);
        CheckStats(0, 0, "Two parts must not grant stats");
        await Play<ChiKu>(await ExtraTarget(15), plus: true);
        CheckLedger(5, 8, (1, 0), (0, 2), "Upgraded Bitter carries only Might");
        await Play<ChiJi>(await ExtraTarget(1));
        CheckLedger(6, 10, (1, 0), (1, 0), "Third fight");
        CheckStats(0, 0, "Third parts must wait until the next encounter");
        combat = await CombatSmokeCheck.EnterEncounter<MockBossEncounter>(run);
        CheckStats(1, 1, "Three parts each");
        GD.Print("[CombatCheck] Feast: 3 fights, 6 meals, +10 HP; first +1/+1 in fight 4; survivor and Minion excluded");

        var boss = await ExtraTarget(19);
        await PowerCmd.Apply<WeakPower>(_context, boss, 1, Owner, null);
        var beforeBox = Energy;
        var drawn = Draws();
        await Play<JinXiuShiHeGu>();
        Require(OnlyTaste() && Draws() == drawn + 2 && Energy == beforeBox - 1 + 2 &&
            ModelDb.Card<JinXiuShiHeGu>().Keywords.Contains(CardKeyword.Retain), "Retained box: Taste, draw 2, refund 2");
        await Play<ChiKui>(boss);
        Require(boss.IsDead, "Weak target must take both hits");
        CheckLedger(7, 11, (1, 0), (1, 1), "Two hits must give just one meal");
        await Play<ChiKu>(await ExtraTarget(1));
        await Play<ChiKui>(await ExtraTarget(1));
        CheckLedger(9, 13, (1, 1), (1, 2), "Separate remainders before saving");

        var info = JsonSerializationUtility.GetTypeInfo<SerializablePlayer>();
        var json = JsonSerializer.Serialize(player.ToSerializable(), info);
        var save = JsonSerializer.Deserialize(json, info)!;
        var old = Ledger;
        player.SyncWithSerializedPlayer(save);
        Require(old != Ledger && Ledger.DisplayAmount == 9 && !Ledger.DynamicDescription.GetFormattedText().Contains('{'), "Save round trip");
        CheckLedger(9, 13, (1, 1), (1, 2), "Player JSON round trip");
        // The old ledger persisted whole points, not parts. Load it independently of the live run.
        var legacy = Ledger.ToSerializable();
        legacy.Props = new SavedProperties
        {
            ints = [new("Meals", 7), new("HealthGained", 15), new("Might", 5), new("Agility", 4)],
            bools = [new("FedThisCombat", true)]
        };
        Require(RelicModel.FromSerializable(legacy) is ShiDaoDiYun
            { Meals: 7, HealthGained: 15, Might: 5, Agility: 4, MightParts: 0, AgilityParts: 0 }, "Legacy points must not be divided");
        new SavedProperties { bools = [new("FedThisCombat", true)] }.Fill(Ledger);
        await Play<ChiKu>(await ExtraTarget(1));
        CheckLedger(10, 14, (1, 2), (1, 2), "Feast again in the same room after restore");
        Require(Player.CreateForNewRun<FangYuanCharacter>(player.UnlockState, 2).GetRelic<ShiDaoDiYun>() == null, "Leaked to another player");
        GD.Print("[CombatCheck] Feast: two hits = 1 meal, JSON preserved 1/3 and 2/3; legacy +5/+4, isolated owner passed");

        combat = await CombatSmokeCheck.EnterEncounter<MockMonsterEncounter>(run);
        CheckStats(1, 1, "Loaded stats");
        var victims = new[] { await ExtraTarget(1), await ExtraTarget(2), await ExtraTarget(3) };
        var extraMinion = await ExtraTarget(1);
        await PowerCmd.Apply<MinionPower>(_context, extraMinion, 1, extraMinion, null);
        await Play<TunShiTianDi>();
        Require(victims.All(c => c.IsDead) && extraMinion.IsDead, "Ordinary sweep missed targets");
        CheckLedger(13, 23, (2, 2), (2, 2), "Ordinary sweep: 3 meals, ignore Minion, carry and keep two parts");
        CheckStats(1, 1, "Sweep stats must wait for the next room");

        combat = await CombatSmokeCheck.EnterEncounter<MockEliteEncounter>(run);
        CheckStats(2, 2, "Ordinary sweep carried forward");
        var beforeEyes = Energy;
        await Play<JiuYanJiuChong>();
        Require(Energy == beforeEyes - 1 && Amount<ShiDaoDaoHenPower>() == 2 && Amount<AftertastePower>() == 1 &&
            Amount<EnergyNextTurnPower>() == 0, "Nine Eyes: 2 Food marks and Aftertaste only");
        CheckStats(2, 2, "Nine Eyes must not grant Strength");
        var a = await ExtraTarget(1);
        var b = await ExtraTarget(1);
        await Play<TunShiTianDi>();
        Require(a.IsDead && b.IsDead, "Elite sweep missed targets");
        CheckLedger(15, 29, (3, 1), (3, 1), "Elite sweep: 2 parts plus 2 kills leave 1 part each");
        combat = await CombatSmokeCheck.EnterEncounter<MockMonsterEncounter>(run);
        CheckStats(3, 3, "Elite sweep carried forward");
        await Play<TunShiTianDi>();
        CheckLedger(15, 29, (3, 1), (3, 1), "Nonlethal sweep");
        await Play<ChiKu>(await ExtraTarget(1));
        CheckLedger(16, 30, (3, 2), (3, 1), "Late normal meal");
        combat = await CombatSmokeCheck.EnterEncounter<MockMonsterEncounter>(run);
        for (var i = 0; i < 3; ++i) await ExtraTarget(1);
        await Play<TunShiTianDi>();
        CheckLedger(19, 39, (4, 2), (4, 1), "Late sweep must not clip points or mix remainders");
        combat = await CombatSmokeCheck.EnterEncounter<MockEliteEncounter>(run);
        CheckStats(4, 4, "Late combat clipped foundation");
        var last = combat.Enemies.Single();
        await CreatureCmd.SetCurrentHp(last, 1);
        await Play<ChiJi>(last);
        Require(last.IsDead, "Final enemy survived");
        CheckLedger(20, 41, (4, 2), (4, 2), "Last enemy meal");
        GD.Print("[CombatCheck] Feast: 9 rooms, 20 meals, +41 Max HP, +4/+4 with 2/3 each; final kill passed");
    }

    internal async Task Renewal()
    {
        // Flower Bud can be retained; Play may move surplus cards to Draw before staging a test card.
        var hp = Owner.MaxHp - 35;
        await CreatureCmd.SetCurrentHp(Owner, hp);
        var beforeGrass = Draws();
        await Play<SanBuFangCaoGu>();
        Require(Owner.CurrentHp == hp && Energy == 3 && Spring == 1 && Draws() == beforeGrass + 1,
            "Grass must speed up play without directly healing");
        await Play<MuBenGu>();
        Require(Spring == 3 && Amount<MuDaoDaoHenPower>() == 2, "Wood marks or duration");
        await Play<JiaoLeiTuDouGu>();
        Require(Energy == 2 && Spring == 3 && Amount<ThunderMinePower>() == 10, "Mine refund");
        await Play<HuaBaoGu>();
        for (var turn = 1; turn <= 4; turn++)
        {
            await CombatSmokeCheck.NextPlayerTurn(player, combat);
            var expectedHp = hp + 3 * Math.Min(turn, 3); // 2 + round(2 * 30%) from the parent.
            GD.Print($"[CombatCheck] renewal {turn}: E={Energy}, HP={Owner.CurrentHp}, expected={expectedHp}, remaining={Spring}");
            Require(Spring == Math.Max(3 - turn, 0) && Owner.CurrentHp == expectedHp &&
                Energy == (turn == 1 ? 5 : turn <= 3 ? 4 : 3), "Renewal duration, marks, or reset timing");
        }
        await Play<JiaoLeiTuDouGu>();
        Require(Energy == 2 && Spring == 0, "Refund after expiry");
        player.AddRelicInternal(ModelDb.Relic<BaoLianZi>().ToMutable(), silent: true);
        await Play<TianYuanBaoHuangLian>();
        Require(Energy == 3 && Spring == 2, "Lotus + seed");
        await Play<GuMuQiuLong>();
        Require(Spring == 4 && Energy == 1 && PileType.Exhaust.GetPile(player).Cards.OfType<GuMuQiuLong>().Any(), "Prison, one seed per combat");
        await CreatureCmd.SetCurrentHp(Owner, Owner.MaxHp);
        await CombatSmokeCheck.NextPlayerTurn(player, combat);
        Require(Owner.CurrentHp == Owner.MaxHp && Energy == 4 && Spring == 3, "Full HP still grants energy");
        var target = combat.Enemies.Single();
        await CreatureCmd.SetCurrentHp(target, 28);
        var beforeVine = Draws();
        await Play<QingTengGu>(target);
        Require(Draws() == beforeVine + 1 && target.CurrentHp == 18 && target.HasPower<WeakPower>(),
            $"Spring vine: draws={Draws() - beforeVine}, target HP={target.CurrentHp}, Weak={target.HasPower<WeakPower>()}");
        var maximum = Owner.MaxHp;
        await Play<ChiKui>(target);
        Require(target.IsDead && Ledger.Meals == 1 && Owner.MaxHp == maximum + 1, "First meal on final enemy");
        GD.Print("[CombatCheck] renewal: full HP, stacked sources, refunds, expiry, lotus, seed, prison and Wood/Food finisher passed");
    }
}
#endif
