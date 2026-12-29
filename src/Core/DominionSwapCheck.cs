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
        SampleTraining();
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
                $"sessions={Sessions()} slots={Dominion.Limit(player)}");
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
        Check(Live() == "Byrdonis:2", "first elite missing on return");
        await LastEnemy(3, "TerrorEel:5");
        var info = JsonSerializationUtility.GetTypeInfo<SerializablePlayer>();
        player.SyncWithSerializedPlayer(JsonSerializer.Deserialize(JsonSerializer.Serialize(player.ToSerializable(), info), info)!);
        Check(Saved() == "TerrorEel:5" && Sessions() == 0, "player JSON after second elite");

        // Repeat the three-slot swap with another enemy alive, then earn slot four without setting Sessions.
        for (int battle = 1; battle <= 3; battle++)
        {
            combat = await CombatSmokeCheck.EnterEncounter<MockMonsterEncounter>(run);
            var dummy = combat.Enemies.Single();
            Check(Live() == (battle == 1 ? "TerrorEel:5" : "Byrdonis:6"), "restored team before training " + battle);
            if (battle == 1)
            {
                Check(SoulPower.Current(player.Creature) == 0, "expected zero starting Soul");
                await Bind(await CreatureCmd.Add<Byrdonis>(combat), 1);
            }
            await Play<LingChiGu>(dummy);
            Check(player.GetRelic<SoulLedger>() is { Pending: true } && Sessions() == battle - 1 &&
                Dominion.Limit(player) == 3, "premature expansion " + battle);
            await CombatSmokeCheck.NextPlayerTurn(player, combat);
            Check(Live() == "Byrdonis:6" && Sessions() == battle && Dominion.Limit(player) == (battle == 3 ? 4 : 3),
                "live swap or settlement " + battle);
            GD.Print($"[DominionSwap] {ParentMod.Id} live={Live()} LingChi={Sessions()} slots={Dominion.Limit(player)}");
            if (battle == 3)
            {
                await Bind(await CreatureCmd.Add<TerrorEel>(combat), 2);
                await CombatSmokeCheck.NextPlayerTurn(player, combat);
                Check(Live() == "Byrdonis:6,TerrorEel:2", "four slots must keep both elites");
            }
            await CreatureCmd.Kill(dummy);
            await manager.CheckWinCondition().WaitAsync(TimeSpan.FromSeconds(5));
            Check(!manager.IsInProgress && Saved() == (battle == 3 ? "Byrdonis:6,TerrorEel:2" : "Byrdonis:6"),
                "post-training harvest " + battle);
        }
        combat = await CombatSmokeCheck.EnterEncounter<MockMonsterEncounter>(run);
        Check(Live() == "Byrdonis:6,TerrorEel:2" && Dominion.Limit(player) == 4, "four-slot team on return");
        GD.Print($"[CombatCheck] Dominion swap {ParentMod.Id}: last enemy, JSON, live swap, Soul 0->3, slots 3->4, returned={Live()}");
    }
}
#endif
