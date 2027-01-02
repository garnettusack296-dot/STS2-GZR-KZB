#if COMBAT_CHECK
using System.Text.Json;
using Godot;
using GZR_KZB.Cards;
using GZR_KZB.Powers;
using GZR_KZB.Relics;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Acts;
using MegaCrit.Sts2.Core.Models.Encounters;
using MegaCrit.Sts2.Core.Models.Encounters.Mocks;
using MegaCrit.Sts2.Core.Models.Monsters;
using MegaCrit.Sts2.Core.Multiplayer;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Saves.Runs;
using ArtifactPower = MegaCrit.Sts2.Core.Models.Powers.ArtifactPower;
using StrengthPower = MegaCrit.Sts2.Core.Models.Powers.StrengthPower;
#if MY_GUZHENREN
using Book = MyGuZhenRen.Cards.NuLiGu;
using Mark = MyGuZhenRen.Powers.NuYiPower;
using Ally = MyGuZhenRen.Powers.NuLiPower;
#else
using Book = GZR_KZB.Cards.YuLangGu;
using Mark = GZR_KZB.Powers.BindMarkPower;
using Ally = GZR_KZB.Powers.RetainerPower;
#endif

namespace GZR_KZB.Core;

// Force card access and the capture HP window, not conversion, roster harvest or Soul progress.
internal static class DominionSwapCheck
{
    internal static async Task Run(Player previous)
    {
        var player = Player.CreateForNewRun<FangYuanCharacter>(previous.UnlockState, previous.NetId);
        LocalContext.NetId = player.NetId;
        var run = RunState.CreateForTest([player], [ModelDb.Act<Overgrowth>()], seed: "SWAP");
        RunManager.Instance.SetUpTest(run, new NetSingleplayerGameService(), shouldSave: false);
        try { await CheckSwaps(player, run); }
        finally { RunManager.Instance.CleanUp(); }
        var host = await SharedTarget(previous, 1);
        if (host != await SharedTarget(previous, 2)) throw new InvalidOperationException("Party swap diverged by local player");
        GD.Print($"[PartySwap] {ParentMod.Id} two marks, only P2 replaces elite, packet rebuild + next battle matched");
        SampleTraining();
        if (TestThings) await ThingsParty(previous);
    }

    private static bool TestThings => System.Environment.GetEnvironmentVariable("GZR_KZB_TEST_THINGS") == "1";

    // Both players mark the same elite. The first mark is not strong enough;
    // the second owner starts full enough that their old elite must retire.
    private static async Task<string> SharedTarget(Player previous, ulong viewer)
    {
        var a = Player.CreateForNewRun<FangYuanCharacter>(previous.UnlockState, 1);
        var b = Player.CreateForNewRun<FangYuanCharacter>(previous.UnlockState, 2);
        var run = RunState.CreateForTest([a, b], [ModelDb.Act<Overgrowth>()], seed: "PARTY-SWAP");
        LocalContext.NetId = viewer;
        RunManager.Instance.SetUpTest(run, new NetSingleplayerGameService(), shouldSave: false);
        try
        {
            LocalContext.NetId = viewer;
            foreach (var p in run.Players) p.Deck.AddInternal(run.CreateCard<Book>(p), silent: true);
            static Book Vital(Player p) => p.Deck.Cards.OfType<Book>().Single();
#if MY_GUZHENREN
            Vital(b).SlaveRosterData = "Byrdonis:5:";
#else
            Vital(b).SaveRoster([new RetainerRecord(ModelDb.Monster<Byrdonis>().Id, 5, 50, 9)]);
#endif
            PartyWireCheck.RebuildRemote(run, viewer);
            var combat = await CombatSmokeCheck.EnterEncounter<MockMonsterEncounter>(run);
            Creature Front() => combat.Allies.Single(c => c.IsAlive && c.HasPower<Ally>());
            void Expect(bool ok, string stage)
            {
                if (!ok) throw new InvalidOperationException($"Party swap {viewer}: {stage}");
            }
            Expect(Front().PetOwner == b && Front().Monster is Byrdonis && Front().CurrentHp == 5, "roster before swap");
            var ctx = new ThrowingPlayerChoiceContext();
            var target = await CreatureCmd.Add<TerrorEel>(combat);
            await CreatureCmd.SetCurrentHp(target, 3);
            await PowerCmd.Apply<Mark>(ctx, target, 1, a.Creature, Vital(a));
            await PowerCmd.Apply<Mark>(ctx, target, 2, b.Creature, Vital(b));
            await PowerCmd.Apply<Mark>(ctx, target, 1, b.Creature, Vital(b));
            var marks = target.Powers.OfType<Mark>().ToArray();
            Expect(marks.Length == 2 && marks[0].Applier == a.Creature && marks[0].Amount == 1 &&
                marks[1].Applier == b.Creature && marks[1].Amount == 3, "shared marks: " +
                string.Join(',', marks.Select(m => $"{m.Applier?.Player?.NetId}={m.Amount}")));
            await CombatSmokeCheck.NextPlayerTurn(a, combat);
            void Replaced() => Expect(Front().PetOwner == b && Front().Monster is TerrorEel && Front().CurrentHp == 8 &&
                a.Creature.GetPowerAmount<StrengthPower>() == 0 && b.Creature.GetPowerAmount<StrengthPower>() == -2, "wrong survivor, donation or penalty");
            Replaced();
            var state = PartyWireCheck.Snapshot(run);
            await CreatureCmd.Kill(combat.Enemies.Single());
            await CombatManager.Instance.CheckWinCondition().WaitAsync(TimeSpan.FromSeconds(5));
            PartyWireCheck.RebuildRemote(run, viewer);
            combat = await CombatSmokeCheck.EnterEncounter<MockMonsterEncounter>(run);
            Replaced();
            return state + "/" + PartyWireCheck.Snapshot(run);
        }
        finally { RunManager.Instance.CleanUp(); }
    }

    // Require the installed implementation, not a dummy model or the bootstrap DLL.
    private static MonsterModel Things(string name) => ModelDb.All.OfType<MonsterModel>().SingleOrDefault(m =>
        m.GetType().FullName == "STS2_Things.Monsters." + name && m.GetType().Assembly.GetName().Name == "STS2_Things")
        ?? throw new InvalidOperationException("[ThingsCapture] missing registered monster: " + name);

    // One offline party. Everyone owns the same Vital Gu; the first player
    // observes, but only the second player's mark may claim the monster.
    private static async Task ThingsParty(Player previous)
    {
        var party = Enumerable.Range(1, 3).Select(id => Player.CreateForNewRun<FangYuanCharacter>(previous.UnlockState, (ulong)id)).ToArray();
        var run = RunState.CreateForTest(party, [ModelDb.Act<Overgrowth>()], seed: "THINGS-PARTY");
        LocalContext.NetId = party[0].NetId;
        RunManager.Instance.SetUpTest(run, new NetSingleplayerGameService(), shouldSave: false);
        try
        {
            foreach (var p in party) p.Deck.AddInternal(run.CreateCard<Book>(p), silent: true);
            var combat = await CombatSmokeCheck.EnterEncounter<MockMonsterEncounter>(run);
            var fish = Things("ThingsLanternFish");
            var target = await CreatureCmd.Add(fish.ToMutable(), combat);
            await CreatureCmd.SetCurrentHp(target, 2);
            var owner = party[1];
            await PowerCmd.Apply<Mark>(new ThrowingPlayerChoiceContext(), target, 2, owner.Creature, owner.Deck.Cards.OfType<Book>().Single());
            await CombatSmokeCheck.NextPlayerTurn(party[0], combat);
            var team = combat.Allies.Where(c => c.IsAlive && c.HasPower<Ally>()).ToArray();
            if (combat.Players.Count != 3 || combat.Enemies.Contains(target) || team.Length != 1 ||
                team[0].PetOwner != owner || team[0].Monster?.Id != fish.Id || team[0].CurrentHp != 2)
                throw new InvalidOperationException("[ThingsCapture] party mark did not recruit for player two alone");
            if (!party.Select(p => p.Creature.GetPowerAmount<StrengthPower>()).SequenceEqual([0, -1, 0]))
                throw new InvalidOperationException("[ThingsCapture] party penalty did not stay with the owner");
            GD.Print($"[ThingsCapture] {ParentMod.Id} offline party=3 viewer=1 owner=2 {fish.Id} Strength=0/-1/0 passed");
        }
        finally { RunManager.Instance.CleanUp(); }
    }

    // Paired early reward opportunities, not six simulated victories. No shops,
    // rerolls, drafting overrides or assumed Soul progress. Decline every offer.
    private static void SampleTraining()
    {
        const int seeds = 64;
        if (ModSettingsPage.PreferredTag() != null || !ModSettingsPage.EnableMainDaoCardResonance)
            throw new InvalidOperationException("Training comparison requires automatic path resonance");
        foreach (var vital in new CardModel[] { ModelDb.Card<Book>(), ModelDb.Card<HunGu>() })
        {
            int early = 0, training = 0, selfStart = 0, wolf = 0;
            for (int seed = 0; seed < seeds; seed++)
            {
                var p = Player.CreateForNewRun<FangYuanCharacter>(MegaCrit.Sts2.Core.Unlocks.UnlockState.all, 1);
                var run = RunState.CreateForTest([p], [ModelDb.Act<Overgrowth>()], seed: $"TRAIN-{seed:D3}");
                foreach (var old in p.Deck.Cards.ToArray()) p.Deck.RemoveInternal(old, silent: true);
                foreach (var model in OpeningDecks.For(vital)!.Append(vital)) p.Deck.AddInternal(run.CreateCard(model, p), silent: true);
                bool lingChi = false, cleanse = false, pack = false;
                for (int n = 1; n <= 6; n++)
                {
                    run.ActFloor = n;
                    var options = CardCreationOptions.ForRoom(p, n == 5 ? RoomType.Elite : RoomType.Monster)
                        .WithFlags(CardCreationFlags.IsCardReward);
                    var cards = CardFactory.CreateForReward(p, 3, options).Select(r => r.Card).ToArray();
                    if (cards.Length != 3 || cards.DistinctBy(c => c.Id).Count() != 3)
                        throw new InvalidOperationException($"Training offer {vital.Id} {seed}/{n}");
                    lingChi |= cards.Any(c => c is LingChiGu);
                    cleanse |= cards.Any(c => c is JingHunGu);
                    pack |= cards.Any(c => c is LangHunGu);
                    if (n == 3 && (lingChi || cleanse)) early++;
                }
                if (lingChi || cleanse) training++;
                if (lingChi) selfStart++;
                if (pack) wolf++;
            }
            GD.Print($"[TrainingOffers] {ParentMod.Id} {vital.Id.Entry} seeds={seeds} rooms=MMMMEM " +
                $"trainingIn3={early} trainingIn6={training} LingChiIn6={selfStart} LangHunIn6={wolf}");
        }
    }

    private static async Task CheckSwaps(Player player, RunState run)
    {
        var manager = CombatManager.Instance;
        var ctx = new ThrowingPlayerChoiceContext();
        player.Deck.AddInternal(run.CreateCard<Book>(player), silent: true);
        player.Deck.AddInternal(run.CreateCard<LingChiGu>(player), silent: true);
        var combat = await CombatSmokeCheck.EnterEncounter<ByrdonisElite>(run);
        int Strength() => player.Creature.GetPowerAmount<StrengthPower>();
        int Sessions() => player.GetRelic<SoulLedger>()?.Sessions ?? 0;
        string Live() => string.Join(',', combat.Allies.Where(c => c.PetOwner == player && c.IsAlive && c.HasPower<Ally>())
            .Select(c => $"{c.Monster!.GetType().Name}:{c.CurrentHp}"));
        string Saved()
        {
            var book = player.Deck.Cards.OfType<Book>().Single();
#if MY_GUZHENREN
            return string.Join(',', book.SlaveRosterData.Split(';', StringSplitOptions.RemoveEmptyEntries)
                .Select(row => string.Join(':', row.Split(':').Take(2))));
#else
            return string.Join(',', book.Roster.Select(r => $"{ModelDb.GetById<MonsterModel>(r.Id).GetType().Name}:{r.Hp}"));
#endif
        }
        void Check(bool ok, string step)
        {
            if (!ok) throw new InvalidOperationException($"Dominion swap {step}: live={Live()} saved={Saved()} " +
                $"sessions={Sessions()} slots={Dominion.Limit(player)} strength={Strength()}");
        }
        async Task Play<T>(Creature target) where T : CardModel
        {
            var state = player.PlayerCombatState!;
            var card = state.AllCards.OfType<T>().Single();
            if (card.Pile != state.Hand) await CardPileCmd.Add(card, PileType.Hand, skipVisuals: true);
            Check(card.Pile == state.Hand && card.CanPlayTargeting(target), "cannot play " + card.Id);
            var (energy, stars) = await card.SpendResources();
            var paid = new ResourceInfo { EnergySpent = energy, EnergyValue = energy, StarsSpent = stars, StarValue = stars };
            await card.OnPlayWrapper(ctx, target, false, paid, true).WaitAsync(TimeSpan.FromSeconds(4));
        }
        async Task Bind(Creature target, int hp)
        {
            Check(Dominion.Cost(target.Monster!) == 2, "not an elite");
            await Play<Book>(target);
            await CreatureCmd.SetCurrentHp(target, hp);
            Check(target.IsAlive && target.GetPower<Mark>() is { } mark && mark.Applier == player.Creature &&
                mark.Amount >= hp, "no active mark on " + target.Monster!.Id);
        }
        async Task LastEnemy(int hp, string expected)
        {
            Check(Sessions() == 0 && Dominion.Limit(player) == 3, "initial limit");
            await Bind(combat.Enemies.Single(), hp);
            var ended = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            void End(CombatRoom room) { if (room.CombatState == combat) ended.TrySetResult(); }
            manager.CombatEnded += End;
            try
            {
                manager.SetReadyToEndTurn(player, false);
                await ended.Task.WaitAsync(TimeSpan.FromSeconds(5));
            }
            finally { manager.CombatEnded -= End; }
            GD.Print($"[DominionSwap] {ParentMod.Id} last enemy, 3 slots: expected={expected} saved={Saved()}");
            Check(!manager.IsInProgress && run.CurrentRoom is CombatRoom { IsPreFinished: true } && Saved() == expected,
                "last enemy should leave only " + expected);
        }

        // No manual AfterCombatEnd: in particular, catch a native Kai harvest that writes the old team back.
        await LastEnemy(2, "Byrdonis:2");
        combat = await CombatSmokeCheck.EnterEncounter<TerrorEelElite>(run);
        Check(Live() == "Byrdonis:2" && Strength() == -2, "first elite must occupy two slots on return");
        await LastEnemy(3, "TerrorEel:5");
        var info = JsonSerializationUtility.GetTypeInfo<SerializablePlayer>();
        player.SyncWithSerializedPlayer(JsonSerializer.Deserialize(JsonSerializer.Serialize(player.ToSerializable(), info), info)!);
        Check(Saved() == "TerrorEel:5" && Sessions() == 0, "player JSON after second elite");

        // Repeat the three-slot swap with another enemy alive, then earn slot four without setting Sessions.
        for (int battle = 1; battle <= 3; battle++)
        {
            combat = await CombatSmokeCheck.EnterEncounter<MockMonsterEncounter>(run);
            var dummy = combat.Enemies.Single();
            Check(Live() == (battle == 1 ? "TerrorEel:5" : "Byrdonis:6") && Strength() == -2, "restored team before training " + battle);
            if (battle == 1)
            {
                Check(SoulPower.Current(player.Creature) == 0, "expected zero starting Soul");
                await Bind(await CreatureCmd.Add<Byrdonis>(combat), 1);
            }
            await Play<LingChiGu>(dummy);
            Check(player.GetRelic<SoulLedger>() is { Pending: true } && Sessions() == battle - 1 &&
                Dominion.Limit(player) == 3, "premature expansion " + battle);
            await CombatSmokeCheck.NextPlayerTurn(player, combat);
            Check(Live() == "Byrdonis:6" && Strength() == -2 && Sessions() == battle && Dominion.Limit(player) == (battle == 3 ? 4 : 3),
                "live swap or settlement " + battle);
            GD.Print($"[DominionSwap] {ParentMod.Id} live={Live()} LingChi={Sessions()} slots={Dominion.Limit(player)}");
            if (battle == 3)
            {
                await Bind(await CreatureCmd.Add<TerrorEel>(combat), 2);
                await CombatSmokeCheck.NextPlayerTurn(player, combat);
                Check(Live() == "Byrdonis:6,TerrorEel:2" && Strength() == -4, "four slots must keep both elites");
            }
            await CreatureCmd.Kill(dummy);
            await manager.CheckWinCondition().WaitAsync(TimeSpan.FromSeconds(5));
            Check(!manager.IsInProgress && Saved() == (battle == 3 ? "Byrdonis:6,TerrorEel:2" : "Byrdonis:6"),
                "post-training harvest " + battle);
        }
        combat = await CombatSmokeCheck.EnterEncounter<MockMonsterEncounter>(run);
        Check(Live() == "Byrdonis:6,TerrorEel:2" && Dominion.Limit(player) == 4 && Strength() == -4, "four-slot team on return");
        GD.Print($"[CombatCheck] Dominion swap {ParentMod.Id}: last enemy, JSON, live swap, Soul 0->3, slots 3->4, returned={Live()}");

        if (!TestThings)
        {
            var body = player.Creature;
            var pair = combat.Allies.Where(c => c.PetOwner == player && c.IsAlive && c.HasPower<Ally>()).ToArray();
            await PowerCmd.Apply<StrengthPower>(ctx, body, 4, body, null);
            Check(Strength() == 0, "other Strength should be additive");
            await CreatureCmd.Kill(pair[0]);
            Check(Strength() == 2, "refund after zero crossing");
            await CreatureCmd.Kill(pair[1]);
            Check(Strength() == 4, "other Strength must survive the last death");
            await PowerCmd.Remove<StrengthPower>(body);

            async Task<Creature> RecruitBeetle()
            {
                var foe = await CreatureCmd.Add<ShrinkerBeetle>(combat);
                await CreatureCmd.SetCurrentHp(foe, 2);
                await PowerCmd.Apply<Mark>(ctx, foe, 2, body, player.Deck.Cards.OfType<Book>().Single());
                await foe.GetPower<Mark>()!.AfterSideTurnStart(CombatSide.Enemy, [foe], combat);
                return combat.Allies.Single(c => c.PetOwner == player && c.IsAlive && c.HasPower<Ally>());
            }

            await PowerCmd.Apply<ArtifactPower>(ctx, body, 1, body, null);
            var resisted = await RecruitBeetle();
            Check(Strength() == 0 && !body.HasPower<ArtifactPower>(), "Artifact did not resist the debuff");
            await CreatureCmd.Kill(resisted);
            Check(Strength() == 0, "refunded resisted Strength");
            var cleansed = await RecruitBeetle();
            Check(Strength() == -1, "new occupied slot after Artifact");
            await PowerCmd.Remove<StrengthPower>(body);
            await CreatureCmd.Kill(cleansed);
            Check(Strength() == 0, "refunded cleansed Strength");
            GD.Print($"[DominionBurden] {ParentMod.Id} elite swap -2, two elites -4, death, other Strength, Artifact and cleanse passed");
            return;
        }
        var normal = Things("ThingsScalePeeler");
        var elite = Things("ThingsReverseSalamander");
        var boss = Things("ThingsSnappingJaxtree");
        Check(Dominion.Cost(normal) == 1 && Dominion.Cost(elite) == 2 && Dominion.Cost(boss) == 3 &&
            Dominion.Cost(Things("ThingsSoulRoe")) == 1, "Things costs by identity");
#if !MY_GUZHENREN
        var allowed = ModelDb.All.OfType<MonsterModel>().Where(m => m.GetType().Assembly == normal.GetType().Assembly &&
            Retinue.Allowed(m)).ToArray();
        Check(allowed.Length == 24 && allowed.Count(m => Dominion.Cost(m) == 1) == 18 &&
            allowed.Count(m => Dominion.Cost(m) == 2) == 4 && allowed.All(m => Retinue.Allowed(m.ToMutable())),
            "Things registered/mutable roster: " + string.Join(',', allowed.Select(m => m.GetType().Name)));
        Check(!Retinue.Allowed(Things("ThingsCaveGodBody")) && !Retinue.Allowed(Things("ThingsCaveGodLeftHand")) &&
            !Retinue.Allowed(Things("ThingsTetraConstruct")), "composite or transforming monster admitted");
#endif
        async Task<int> Recruit(MonsterModel model)
        {
            var before = Live();
            var target = await CreatureCmd.Add(model.ToMutable(), combat);
            await Play<Book>(target);
            var mark = target.GetPower<Mark>() ?? throw new InvalidOperationException("[ThingsCapture] no mark on " + model.Id);
            int threshold = mark.Amount;
            Check(threshold > 0 && mark.Applier == player.Creature, "wrong mark owner or amount " + model.Id);
            await CreatureCmd.SetCurrentHp(target, threshold + 1);
            await mark.AfterSideTurnStart(CombatSide.Enemy, [target], combat);
            Check(target.IsAlive && combat.Enemies.Contains(target) && Live() == before, "early capture " + model.Id);
            await CreatureCmd.SetCurrentHp(target, threshold);
            await CombatSmokeCheck.NextPlayerTurn(player, combat);
            Check(!combat.Enemies.Contains(target) && combat.Allies.Any(c => c.IsAlive && c.PetOwner == player &&
                c.HasPower<Ally>() && c.Monster?.Id == model.Id), "no recruit at equality " + model.Id);
            return threshold;
        }
        async Task Restore(string expected)
        {
            Check(Live() == expected, "Things live team");
            await CreatureCmd.Kill(combat.Enemies.Single());
            await manager.CheckWinCondition().WaitAsync(TimeSpan.FromSeconds(5));
            Check(!manager.IsInProgress && Saved() == expected, "Things harvest");
            player.SyncWithSerializedPlayer(JsonSerializer.Deserialize(JsonSerializer.Serialize(player.ToSerializable(), info), info)!);
            Check(Saved() == expected, "Things player JSON");
            combat = await CombatSmokeCheck.EnterEncounter<MockMonsterEncounter>(run);
            Check(Live() == expected && Dominion.Limit(player) == 4, "Things on return");
        }

        int normalHp = await Recruit(normal) + 6;
        Check(Live() == $"TerrorEel:2,ThingsScalePeeler:{normalHp}" && Strength() == -3, "Things normal takeover");
        int eliteHp = await Recruit(elite) + 2;
        await Restore($"ThingsScalePeeler:{normalHp},ThingsReverseSalamander:{eliteHp}");
        Check(Strength() == -3, "Things elite and normal should cost three");
#if !MY_GUZHENREN
        Check(combat.Allies.Where(c => c.PetOwner == player).All(c => c.Block == 0 &&
            !c.Powers.Any(p => p.GetType().Assembly == normal.GetType().Assembly)), "enemy setup on restored allies");
        int bossHp = await Recruit(boss) + normalHp;
        await Restore($"ThingsSnappingJaxtree:{bossHp}");
        Check(Strength() == -3, "Things boss should cost three");
        Check(!player.Creature.HasPower<MegaCrit.Sts2.Core.Models.Powers.FrailPower>(), "friendly Jaxtree cast Frail on owner");
#endif
        GD.Print($"[ThingsCapture] {ParentMod.Id} real cards, above/equal, FIFO, JSON, restored={Live()} passed");
    }
}
#endif
