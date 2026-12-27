#if COMBAT_CHECK
using Godot;
using GZR_KZB.Events;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Acts;
using MegaCrit.Sts2.Core.Models.Encounters.Mocks;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.TestSupport;
using MegaCrit.Sts2.Core.Unlocks;
#if MY_GUZHENREN
using Court = MyGuZhenRen.Acts.MyGuZhenRenFinalAct;
#else
using Court = GuZhenRen.Acts.GuZhenRenFinalAct;
#endif

namespace GZR_KZB.Core;

internal static class CultivationPaceCheck
{
    // Both workshop apertures expose these saved states. Never write them in the fixture.
    private const int Pending = 1, Countdown = 2;
    private readonly record struct Pace(int SixFloor, int SixWin, int NineFloor, int BeforeLongGong);

    private static void Check(bool ok, string reason)
    {
        if (!ok) throw new InvalidOperationException("Cultivation pace: " + reason);
    }

    internal static async Task Run()
    {
        Check(TestMode.IsOn && !RunManager.Instance.IsInProgress && !CombatManager.Instance.IsInProgress,
            "requires idle TestMode");
        GD.Print($"[CombatCheck] Pace: {ParentMod.Id} A0 scripted wins, NOT played runs. " +
            "Same rooms per pair; conditional offers, not event odds. No combat effects, extra rewards or deferrals.");

        // A ancient, M monster, ? noncombat event, S shop, R rest, E elite, T treasure, B boss.
        // Floors include the ancient and boss. Court is rest -> shop -> Long Gong (not fought).
        await Pair("combat", ["AM?MMMEMETMMEMMRB", "AM?MMMEMTMEMEMRB", "AM?MMMETMEMEMRB", "RSB"],
            new(14, 11, 40, 9), new(13, 10, 38, 9));
        await Pair("balanced", ["AM?MSMERMT?MEM?RB", "AM?MSMERTM?EMMRB", "AM?MSMETRMMEMRB", "RSB"],
            new(19, 10, 0, 8), new(19, 10, 48, 9));
        await Pair("explore", ["AM?MS?ER?TM?RM?RB", "AM?MS?ERT?M?M?RB", "AM?MS?ET?RM?MRB", "RSB"],
            new(28, 10, 0, 7), new(21, 8, 0, 8));
    }

    private static async Task Pair(string name, string[] acts, Pace baseline, Pace offered)
    {
        var rooms = string.Concat(acts[..3]);
        int Count(char code) => rooms.Count(c => c == code);
        GD.Print($"[CombatCheck] Pace: {name} A1-3 floors={rooms.Length} monsters={Count('M')} elites={Count('E')} " +
            $"bosses={Count('B')} events={Count('?')} shops={Count('S')} rests={Count('R')} treasures={Count('T')} " +
            $"ancients={Count('A')}; A4 rest+shop, stop before boss; {string.Join('/', acts)}");
        foreach (var offers in new[] { false, true })
        {
            var expected = offers ? offered : baseline;
            var actual = await Replay(name, acts, offers);
            Check(actual == expected, $"{name} offers={offers}: {actual}, expected {expected}");
        }
    }

    private static async Task<Pace> Replay(string name, string[] acts, bool offers)
    {
        var manager = RunManager.Instance;
        var previous = LocalContext.NetId;
        var player = Player.CreateForNewRun<FangYuanCharacter>(UnlockState.all, 1);
        Parent.Relics.AbstractKongQiaoRelic Current() => player.Relics.OfType<Parent.Relics.AbstractKongQiaoRelic>().Single();
        try
        {
            LocalContext.NetId = player.NetId;
            var run = RunState.CreateForNewRun([player], [ModelDb.Act<Overgrowth>().ToMutable(), ModelDb.Act<Hive>().ToMutable(),
                ModelDb.Act<Glory>().ToMutable(), ModelDb.Act<Court>().ToMutable()], [], GameMode.Standard, false, 0, "PACE");
            manager.SetUpNewSingleplayer(run, shouldSave: false);
            // RelicCmd.Obtain records discoveries and the parent plays rank voices only for the local viewer.
            LocalContext.NetId = null;
            Check(Current() is { Rank: 1, Xp: 0 } && run.Acts[3].BossEncounter is Parent.Encounters.LongGongEncounter,
                "unexpected starter aperture or Court boss");

            int floor = 0, wins = 0, trials = 0, six = 0, sixWin = 0, nine = 0, training = 0, invite = 0, saved = 0;
            var endRanks = new int[3];
            for (int act = 0; act < acts.Length; ++act)
            {
                run.CurrentActIndex = act;
                Check(acts[act].Length == run.Act.GetNumberOfFloors(false), $"act {act + 1} floor budget changed");
                foreach (var step in acts[act])
                {
                    run.ActFloor++;
                    floor++;
                    if (act == 3 && step == 'B') break;
                    if (offers && step == '?' && act == 0 && training == 0)
                    {
                        Check(await EncounterPaths.Train(player, false) && Current() is { Rank: 3, Xp: 0 },
                            "first event: expected two XP from rank two");
                        training = floor;
                    }
                    if (offers && step == '?' && act == 1 && invite == 0 && Current().Rank >= 6)
                    {
                        var aperture = Current();
                        var progress = (aperture.Rank, aperture.Xp);
                        saved = aperture.BattlesToNextTribulation;
                        Check(aperture.TribulationState == Countdown && saved is 1 or 2 && EncounterPaths.Invite(player) &&
                              Current() is { TribulationState: Pending, BattlesToNextTribulation: 0 } &&
                              (Current().Rank, Current().Xp) == progress,
                            $"F{floor}: invitation must schedule, not clear, a trial");
                        invite = floor;
                    }
                    if (step is not ('M' or 'E' or 'B')) continue;

                    // Feed only the real victory callback. A pending trial counts as won here, not at the event.
                    EncounterModel encounter = step switch
                    {
                        'M' => ModelDb.Encounter<MockMonsterEncounter>(),
                        'E' => ModelDb.Encounter<MockEliteEncounter>(),
                        _ => ModelDb.Encounter<MockBossEncounter>()
                    };
                    var before = Current();
                    var (rank, xp, due) = (before.Rank, before.Xp, before.TribulationState == Pending);
                    await before.AfterCombatVictory(new CombatRoom(encounter.ToMutable(), run));
                    wins++;
                    if (due) trials++;
                    var after = Current();
                    if (!due && rank >= 6)
                        Check(after.Rank == rank && after.Xp == xp, $"F{floor}: advanced without a trial");
                    if (after.Rank == 6 && six == 0)
                    {
                        Check(rank == 5 && due && after is { Xp: 0, TribulationState: Countdown, BattlesToNextTribulation: 2 },
                            $"F{floor}: wrong ascension or initial countdown");
                        (six, sixWin) = (floor, wins);
                    }
                    if (after.Rank == 9 && nine == 0) nine = floor;
                    if (step == 'B') endRanks[act] = after.Rank;
                }
            }
            var final = Current();
            Check((training != 0) == offers && (invite != 0) == offers && final.Rank == endRanks[2],
                "missing offer or unexpected advancement in Court");
            GD.Print($"[CombatCheck] Pace: {name} offers={offers} trainF={training} inviteF={invite} savedWins={saved} " +
                $"wins={wins} trials={trials} sixF={six} sixWin={sixWin} nineF={(nine == 0 ? "-" : nine.ToString())} " +
                $"endRanks={string.Join('/', endRanks)} beforeLongGong={final.Rank} xp={final.Xp} " +
                $"pending={final.TribulationState == Pending} countdown={final.BattlesToNextTribulation}");
            return new(six, sixWin, nine, final.Rank);
        }
        finally
        {
            LocalContext.NetId = player.NetId;
            try { manager.CleanUp(); }
            finally { LocalContext.NetId = previous; }
        }
    }
}
#endif
