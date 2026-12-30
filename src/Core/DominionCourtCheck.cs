#if COMBAT_CHECK
using Godot;
using GZR_KZB.Cards;
using GZR_KZB.Relics;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Acts;
using MegaCrit.Sts2.Core.Models.Encounters.Mocks;
using MegaCrit.Sts2.Core.Models.Monsters;
using MegaCrit.Sts2.Core.Multiplayer;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.TestSupport;
using MegaCrit.Sts2.Core.Unlocks;
using STS2RitsuLib.Data;
using StrengthPower = MegaCrit.Sts2.Core.Models.Powers.StrengthPower;

namespace GZR_KZB.Core;

// A bounded stress comparison, not a win-rate assertion. Start at the strongest
// HP the two selected monsters can have at this ascension, then only end turns.
internal static class DominionCourtCheck
{
    internal static async Task Run()
    {
        if (!TestMode.IsOn) throw new InvalidOperationException("Requires isolated test mode");
        var settings = ModDataStore.For(Entry.ModId).Get<GzrKzbSettings>("settings");
        var previous = settings.CourtDifficulty;
        try
        {
            settings.CourtDifficulty = "normal";
            foreach (var limit in new[] { 3, 5 })
            {
                var player = Player.CreateForNewRun<FangYuanCharacter>(UnlockState.all, 1);
                LocalContext.NetId = player.NetId;
                var run = RunState.CreateForTest([player], [ModelDb.Act<Overgrowth>()], seed: "SPRING");
                RunManager.Instance.SetUpTest(run, new NetSingleplayerGameService(), shouldSave: false);
                try { await Observe(player, run, limit); }
                finally { RunManager.Instance.CleanUp(); }
            }
        }
        finally { settings.CourtDifficulty = previous; }
    }

    private static async Task Observe(Player player, RunState run, int limit)
    {
        await CombatSmokeCheck.EnterEncounter<MockMonsterEncounter>(run);
        if (limit == 5)
        {
            var soul = await RelicCmd.Obtain<SoulLedger>(player);
            soul.Sessions = 10;
            soul.Inherited = true;
            soul.Legacy = 3; // No Wisdom end-turn card picker in the zero-input sample.
        }
#if MY_GUZHENREN
        var book = run.CreateCard<Gu.NuLiGu>(player);
        book.SlaveRosterData = "Aeonglass:512:" + (limit == 5 ? ";MechaKnight:300:" : "");
#else
        var book = run.CreateCard<YuLangGu>(player);
        // Use each recruit's upper allowed attack: min(25, 8 + MaxHp / 20 + 5).
        var roster = new List<RetainerRecord> { new(ModelDb.Monster<Aeonglass>().Id, 512, 512, 25) };
        if (limit == 5) roster.Add(new(ModelDb.Monster<MechaKnight>().Id, 300, 300, 25));
        book.SaveRoster(roster);
#endif
        for (int i = 1; i < 9; i++) { book.UpgradeInternal(silent: true); book.FinalizeUpgradeInternal(); }
        player.Deck.AddInternal(book, silent: true);
        var combat = await CombatSmokeCheck.EnterEncounter<Parent.Encounters.LongGongEncounter>(run);
        var manager = CombatManager.Instance;
        var boss = combat.Enemies.Single(c => c.Monster is Parent.Monsters.LongGong);
        var allies = combat.Allies.Where(c => c.PetOwner == player && c.IsAlive).ToArray();
        int total = allies.Sum(c => c.CurrentHp);
        if (Dominion.Limit(player) != limit || allies.Sum(c => Dominion.Cost(c.Monster!)) != limit ||
            total != (limit == 5 ? 812 : 512)) throw new InvalidOperationException($"Command sample: {limit} slots, HP {total}");
        int openingStrength = player.Creature.GetPowerAmount<StrengthPower>();
        if (openingStrength != -limit) throw new InvalidOperationException($"Command sample: {limit} slots, Strength {openingStrength}");
        int turns = 0;
        while (turns < 30 && manager.IsInProgress && player.Creature.IsAlive && boss.IsAlive)
        {
            var round = combat.RoundNumber;
            var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            void Next(CombatState s) { if (s == combat && s.CurrentSide == CombatSide.Player && s.RoundNumber > round) done.TrySetResult(); }
            void End(CombatRoom room) { if (room.CombatState == combat) done.TrySetResult(); }
            manager.TurnStarted += Next;
            manager.CombatEnded += End;
            try
            {
                turns++;
                manager.SetReadyToEndTurn(player, false);
                await done.Task.WaitAsync(TimeSpan.FromSeconds(5));
            }
            finally { manager.TurnStarted -= Next; manager.CombatEnded -= End; }
        }
        GD.Print($"[DominionCourt] {ParentMod.Id} slots={limit} strength={openingStrength} start={total} passes={turns} player={player.Creature.CurrentHp} " +
                 $"boss={boss.CurrentHp} survivors={allies.Count(c => c.IsAlive)} ended={!manager.IsInProgress}");
    }
}
#endif
