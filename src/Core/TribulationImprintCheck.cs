#if COMBAT_CHECK
using System.Text.Json;
using Godot;
using GZR_KZB.Cards;
using GZR_KZB.Relics;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Encounters.Mocks;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Saves.Runs;
using MegaCrit.Sts2.Core.TestSupport;

namespace GZR_KZB.Core;

internal static class TribulationImprintCheck
{
    private static void Check(bool ok, string reason)
    {
        if (!ok) throw new InvalidOperationException("Tribulation imprint: " + reason);
    }

    internal static async Task Party(Player first, Player other)
    {
        var pool = TribulationBalance.Pool;
        var ids = TribulationLedger.Rewards.SelectMany(m => m.Trials).ToArray();
        Check(ids.Length == 33 && ids.Length == pool.Count && ids.Distinct().Count() == ids.Length &&
            pool.All(d => TribulationLedger.Find(d.Id) != null) && TribulationLedger.Rewards.All(m =>
                m.Power().IsCanonical && ModSettingsPage.PathName(m.Path).Length > 0), "incomplete or ambiguous mapping");
        TribulationDefinition Pick(string name) => pool.Single(d => d.Name == name);
        TribulationLedger.Mark Mark(string name) => TribulationLedger.Find(Pick(name).Id)!;
        static TribulationLedger Equip(Player p)
        {
            var ledger = (TribulationLedger)ModelDb.Relic<TribulationLedger>().ToMutable();
            p.AddRelicInternal(ledger, silent: true);
            return ledger;
        }
        var a = Equip(first);
        var b = Equip(other);
        var actual = TribulationBalance.ResolveConflict(Pick("木魅蛊"), Pick("松针"));
        Check(actual.Name == "虚空" && a.Earn(Mark("木魅蛊")) && b.Earn(TribulationLedger.Find(actual.Id)!), "resolved trial");
        Check(a.Earn(Mark("镇锁")) && a.Earn(Mark("关")) && a.Earn(Mark("镇宇")) && !a.Earn(Mark("正常")) &&
            a.DisplayAmount == 4 && b.DisplayAmount == 1, "cap across different trials of the same path");
        await a.BeforeCombatStart();
        await b.BeforeCombatStart();
        await a.BeforeCombatStart();
        Check(first.Creature.GetPowerAmount<MuDaoDaoHenPower>() == 1 && first.Creature.GetPowerAmount<LuDaoDaoHenPower>() == 3 &&
            !first.Creature.HasPower<TouDaoDaoHenPower>() && other.Creature.GetPowerAmount<TouDaoDaoHenPower>() == 1 &&
            !other.Creature.HasPower<MuDaoDaoHenPower>() && !other.Creature.HasPower<LuDaoDaoHenPower>(), "shared or repeated opening");
    }

    internal static async Task Run()
    {
        var manager = RunManager.Instance;
        Check(TestMode.IsOn && !manager.ShouldSave, "requires an isolated test run");
        manager.CleanUp();
        try
        {
            var (player, run) = OpeningDeckCheck.Fresh(seed: "IMPRINT");
            manager.SetUpNewSingleplayer(run, false);
            await OpeningDeckCheck.Add(player, ModelDb.Card<ShaGu>());
            var picker = new AscensionCheck.Picker(player, []);
            using var scope = CardSelectorStack.SetTestSelector(picker);
            TribulationLedger? Ledger() => player.GetRelic<TribulationLedger>();
            async Task Open()
            {
                var combat = await CombatSmokeCheck.EnterEncounter<MockMonsterEncounter>(run);
                if (run.CurrentMapPointHistoryEntry == null)
                    run.AppendToMapPointHistory(MapPointType.Monster, RoomType.Monster, combat.Encounter?.Id);
            }
            async Task Win()
            {
                var room = (CombatRoom)run.CurrentRoom!;
                foreach (var enemy in room.CombatState.Enemies.ToArray()) await CreatureCmd.Kill(enemy);
                await CombatManager.Instance.CheckWinCondition().WaitAsync(TimeSpan.FromSeconds(5));
                Check(room.IsPreFinished && !CombatManager.Instance.IsInProgress, "victory did not finish");
            }
            TribulationLedger.Mark Actual()
            {
                var effect = player.Creature.GetPower<PlayerTribulationPower>();
                if (effect == null || !TribulationSystem.TryDecodeDefinition(effect.Amount, out var definition))
                    throw new InvalidOperationException("Missing actual trial");
                return TribulationLedger.Find(definition.Id)!;
            }

            if (player.GetRelic<Parent.Relics.AbstractKongQiaoRelic>() is { } prior) await RelicCmd.Remove(prior);
            var fifth = await RelicCmd.Obtain<Parent.Relics.KongQiao5>(player);
            fifth.Xp = 5;
            fifth.TribulationState = 1;
            await Open();
            Check(player.Creature.HasPower<PlayerTribulationPower>() && Ledger() == null, "awarded before victory");
            // Abandon a trial, then win a deferred battle using the same aperture.
            fifth.TribulationState = 3;
            await Open();
            Check(!player.Creature.HasPower<PlayerTribulationPower>(), "deferred battle started a trial");
            await Win();
            Check(Ledger() == null && fifth.TribulationState == 3, "stale trial or deferred victory paid");
            fifth.TribulationState = 1;
            await Open();
            var earned = Actual();
            await Win();
            Check(player.GetRelic<Parent.Relics.XianQiao6>() != null && Ledger()?.EarnedPaths == earned.Path,
                "rank change did not pay the final trial exactly once");
            var info = JsonSerializationUtility.GetTypeInfo<SerializablePlayer>();
            player.SyncWithSerializedPlayer(JsonSerializer.Deserialize(JsonSerializer.Serialize(player.ToSerializable(), info), info)!);
            var ledger = player.Relics.OfType<TribulationLedger>().Single();
            var text = ledger.DynamicDescription.GetFormattedText();
            Check(ledger.DisplayAmount == 1 && ledger.EarnedPaths == earned.Path && text.Contains(ModSettingsPage.PathName(earned.Path)) &&
                !text.Contains('{'), "ledger serialization or live tooltip: " + text);
            await Open();
            Check(!player.Creature.HasPower<PlayerTribulationPower>() && player.Creature.GetPower(earned.Power().Id)?.Amount == 1,
                "saved grant missing on the first turn: " + earned.Path);
            await Win();
            Check(ledger.DisplayAmount == 1, "countdown fight awarded another mark");
            var sixth = player.GetRelic<Parent.Relics.XianQiao6>()!;
            sixth.TribulationState = 1;
            sixth.BattlesToNextTribulation = 0;
            await Open();
            var second = Actual();
            await Win();
            Check(sixth.Xp == 1 && ledger.EarnedPaths == earned.Path + "," + second.Path && ledger.DisplayAmount == 2,
                "non-ascending trial missing or double paid");

            // Original Wisdom opens an optional retain picker every turn; Kai grants Thoughts instead.
            foreach (var mark in TribulationLedger.Rewards)
                if (!ledger.EarnedPaths.Split(',').Contains(mark.Path)) ledger.Earn(mark);
            await Open();
            foreach (var mark in TribulationLedger.Rewards)
                Check(player.Creature.GetPower(mark.Power().Id)?.Amount >= 1, "missing opening path: " + mark.Path);
            int selections = picker.Screens.Count;
            await CombatSmokeCheck.NextPlayerTurn(player, ((CombatRoom)run.CurrentRoom!).CombatState);
#if !MY_GUZHENREN
            Check(picker.Screens.Count > selections, "Wisdom never offered retain at end of turn");
#endif
            Check(player.Creature.HasPower<ZhiDaoDaoHenPower>(), "direct Wisdom reset after ending turn");
            GD.Print("[CombatCheck] Tribulation imprint: 33 definitions, party, cap, abandoned/deferred, ascension, save, 12 paths and turn change passed");
        }
        finally { manager.CleanUp(); }
    }
}
#endif
