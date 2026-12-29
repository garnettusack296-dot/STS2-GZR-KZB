#if COMBAT_CHECK
using Godot;
using GZR_KZB.Cards;
using GZR_KZB.Powers;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Combat.History.Entries;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Encounters.Mocks;
using MegaCrit.Sts2.Core.Models.Monsters;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.TestSupport;

namespace GZR_KZB.Core;

internal static partial class LuckCheck
{
    private static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException("Luck: " + message);
    }

    private static void Badge(Player player, int stock, string key)
    {
        var bank = player.Creature.GetPower<SpareLuckPower>()!;
        var tip = bank.HoverTips.OfType<HoverTip>().First().Description;
        var status = new LocString("powers", bank.Id.Entry + "." + key).GetFormattedText();
        Check(bank.DisplayAmount == stock && tip.Contains(status) && tip.Contains($"+{15 * stock}") &&
            !tip.Contains('{') && !tip.Contains("GZR_KZB"), $"expected {stock} / {key}, got {tip}");
    }

    private static void Panel(CardModel card, int expected)
    {
        var rng = card.Owner.RunState.Rng.CombatCardSelection;
        var copy = new Rng(rng.ToSerializable());
        for (int i = 0; i < 3; i++)
        {
            var text = CombatSmokeCheck.DisplayCard(card, PileType.Hand).Text;
            Check(System.Text.RegularExpressions.Regex.IsMatch(text, $@"(?<!\d){expected}\s*%") && !text.Contains('{'),
                $"{card.Id}, expected {expected}%, got {text}");
        }
        Check(new Rng(rng.ToSerializable()).NextFloat(100) == copy.NextFloat(100), "preview spent RNG");
    }

    // Direct parent API: deliberately outside a manual play, so there is no banked Luck.
    internal static async Task Native(Player player, CombatState combat)
    {
        var ctx = new ThrowingPlayerChoiceContext();
        var body = player.Creature;
        var rng = player.RunState.Rng.CombatCardSelection;
        var a = combat.CreateCard<StartDrawLot>(player);
        var b = combat.CreateCard<StartDrawLot>(player);
        await CardPileCmd.Add(a, PileType.Hand, skipVisuals: true);
        await CardPileCmd.Add(b, PileType.Hand, skipVisuals: true);
        var chance = a.DynamicVars["Chance"];
        void Roll(int expected)
        {
            Panel(a, expected);
            var control = new Rng(rng.ToSerializable());
            var win = control.NextFloat(100) < expected;
            Check(ProbabilitySystem.Roll(a, chance.BaseValue) == win &&
                new Rng(rng.ToSerializable()).NextFloat(100) == control.NextFloat(100), "parent roll or RNG mismatch");
        }
        chance.BaseValue = 0;
        Roll(0);
        chance.BaseValue = 100;
        Roll(100);
        chance.BaseValue = 25;
        await PowerCmd.Apply<YunDaoDaoHenPower>(ctx, body, 3, body, null);
        await PowerCmd.Apply<ZhuanYunPower>(ctx, body, 4, body, null);
        for (int i = 0; i < 16 && chance.BaseValue == 25; i++) Roll(34);
        Check(chance.BaseValue == 29 && b.DynamicVars["Chance"].BaseValue == 25, "failure repeated or leaked");
        Panel(a, 38);
        Panel(b, 34);
        GD.Print("[CombatCheck] Luck native: 0/100, 34 -> 38 vs 34, one RNG per roll and none on hover");
    }

    private static async Task<CombatState> Fresh(Player player, RunState run, int draws = 0)
    {
        var combat = await CombatSmokeCheck.EnterEncounter<MockMonsterEncounter>(run);
        var state = player.PlayerCombatState!;
        Check(state.Energy == 3 && !player.Creature.HasPower<SpareLuckPower>() &&
            !player.Creature.HasPower<YunDaoDaoHenPower>(), "combat state leaked");
        await CardPileCmd.RemoveFromCombat(state.AllCards.ToArray(), skipVisuals: true);
        for (int i = 0; i < draws; i++)
            await CardPileCmd.Add(combat.CreateCard<StartStoneSkin>(player), PileType.Draw, skipVisuals: true);
        return combat;
    }

    private static async Task Use(CardModel card, int? cost, int rolls = 1)
    {
        var player = card.Owner;
        var state = player.PlayerCombatState!;
        if (card.Pile == null) await CardPileCmd.Add(card, PileType.Hand, skipVisuals: true);
        var target = card.TargetType == TargetType.AnyEnemy ? card.CombatState!.HittableEnemies.First() : null;
        Check(card.Pile == state.Hand && (!cost.HasValue || card.CanPlayTargeting(target)), "unplayable " + card.Id);
        ResourceInfo paid = default;
        if (cost.HasValue)
        {
            var before = state.Energy;
            var (energy, stars) = await card.SpendResources();
            Check(energy == cost && state.Energy == before - cost, $"{card.Id} paid {energy}, expected {cost}");
            paid = new ResourceInfo { EnergySpent = energy, EnergyValue = energy, StarsSpent = stars, StarValue = stars };
        }
        var rng = player.RunState.Rng.CombatCardSelection;
        var control = new Rng(rng.ToSerializable());
        for (int i = 0; i < rolls; i++) control.NextFloat(100);
        var history = CombatManager.Instance.History;
        int count = history.CardPlaysFinished.Count();
        await card.OnPlayWrapper(new ThrowingPlayerChoiceContext(), target, !cost.HasValue, paid, true).WaitAsync(TimeSpan.FromSeconds(4));
        Check(new Rng(rng.ToSerializable()).NextFloat(100) == control.NextFloat(100), $"{card.Id} expected {rolls} RNG steps");
        var plays = history.CardPlaysFinished.Skip(count).Select(e => e.CardPlay).Where(p => p.Card == card).ToList();
        Check(state.PlayPile.IsEmpty && plays.Count > 0 && plays.Count == plays[0].PlayCount &&
            plays.All(p => p.Player == player && p.IsAutoPlay == !cost.HasValue), "history " + card.Id);
    }

    // Select a reproducible test stream, never patch the actual roll or power.
    private static void Aim(RunState run, int low, int? high = null, int steps = 1)
    {
        var ceiling = high ?? low + 1;
        for (ulong seed = 1; seed <= 10000; seed++)
        {
            var sample = new Rng(seed);
            var inRange = true;
            for (int i = 0; i < steps; i++)
            {
                var value = sample.NextFloat(100);
                if (value >= low && value < ceiling) continue;
                inRange = false;
                break;
            }
            if (!inRange) continue;
            run.Rng.CombatCardSelection.LoadFromSerializable(new Rng(seed).ToSerializable());
            return;
        }
        throw new InvalidOperationException($"No Luck fixture for [{low}, {ceiling})");
    }

    private static void Hits(CardModel card, params int[] hits)
    {
        var actual = CombatManager.Instance.History.Entries.OfType<DamageReceivedEntry>()
            .Where(e => e.CardSource == card).Select(e => e.Result.TotalDamage).ToArray();
        Check(actual.SequenceEqual(hits), $"{card.Id}: {string.Join(',', actual)} vs {string.Join(',', hits)}");
    }

    internal static async Task ManualRolls(Player player, RunState run)
    {
        var combat = await Fresh(player, run, 2);
        int Stock() => player.Creature.GetPower<SpareLuckPower>()?.DisplayAmount ?? 0;
        async Task<T> Hold<T>(bool plus = false) where T : CardModel
        {
            var card = combat.CreateCard<T>(player);
            if (plus) { card.UpgradeInternal(silent: true); card.FinalizeUpgradeInternal(); }
            await CardPileCmd.Add(card, PileType.Hand, skipVisuals: true);
            Check(card.Pile == player.PlayerCombatState!.Hand, $"fixture rejected {card.Id}");
            return card;
        }

        // Three natural 55% rolls without breaking the parent's unique Immortal Gu rule.
        var hide = await Hold<YinYunGu>();
        var inspectPlus = await Hold<ChaYunGu>(true);
        var big = await Hold<YingYunGu>(true);
        var take = await Hold<StartTakeLot>();
        Panel(hide, 55);
        Aim(run, 55);
        await Use(hide, 1);
        Check(player.Creature.Block == 10 && Stock() == 1 && !player.Creature.HasPower<ArtifactPower>(), "first miss");
        Panel(big, 70);
        Panel(inspectPlus, 70);
        var pick = new TestCardSelector();
        pick.PrepareToSelect(new[] { 1 });
        var chosen = player.PlayerCombatState!.DrawPile.Cards[1];
        Aim(run, 70);
        using (CardSelectorStack.SetTestSelector(pick)) await Use(inspectPlus, 0);
        Check(chosen.Pile == player.PlayerCombatState.Hand, "Inspect chose wrong card");
        Panel(big, 85);
        Badge(player, 2, "locked");
        Aim(run, 84);
        await Use(big, 1);
        Hits(big, 11, 11, 11);
        await Use(take, 1, 0);
        Hits(take, 7);
        Check(Stock() == 0 && player.PlayerCombatState.Energy == 0 && hide.DynamicVars["Chance"].BaseValue == 55,
            "bank spent permanently or energy refunded");
        await CardPileCmd.Add(hide, PileType.Hand, skipVisuals: true);
        Panel(hide, 55);
        Badge(player, 0, "locked");
        GD.Print("[CombatCheck] Luck manual: no Vital, 55 -> 70 -> 85 -> 55, 10 Block + 3x11 + 7 damage for 3 Energy");

        combat = await Fresh(player, run, 3);
        var a = await Hold<StartDrawLot>();
        var b = await Hold<StartDrawLot>();
        await Use(await Hold<HongYunGu>(), 0, 0);
        Check(LuckRoll.Stock(player) == 1 && player.PlayerCombatState!.DrawPile.Cards.Count == 2, "rank-one Luck and draw");
        Panel(a, 45);
        Aim(run, 45);
        await Use(a, 1);
        Hits(a, 7);
        Check(a.DynamicVars["Chance"].BaseValue == 25 && b.DynamicVars["Chance"].BaseValue == 25 && Stock() == 1,
            "vital no longer grants rerouting");
        Panel(b, 60);
        await Use(await Hold<StartFortune>(true), 0, 0);
        Check(player.Creature.Block == 6 && player.PlayerCombatState!.DrawPile.Cards.Count == 1 && Stock() == 1, "Primer or bank");
        Panel(b, 60);
        Aim(run, 59);
        await Use(b, 1);
        Hits(b, 7, 4);
        Check(Stock() == 0 && b.DynamicVars["Chance"].BaseValue == 25 && LuckRoll.Stock(player) == 1, "win spent stored luck");
        await CardPileCmd.Add(a, PileType.Hand, skipVisuals: true);
        Panel(a, 45);

        combat = await Fresh(player, run, 4);
        await Use(await Hold<HongYunGu>(), 0, 0);
        Aim(run, 98);
        await Use(await Hold<StartSmallBet>(), 1);
        var independent = new Rng(run.Rng.Niche.ToSerializable());
        bool draws = independent.NextInt(2) == 0;
        await Use(await Hold<DuBoGu>(), 0, 0);
        Check(Stock() == 1 && player.PlayerCombatState!.Energy == (draws ? 2 : 3) &&
            player.PlayerCombatState.Hand.Cards.Count == (draws ? 3 : 1) &&
            new Rng(run.Rng.Niche.ToSerializable()).NextFloat() == independent.NextFloat(), "independent Gambling Gu");

        combat = await Fresh(player, run);
        var miss = await Hold<StartSmallBet>();
        miss.IncreaseBaseChance(-100);
        await Use(miss, 1);
        Check(player.Creature.Block == 6 && Stock() == 1, "Small Bet safety floor");
        var normal = await Hold<YingYunGu>();
        Panel(normal, 70);
        foreach (var copy in new[] { normal.CreateClone(), normal.CreateDupe(player) })
        {
            await CardPileCmd.Add(copy, PileType.Hand, skipVisuals: true);
            Panel(copy, 55);
            Aim(run, 58, 66);
            await Use(copy, 1);
            Hits(copy, 8);
            Check(Stock() == 1, "copy used or generated Luck");
        }
        Aim(run, 58, 66);
        await Use(normal, null);
        Hits(normal, 8);
        Check(Stock() == 1, "autoplay used or generated Luck");
        var other = Player.CreateForNewRun<FangYuanCharacter>(player.UnlockState, 2);
        _ = RunState.CreateForTest([other], seed: "SECOND");
        other.ResetCombatState();
        combat.AddPlayer(other);
        try
        {
            var theirs = combat.CreateCard<YingYunGu>(other);
            await CardPileCmd.Add(theirs, PileType.Hand, skipVisuals: true);
            Panel(theirs, 55);
            Check(theirs.CombatState == combat && LuckRoll.Bonus(theirs) == 0 && !other.Creature.HasPower<SpareLuckPower>(), "shared with ally");
        }
        finally { combat.RemoveCreature(other.Creature); }
        GD.Print("[CombatCheck] Luck: independent cards and owner, Primer, clone, dupe, autoplay passed");

        combat = await Fresh(player, run, 6);
        var replay = await Hold<StartSmallBet>();
        replay.BaseReplayCount = 1;
        Aim(run, 25, 40, 2);
        await Use(replay, 1, 2);
        Check(Stock() == 1 && player.Creature.Block == 12, "replay spent the first miss");
        for (int i = 0; i < 2; i++)
        {
            Aim(run, 92, 100);
            await Use(await Hold<StartSmallBet>(), 1);
            Check(Stock() == 2, "miss cap");
        }
        await CombatSmokeCheck.NextPlayerTurn(player, combat);
        Check(Stock() == 2, "expired at turn boundary");
        var keeper = await Hold<YingYunGu>();
        Panel(keeper, 85);
        var victim = combat.HittableEnemies.First();
        await CreatureCmd.Add<BigDummy>(combat);
        await CreatureCmd.SetCurrentHp(victim, 1);
        await Use(await Hold<StartDrawLot>(), 1, 0);
        Check(victim.IsDead && Stock() == 2, "rolled after lethal");
        var transfer = await Hold<ZhuanFuGu>();
        transfer.IncreaseBaseChance(-100);
        Panel(transfer, 0);
        await Use(transfer, 1);
        Check(Stock() == 2 && keeper.DynamicVars["Chance"].BaseValue == 75, "refined card consumed or received bank");
        Panel(keeper, 105);
        Aim(run, 99);
        await Use(keeper, 1);
        Hits(keeper, 8, 8, 8);
        Check(Stock() == 0, "105% guaranteed win");

        combat = await Fresh(player, run);
        var empty = await Hold<ChaYunGu>();
        var eligible = await Hold<StartSmallBet>();
        await Use(await Hold<StartFortune>(), 0, 0);
        Panel(empty, 30);
        Panel(eligible, 25);
        await Use(empty, 0, 0);
        Check(Stock() == 0 && player.Creature.Block == 4, "Inspect Luck rolled with no cards or lost Block");
        combat = await Fresh(player, run, 2);
        var inspect = await Hold<ChaYunGu>();
        inspect.IncreaseBaseChance(-100);
        var selector = new TestCardSelector();
        selector.PrepareToSelect(Array.Empty<int>());
        using (CardSelectorStack.SetTestSelector(selector)) await Use(inspect, 0);
        Check(Stock() == 1 && player.PlayerCombatState!.DrawPile.Cards.Count == 2, "empty selection rerolled or drew");
        var full = await Hold<ChaYunGu>(true);
        Panel(full, 70);
        for (int i = 1; i < CardPile.MaxCardsInHand; i++) await Hold<StartStoneSkin>();
        Aim(run, 66, 70);
        await Use(full, 0);
        Check(Stock() == 0 && player.PlayerCombatState!.Hand.Cards.Count == CardPile.MaxCardsInHand &&
            player.PlayerCombatState.DrawPile.Cards.Count == 1, "hand limit or Inspect Luck settled twice");
        GD.Print("[CombatCheck] Luck: replay, bank cap, next turn, lethal, refined branch, empty/cancelled/full inspect passed");
    }
}
#endif
