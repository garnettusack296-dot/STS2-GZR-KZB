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
    private int Spring => Amount<HuiChunPower>();
    private ShiDaoDiYun Ledger => player.Relics.OfType<ShiDaoDiYun>().Single();

    private static void Require(bool ok, string detail)
    {
        if (!ok) throw new InvalidOperationException(detail);
    }

    private async Task Play<T>(Creature? target = null, bool plus = false, CardModel? generated = null) where T : CardModel
    {
        var hand = PileType.Hand.GetPile(player);
        foreach (var extra in hand.Cards.Where(c => c != generated).Skip(5).ToArray())
            await CardPileCmd.Add(extra, PileType.Draw, skipVisuals: true);
        var card = generated ?? combat.CreateCard<T>(player);
        if (plus) { card.UpgradeInternal(silent: true); card.FinalizeUpgradeInternal(); }
        if (generated == null) await CardPileCmd.Add(card, hand, skipVisuals: true);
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
        await Play<ChiKu>(combat.Enemies.Single());
        var minion = await ExtraTarget(1);
        await PowerCmd.Apply<MinionPower>(_context, minion, 1, minion, null);
        await Play<ChiKui>(minion);
        Require(minion.IsDead && Owner.MaxHp == start && player.GetRelic<ShiDaoDiYun>() == null, "Miss/minion gave a meal");
        await Play<QiXiangJiuChong>();
        var bitter = PileType.Hand.GetPile(player).Cards.OfType<ChiKu>().Single();
        Require(bitter.Keywords.Contains(CardKeyword.Retain), "Generated finisher cannot wait");
        await Play<ChiKu>(await ExtraTarget(16), generated: bitter);
        Require(Ledger is { Meals: 1, HealthGained: 1, Might: 0, Agility: 0 } && Owner.MaxHp == start + 1, "Normal meal");
        await Play<ChiJi>(await ExtraTarget(1));
        Require(Ledger.Meals == 1 && Owner.MaxHp == start + 1 && Amount<YunDaoDaoHenPower>() == 3, "Shared budget");
        GD.Print("[CombatCheck] normal: miss, Minion, vital finisher and shared budget passed");

        combat = await CombatSmokeCheck.EnterEncounter<MockEliteEncounter>(run);
        await Play<ChiKu>(await ExtraTarget(15), plus: true);
        Require(Ledger is { Meals: 2, HealthGained: 3, Might: 1, Agility: 0 } && Amount<StrengthPower>() == 0, "Elite strength");
        combat = await CombatSmokeCheck.EnterEncounter<MockBossEncounter>(run);
        Require(Amount<StrengthPower>() == 1 && Amount<DexterityPower>() == 0, "Strength not carried over");
        var boss = await ExtraTarget(19);
        await PowerCmd.Apply<WeakPower>(_context, boss, 1, Owner, null);
        await Play<JinXiuShiHeGu>();
        await Play<ChiKui>(boss, generated: PileType.Hand.GetPile(player).Cards.OfType<ChiKui>().Single());
        Require(boss.IsDead && Ledger is { Meals: 3, HealthGained: 4, Might: 1, Agility: 1 }, "Boss second hit");

        var info = JsonSerializationUtility.GetTypeInfo<SerializablePlayer>();
        var json = JsonSerializer.Serialize(player.ToSerializable(), info);
        var save = JsonSerializer.Deserialize(json, info)!;
        var old = Ledger;
        player.SyncWithSerializedPlayer(save);
        Require(old != Ledger && Ledger is { Meals: 3, HealthGained: 4, Might: 1, Agility: 1 } &&
            Ledger.DisplayAmount == 3 && Owner.MaxHp == start + 4 && !Ledger.DynamicDescription.GetFormattedText().Contains('{'), "Save round trip");
        await Play<ChiKu>(await ExtraTarget(1));
        Require(Ledger.Meals == 3 && Owner.MaxHp == start + 4, "Player sync reset the meal before changing rooms");
        Require(Player.CreateForNewRun<FangYuanCharacter>(player.UnlockState, 2).GetRelic<ShiDaoDiYun>() == null, "Leaked to another player");
        GD.Print("[CombatCheck] elite, Boss, second hit, player JSON, same-room budget and separate player passed");

        combat = await CombatSmokeCheck.EnterEncounter<MockEliteEncounter>(run);
        Require(Amount<StrengthPower>() == 1 && Amount<DexterityPower>() == 1 && Owner.MaxHp == start + 4, "Loaded stats or repeated HP");
        await Play<JiuYanJiuChong>();
        Require(Amount<StrengthPower>() == 3 && Amount<EnergyNextTurnPower>() == 1, "Nine Eyes essence and three-meal bonus");
        var a = await ExtraTarget(1);
        var b = await ExtraTarget(1);
        await Play<TunShiTianDi>();
        Require(a.IsDead && b.IsDead && Ledger is { Meals: 4, HealthGained: 7, Might: 2, Agility: 2 }, "Area meal");
        for (var i = 0; i < 2; i++)
        {
            combat = await CombatSmokeCheck.EnterEncounter<MockEliteEncounter>(run);
            await Play<TunShiTianDi>(); // No kill does not spend the meal.
            await Play<ChiKu>(await ExtraTarget(1));
        }
        Require(Ledger is { Meals: 6, HealthGained: 9, Might: 3, Agility: 2 }, "Strength cap");
        combat = await CombatSmokeCheck.EnterEncounter<MockEliteEncounter>(run);
        var last = combat.Enemies.Single();
        await CreatureCmd.SetCurrentHp(last, 1);
        await Play<ChiJi>(last);
        Require(last.IsDead && Ledger is { Meals: 7, HealthGained: 11, Might: 3, Agility: 3 } && Owner.MaxHp == start + 11, "Last enemy meal");
        GD.Print("[CombatCheck] 7 rooms: 7 meals, +11 HP, +3 Strength, +3 Dexterity; area, cap and final kill passed");
    }

    internal async Task Renewal()
    {
        // Flower Bud can be retained; Play may move surplus cards to Draw before staging a test card.
        static int Draws() => CombatManager.Instance.History.Entries.OfType<CardDrawnEntry>().Count();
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
