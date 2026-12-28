#if COMBAT_CHECK
using Godot;
using GZR_KZB.Cards;
using GZR_KZB.Powers;
using GZR_KZB.Relics;
using GZR_KZB.Shazhao;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Combat.History.Entries;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Acts;
using MegaCrit.Sts2.Core.Models.Encounters.Mocks;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Multiplayer;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.TestSupport;
using STS2RitsuLib.Data;

namespace GZR_KZB.Core;

// Three player windows separated by two real enemy turns. No healing, forced draws or scripted enemy moves.
internal static class CourtPartySmokeCheck
{
    private static void Check(bool ok, string label)
    {
        if (!ok) throw new InvalidOperationException("Court sample: " + label);
    }

    internal static async Task Run(Player player, CombatState combat, RunState run, string filter)
    {
        Check(TestMode.IsOn && !RunManager.Instance.ShouldSave && combat.Encounter is MockMonsterEncounter,
            "expected a fresh unsaved mock combat");
        var seed = run.Rng.StringSeed;
        var first = true;
        string[] samples = filter == "slaves" ? ["slaves"] : ["party", "time", "starter"];
        foreach (var sample in samples)
        {
            string? baseline = null;
            foreach (var tier in new[] { "normal", "guard", "fate" })
            {
                var opening = await Collect(sample, tier);
                baseline ??= opening;
                Check(opening == baseline, $"unequal opening: {baseline} vs {opening}");
            }
        }
#if MY_GUZHENREN
        // Keep the legacy five-slave idle samples above identical across tiers.
        if (filter == "slaves") await KaiDominionSmokeCheck.Run(player);
#endif

        async Task<string> Collect(string sample, string tier)
        {
            // Recreate the harness's opening, including the mock encounter's RNG consumption.
            if (!first)
            {
                player = Player.CreateForNewRun<FangYuanCharacter>(player.UnlockState, player.NetId);
                LocalContext.NetId = player.NetId;
                run = RunState.CreateForTest([player], [ModelDb.Act<Overgrowth>()], seed: seed);
                RunManager.Instance.SetUpTest(run, new NetSingleplayerGameService(), shouldSave: false);
                await CombatSmokeCheck.EnterEncounter<MockMonsterEncounter>(run);
            }
            first = false;
            var settings = ModDataStore.For(Entry.ModId).Get<GzrKzbSettings>("settings");
            var previous = settings.CourtDifficulty;
            try
            {
                await Prepare(player, run, sample);
                var selector = new TestCardSelector();
                for (var i = 0; i < 12; i++) selector.PrepareToSelect(new[] { 0 });
                using var selected = CardSelectorStack.SetTestSelector(selector);
                settings.CourtDifficulty = tier;
                combat = await CombatSmokeCheck.EnterEncounter<Parent.Encounters.LongGongEncounter>(run);
                var state = player.PlayerCombatState!;
                var opening = $"seed={seed} hp={player.Creature.CurrentHp} energy={state.Energy} deck={player.Deck.Cards.Count} " +
                              $"hand={string.Join(',', state.Hand.Cards.Select(c => c.GetType().Name))}";
                GD.Print($"[CourtParty] {sample}/{tier} {opening}");
                await Sample(player, combat, sample, tier);
                return opening;
            }
            finally
            {
                settings.CourtDifficulty = previous;
                RunManager.Instance.CleanUp();
            }
        }
    }

    private static async Task Prepare(Player player, RunState run, string sample)
    {
        void RankNine(AbstractBenMingGuCard vital)
        {
            for (var i = 0; i < 8; i++) { vital.UpgradeInternal(silent: true); vital.FinalizeUpgradeInternal(); }
            player.Deck.AddInternal(vital, silent: true);
            Check(vital.Rank == 9, "wrong vital rank");
        }
        if (sample == "starter") return;
        if (sample == "time")
        {
            RankNine(run.CreateCard<GuangYinGu>(player));
            CardModel[] time = [ModelDb.Card<KeGu>(), ModelDb.Card<YueGu>(), ModelDb.Card<JiangRuGu>(), ModelDb.Card<ShanRuGu>(),
                ModelDb.Card<NianGu>(), ModelDb.Card<RiGu>(), ModelDb.Card<SanXiHouXian>(), ModelDb.Card<DongQiu>()];
            foreach (var card in time) player.Deck.AddInternal(run.CreateCard(card, player), silent: true);
            return;
        }
        if (sample == "slaves")
        {
#if MY_GUZHENREN
            // Saved roster fixture: 3 elites + 2 bosses at 25 HP each (rank nine marks 27). Only Kai spawns and pilots them.
            var card = run.CreateCard<Gu.NuLiGu>(player);
            RankNine(card);
            card.SlaveRosterData = "Byrdonis:25:;CeremonialBeast:25:;TerrorEel:25:;MechaKnight:25:;Aeonglass:25:";
            GD.Print($"[CourtParty] rank9 NuLiGu, no manual plays, roster={card.SlaveRosterData}");
            return;
#else
            throw new InvalidOperationException("The slaves sample requires Kai");
#endif
        }
        // Same 18-card human-soul fixture as ComfortSmokeCheck.Capstone: only the vital is upgraded.
        RankNine(run.CreateCard<HunGu>(player));
        CardModel[] additions = [ModelDb.Card<GuiHuoGu>(), ModelDb.Card<GuiLianGu>(), ModelDb.Card<QianHunShouYiGu>(),
            ModelDb.Card<DanShiGu>(), ModelDb.Card<LingChiGu>(), ModelDb.Card<MuJiGu>(), ModelDb.Card<YanDi>(), ModelDb.Card<HunShouZhanChang>()];
        foreach (var card in additions) player.Deck.AddInternal(run.CreateCard(card, player), silent: true);
        var ledger = await RelicCmd.Obtain<SoulLedger>(player);
        ledger.Sessions = 15;
        ledger.Inherited = true;
        ledger.Legacy = 3;
        ledger.SoulForm = 1;
        await RelicCmd.Obtain<YouHunZhenChuan>(player);
        GD.Print("[CourtParty] rank9 HunGu, 15 sessions, Qin Bai Sheng/Human, Yama+Hunt, free > vital > moves > guard > attack");
    }

    private static async Task Sample(Player player, CombatState combat, string sample, string tier)
    {
        var slaves = sample == "slaves";
        var boss = combat.Enemies.Single(c => c.Monster is Parent.Monsters.LongGong);
        var ward = boss.GetPower<CourtWardPower>();
        Check((ward != null) == (tier != "normal") && boss.HasPower<FateClockPower>() == (tier == "fate"), "wrong tier: " + tier);
        Creature[] roster = [];
#if MY_GUZHENREN
        roster = combat.Allies.Where(c => c.PetOwner == player && c.IsAlive && c.HasPower<NuLiPower>()).ToArray();
#endif
        Check(roster.Length == (slaves ? 5 : 0) && roster.All(c => c.CurrentHp == 25),
            $"initial roster: {string.Join(',', roster.Select(c => $"{c.Monster?.Id.Entry}:{c.CurrentHp}"))}");
        var state = player.PlayerCombatState!;
        var context = new ThrowingPlayerChoiceContext();
        var previousAttacks = 0;
        for (var turn = 1; turn <= 3; turn++)
        {
            var played = new List<string>();
            while (!slaves && played.Count < 12)
            {
                var target = combat.HittableEnemies.FirstOrDefault(c => c == boss) ?? combat.HittableEnemies.First();
                int Priority(CardModel card) => card switch
                {
                    _ when card.EnergyCost.GetResolved() == 0 => 5, HunGu or GuangYinGu => 4,
                    YanDi or HunShouZhanChang or SanXiHouXian or DongQiu => 3,
                    _ when card.GainsBlock && player.Creature.Block < 10 => 2, _ when card.Type == CardType.Attack => 1, _ => 0
                };
                Creature? Target(CardModel card) => card.TargetType == TargetType.AnyEnemy ? target : null;
                var next = state.Hand.Cards.Where(c => c.CanPlayTargeting(Target(c))).OrderByDescending(Priority).FirstOrDefault();
                if (next == null) break;
                var (energy, stars) = await next.SpendResources();
                var paid = new ResourceInfo { EnergySpent = energy, EnergyValue = energy, StarsSpent = stars, StarValue = stars };
                await next.OnPlayWrapper(context, Target(next), false, paid, skipCardPileVisuals: true).WaitAsync(TimeSpan.FromSeconds(3));
                played.Add(next.GetType().Name);
            }
            var attacks = CombatManager.Instance.History.Entries.OfType<CreatureAttackedEntry>().Count(e => roster.Contains(e.Actor));
            Check(slaves ? attacks > previousAttacks : played.Count > 0, $"no {(slaves ? "slave attacks" : "card plays")} on turn {turn}");
            if (ward != null) Check(ward.DisplayAmount == Math.Max(0, ward.Amount - played.Count), "unearned break or skipped manual play");
            if (slaves && turn == 3)
                Check(boss.GetPower<StrengthPower>()?.Amount == 8 + 2 * (ward?.Amount ?? 0), "idle pressure did not scale");
            GD.Print($"[CourtParty] {sample}/{tier} T{turn} plays={string.Join(',', played)} " +
                     $"hp={player.Creature.CurrentHp} block={player.Creature.Block} boss={boss.CurrentHp}/{boss.MaxHp} " +
                     $"wall={combat.Enemies.Where(e => e.Monster is Parent.Monsters.QiQiang).Sum(e => e.CurrentHp)} " +
                     $"str={boss.GetPower<StrengthPower>()?.Amount ?? 0} ward={ward?.DisplayAmount ?? 0} clock={boss.GetPower<FateClockPower>()?.Amount ?? 0} " +
                     $"alive={roster.Count(c => c.IsAlive)} slaveHp={roster.Sum(c => c.CurrentHp)} slaveAttacks={attacks - previousAttacks}");
            previousAttacks = attacks;
            if (turn < 3) await CombatSmokeCheck.NextPlayerTurn(player, combat);
        }
    }
}
#endif
