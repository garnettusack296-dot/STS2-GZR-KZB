#if COMBAT_CHECK && !MY_GUZHENREN
using Godot;
using GZR_KZB.Cards;
using GZR_KZB.Powers;
using GZR_KZB.Shazhao;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Encounters;
using MegaCrit.Sts2.Core.Models.Encounters.Mocks;
using MegaCrit.Sts2.Core.Models.Monsters;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.TestSupport;
using MegaCrit.Sts2.Core.ValueProps;
using Strike = MegaCrit.Sts2.Core.Models.Cards.StrikeIronclad;

namespace GZR_KZB.Core;

internal static class RetinueCheck
{
    internal static async Task Run(Player player, CombatState combat, RunState run)
    {
        var ctx = new ThrowingPlayerChoiceContext();
        var manager = CombatManager.Instance;
        var body = player.Creature;
        var dummy = combat.Enemies.Single();
        int Wolves() => body.GetPower<WolfPackPower>()?.Amount ?? 0;
        int Mark(Creature target) => target.GetPower<BindMarkPower>()?.Amount ?? 0;
        Creature[] Team() => combat.Allies.Where(c => c.IsAlive && c.PetOwner == player && c.HasPower<RetainerPower>()).ToArray();
        void Check(bool ok, string detail)
        {
            if (!ok) throw new InvalidOperationException($"Retinue: {detail}; round={combat.RoundNumber}, hp={body.CurrentHp}, " +
                $"block={body.Block}, wolves={Wolves()}, team={string.Join(',', Team().Select(c => c.CurrentHp))}");
        }
        Check(TestMode.IsOn && !RunManager.Instance.ShouldSave && combat.Encounter is MockMonsterEncounter,
            "requires an isolated unsaved mock run");
        var vital = run.CreateCard<YuLangGu>(player);
        await CardPileCmd.Add(vital, PileType.Deck, skipVisuals: true);
        Check(player.Deck.Cards.OfType<YuLangGu>().Single() == vital, "missing permanent vital");

        async Task Enter()
        {
            combat = await CombatSmokeCheck.EnterEncounter<MockMonsterEncounter>(run);
            dummy = combat.Enemies.Single();
            Check(Wolves() == 0 && player.Deck.Cards.OfType<YuLangGu>().Single() == vital, "pack or duplicate vital crossed fights");
            await CreatureCmd.SetCurrentHp(dummy, 200);
        }
        async Task Play<T>(Creature? target = null, int rank = 1) where T : CardModel
        {
            var state = player.PlayerCombatState!;
            CardModel card = typeof(T) == typeof(YuLangGu) ? state.AllCards.OfType<YuLangGu>().Single() : combat.CreateCard<T>(player);
            for (var i = card.CurrentUpgradeLevel + 1; i < rank; i++) { card.UpgradeInternal(silent: true); card.FinalizeUpgradeInternal(); }
            if (card.Pile != state.Hand) await CardPileCmd.Add(card, PileType.Hand, skipVisuals: true);
            Check(card.Pile == state.Hand && card.CanPlayTargeting(target), $"unplayable {card.Id} at {state.Energy} energy");
            var before = state.Energy;
            var (energy, stars) = await card.SpendResources();
            Check(energy == (card is BaiBaShiNu ? 2 : 1) && state.Energy == before - energy, $"{card.Id} spent {energy}");
            var paid = new ResourceInfo { EnergySpent = energy, EnergyValue = energy, StarsSpent = stars, StarValue = stars };
            await card.OnPlayWrapper(ctx, target, false, paid, true).WaitAsync(TimeSpan.FromSeconds(4));
            if (card is YuLangGu gu) Check(gu.Rank == rank && !gu.Keywords.Contains(CardKeyword.Exhaust) &&
                gu.Pile == state.DiscardPile, $"rank {gu.Rank} vital moved to {gu.Pile?.Type}");
        }
        async Task<Creature> Bind(int hp, int rank = 1)
        {
            var target = await CreatureCmd.Add<ShrinkerBeetle>(combat);
            await CreatureCmd.SetCurrentHp(target, hp);
            await Play<YuLangGu>(target, rank);
            Check(target.IsAlive && combat.Enemies.Contains(target) && target.GetPower<BindMarkPower>()?.Applier == body &&
                 Mark(target) == 6 + 3 * rank, $"rank {rank}: mark={Mark(target)}, hp={target.CurrentHp}");
            return target;
        }
        async Task KillDummy()
        {
            await CreatureCmd.SetCurrentHp(dummy, 1);
            await Play<Strike>(dummy);
            Check(dummy.IsDead, "dummy survived Strike");
        }
        async Task Finish()
        {
            await KillDummy();
            await manager.CheckWinCondition().WaitAsync(TimeSpan.FromSeconds(5));
            Check(!manager.IsInProgress && run.CurrentRoom is CombatRoom { IsPreFinished: true }, "kill did not resolve combat");
        }
        Task Hit(int damage) => DamageCmd.Attack(damage).FromMonster(dummy.Monster!).WithNoAttackerAnim().Execute(ctx);

        // The same discarded card can mark two different enemies. Only one will survive our turn.
        await Enter();
        await PlayerCmd.GainEnergy(2, player);
        var recruit = await Bind(23);
        Check(recruit.CurrentHp == 13 && Wolves() == 2, "rank one damage or rally");
        var victim = await Bind(14);
        await Play<LangHunGu>();
        Check(Mark(recruit) == 13 && Mark(victim) == 13 && Mark(dummy) == 0, "Wolf Soul must only add four to existing marks");
        await Play<StartHunt>(victim);
        Check(victim.CurrentHp == 1 && Team().Length == 0, "Hunt killed or recruited early");
        await Play<Strike>(victim);
        Check(victim.IsDead && recruit.CurrentHp == 13, "an ordinary attack must still kill a marked enemy");
        var wolves = Wolves();
        await CombatSmokeCheck.NextPlayerTurn(player, combat);
        Check(!combat.Enemies.Contains(recruit) && Team() is [{ Monster: ShrinkerBeetle, CurrentHp: 13 }] &&
            Wolves() == wolves - 1, "threshold capture, pack interference or attrition");
        await Finish();
        GD.Print("[CombatCheck] Retinue: discard replay, 9->13 marks, Hunt mercy, deliberate kill and capture at equality passed");

        await Enter();
        Check(Team() is [{ Monster: ShrinkerBeetle, CurrentHp: 13 }], "missing or healed recruit on return");
        var first = Team().Single();
        await Play<BaiBaShiNu>();
        Check(dummy.CurrentHp == 180, "one retainer without wolves should deal 17 + 3");
        await CombatSmokeCheck.NextPlayerTurn(player, combat);
        Check(dummy.CurrentHp < 180 && first.CurrentHp == 13, "no automatic attack with the pack gone");
        var hp = body.CurrentHp;
        await CreatureCmd.Damage(ctx, body, 1, ValueProp.Unpowered, body);
        Check(body.CurrentHp == hp - 1 && first.CurrentHp == 13, "redirected self-damage");
        await CreatureCmd.GainBlock(body, 4, ValueProp.Unpowered, null);
        await Hit(7);
        Check(body.Block == 0 && body.CurrentHp == hp - 1 && first.CurrentHp == 10, "guard must follow Block");
        await Hit(12);
        Check(Team().Length == 0 && body.CurrentHp == hp - 3, "guard death or two excess damage lost");
        await Finish();
        GD.Print("[CombatCheck] Retinue: same monster and HP, army 20, automatic attack, self-damage, Block and overflow passed");

        // No spare target: the pack must stand down and the final capture itself must end the room.
        await Enter();
        Check(Team().Length == 0, "dead retainer returned");
        // The real aperture advances the deck copy between these victories.
        Check(vital.Rank >= 2, "expected aperture progression on the persistent Vital Gu");
        var last = await Bind(4, vital.Rank);
        await KillDummy();
        Check(last.CurrentHp == 1 && Wolves() == 2 && manager.IsInProgress, "vital did not mark before lethal damage");
        var ended = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        void OnEnd(CombatRoom room) { if (room.CombatState == combat) ended.TrySetResult(); }
        manager.CombatEnded += OnEnd;
        try
        {
            manager.SetReadyToEndTurn(player, false);
            await ended.Task.WaitAsync(TimeSpan.FromSeconds(5));
        }
        finally { manager.CombatEnded -= OnEnd; }
        Check(!manager.IsInProgress && run.CurrentRoom is CombatRoom { IsPreFinished: true }, "last capture did not finish");

        await Enter();
        Check(Team() is [{ Monster: ShrinkerBeetle, CurrentHp: 1 }], "last enemy was killed instead of recruited");
        var oldest = Team().Single();
        await PlayerCmd.GainEnergy(1, player);
        for (var hpLeft = 2; hpLeft <= 5; hpLeft++) await Bind(9 + vital.Rank + hpLeft, vital.Rank);
        await CombatSmokeCheck.NextPlayerTurn(player, combat);
        Check(Team().Select(c => c.CurrentHp).Order().SequenceEqual([1, 2, 3, 4, 5]), "four simultaneous recruits");
        var newest = await Bind(36, rank: 9);
        Check(newest.CurrentHp == 18, "rank nine damage");
        await CombatSmokeCheck.NextPlayerTurn(player, combat);
        Check(!Team().Contains(oldest) && Team().Select(c => c.CurrentHp).Order().SequenceEqual([2, 3, 4, 5, 19]),
            "sixth recruit must inherit the oldest survivor's one HP");
        var line = Team();
        var reserves = line.Skip(1).Select(c => c.CurrentHp).ToArray();
        hp = body.CurrentHp;
        await Hit(line[0].CurrentHp + 2);
        Check(line[0].IsDead && body.CurrentHp == hp - 2 && Team().Select(c => c.CurrentHp).SequenceEqual(reserves),
            "overflow must return to the player, not drain the next retainer");
        var survivingGuard = Team()[0];
        var hpBefore = survivingGuard.CurrentHp;
        var defended = body.Block;
        await PlayerCmd.GainEnergy(2, player);
        await Play<LangYanGu>();
        Check(survivingGuard.CurrentHp == hpBefore + 6 && body.CurrentHp == hp - 2 && body.Block == defended + 8,
            "smoke must heal the front retainer, not its owner");
        await Play<LangGuGu>();
        Check(body.Block == defended + 18, "sight must count 5 combined units");
        await Finish();
        GD.Print("[CombatCheck] Retinue: final capture won the room, 1 HP returned, 33 marks, cap five and oldest transfer passed");

        // Bring the actual survivors into a real boss encounter. Use a controlled
        // HP window to isolate capture from the strength of the test deck.
        combat = await CombatSmokeCheck.EnterEncounter<CeremonialBeastBoss>(run);
        var beast = combat.Enemies.Single();
        Check(Team().Length == 4 && Team()[0].CurrentHp == hpBefore + 6 && beast.Monster is CeremonialBeast,
            "lost permanent healing or wrong boss");
        await CreatureCmd.SetCurrentHp(beast, 45);
        await Play<YuLangGu>(beast, rank: 9);
        Check(Mark(beast) == 33 && beast.CurrentHp == 27, "real boss binding");
        var bossWin = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        void OnBossEnd(CombatRoom room) { if (room.CombatState == combat) bossWin.TrySetResult(); }
        manager.CombatEnded += OnBossEnd;
        try
        {
            manager.SetReadyToEndTurn(player, false);
            await bossWin.Task.WaitAsync(TimeSpan.FromSeconds(5));
        }
        finally { manager.CombatEnded -= OnBossEnd; }
        Check(vital.Roster.Count == 5 && vital.Roster.Last().Id == beast.Monster!.Id && vital.Roster.Last().Hp == 27,
            "boss was killed or lost on victory");
        await Enter();
        Check(Team().Last() is { Monster: CeremonialBeast, CurrentHp: 27 } && Team().Length == 5, "boss did not return");
        await CombatSmokeCheck.NextPlayerTurn(player, combat);
        var expected = Team().Sum(c => c.GetPower<RetainerPower>()!.Amount);
        Check(dummy.CurrentHp == 200 - expected, "formation did not attack once each");
        GD.Print($"[CombatCheck] Retinue: smoke +6, sight cap, Ceremonial Beast 45->27 recruited and restored; 5 retainers dealt {expected}");
    }
}
#endif
