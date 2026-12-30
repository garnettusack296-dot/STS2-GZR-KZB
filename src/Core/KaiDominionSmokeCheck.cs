#if MY_GUZHENREN && COMBAT_CHECK
using Godot;
using GZR_KZB.Relics;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Acts;
using MegaCrit.Sts2.Core.Models.Encounters.Mocks;
using MegaCrit.Sts2.Core.Models.Monsters;
using MegaCrit.Sts2.Core.Multiplayer;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using StrengthPower = MegaCrit.Sts2.Core.Models.Powers.StrengthPower;

namespace GZR_KZB.Core;

// A parent-only test fixture: NuYiPower is not a cross-parent production dependency.
internal static class KaiDominionSmokeCheck
{
    private static void Check(bool ok, string label)
    {
        if (!ok) throw new InvalidOperationException("Kai dominion: " + label);
    }

    private static void Tip(CardModel card, Player? owner, params MonsterModel[] team)
    {
        var expected = (HoverTip)Dominion.Tip(owner, team);
        var actual = card.HoverTips.OfType<HoverTip>().Single(t => t.Id == expected.Id);
        Check(actual.Description == expected.Description && !actual.Description.Contains('{') &&
            !actual.Description.Contains("GZR_KZB_"), $"hover: {actual.Description} vs {expected.Description}");
    }

    internal static async Task Run(Player previous)
    {
        var player = Player.CreateForNewRun<FangYuanCharacter>(previous.UnlockState, previous.NetId);
        LocalContext.NetId = player.NetId;
        var run = RunState.CreateForTest([player], [ModelDb.Act<Overgrowth>()], seed: "DOMINION");
        RunManager.Instance.SetUpTest(run, new NetSingleplayerGameService(), shouldSave: false);
        try
        {
            Tip(ModelDb.Card<Gu.NuLiGu>().ToMutable(), null);
            var book = run.CreateCard<Gu.NuLiGu>(player);
            Tip(book, player);
            player.Deck.AddInternal(book, silent: true);
            book.SlaveRosterData = "BigDummy:5:;BigDummy:7:;BigDummy:11:;BigDummy:13:;BigDummy:17:";
            Tip(book, player, Enumerable.Repeat<MonsterModel>(ModelDb.Monster<BigDummy>(), 5).ToArray());
            var combat = await CombatSmokeCheck.EnterEncounter<MockMonsterEncounter>(run);
            var context = new ThrowingPlayerChoiceContext();
            Creature[] Team() => combat.Allies.Where(c => c.PetOwner == player && c.IsAlive && c.HasPower<NuLiPower>()).ToArray();
            void Expect(int limit, params (Type Type, int Hp)[] expected)
            {
                var team = Team();
                Check(player.Creature.GetPowerAmount<StrengthPower>() == -team.Sum(c => Dominion.Cost(c.Monster!)),
                    "wrong strength for " + string.Join(',', team.Select(c => c.Monster!.Id.Entry)));
                Check(Dominion.Limit(player) == limit && team.Length == expected.Length &&
                    expected.All(x => team.Any(c => c.Monster?.GetType() == x.Type && c.CurrentHp == x.Hp)),
                    $"limit={limit}, roster={string.Join(',', team.Select(c => $"{c.Monster?.GetType().Name}:{c.CurrentHp}"))}");
                Tip(book, player, team.Select(c => c.Monster!).ToArray());
            }

            // A real Kai mark, not a fake ally or a direct call to our eviction calculator.
            async Task Capture<T>(int hp) where T : MonsterModel
            {
                var existing = Team();
                var target = await CreatureCmd.Add<T>(combat);
                await CreatureCmd.SetCurrentHp(target, hp + 1);
                await PowerCmd.Apply<NuYiPower>(context, target, hp, player.Creature, book);
                var mark = target.GetPower<NuYiPower>()!;
                await mark.AfterSideTurnStart(CombatSide.Enemy, [target], combat);
                Check(target.IsAlive && combat.Enemies.Contains(target) && Team().SequenceEqual(existing), "premature replacement");
                await CreatureCmd.SetCurrentHp(target, hp);
                await mark.AfterSideTurnStart(CombatSide.Enemy, [target], combat);
                Check(!combat.Enemies.Contains(target), "conversion skipped: " + typeof(T).Name);
            }

            Check(Team().Length == 5 && Dominion.Limit(player) == 3 && player.Creature.GetPowerAmount<StrengthPower>() == -5,
                "legacy roster should pay for five actual slots without being trimmed");
            await Capture<Byrdonis>(4); // Retire four, donate only 5, keep the newest dummy.
            Expect(3, (typeof(BigDummy), 17), (typeof(Byrdonis), 9));
            var ledger = player.GetRelic<SoulLedger>() ?? await RelicCmd.Obtain<SoulLedger>(player);
            ledger.Sessions = 3;
            await Capture<Byrdonis>(2);
            Expect(4, (typeof(Byrdonis), 9), (typeof(Byrdonis), 19));
            ledger.Sessions = 10;
            ledger.Inherited = true; // Skip the six-session recipe popup in this roster-only fixture.
            ledger.Legacy = 3;
            await Capture<CeremonialBeast>(3);
            Expect(5, (typeof(Byrdonis), 19), (typeof(CeremonialBeast), 12));
            await book.AfterCombatEnd((CombatRoom)run.CurrentRoom!);
            Check(book.SlaveRosterData.StartsWith("Byrdonis:19:", StringComparison.Ordinal) &&
                book.SlaveRosterData.Split(';') is [_, var last] && last.StartsWith("CeremonialBeast:12:", StringComparison.Ordinal),
                "native saved order: " + book.SlaveRosterData);
            combat = await CombatSmokeCheck.EnterEncounter<MockMonsterEncounter>(run);
            Expect(5, (typeof(Byrdonis), 19), (typeof(CeremonialBeast), 12));
            GD.Print("[CombatCheck] Kai dominion: 5 legacy, 3/4/5 slots, first donor only, elite + boss persisted");
        }
        finally { RunManager.Instance.CleanUp(); }
        await DominionSwapCheck.Run(previous);
    }
}
#endif
