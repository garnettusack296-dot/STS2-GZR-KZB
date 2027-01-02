#if COMBAT_CHECK && !MY_GUZHENREN
using Godot;
using GZR_KZB.Cards;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Acts;
using MegaCrit.Sts2.Core.Models.Encounters;
using MegaCrit.Sts2.Core.Models.Monsters;
using MegaCrit.Sts2.Core.Multiplayer;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Unlocks;
using MegaCrit.Sts2.Core.ValueProps;
using Dazed = MegaCrit.Sts2.Core.Models.Cards.Dazed;
using PersonalHivePower = MegaCrit.Sts2.Core.Models.Powers.PersonalHivePower;

namespace GZR_KZB.Core;

internal static class RetinueHiveCheck
{
    internal static async Task Run()
    {
        var previous = LocalContext.NetId;
        try
        {
            var host = await Fight(1);
            var guest = await Fight(2);
            if (host != guest) throw new InvalidOperationException("Retinue Hive: viewer changed combat or draw order");
            GD.Print("[RetinueHive] Entomancer, two offline views: P2 retainer, two automatic hits, owner-only Dazed and matching RNG passed");
        }
        finally { LocalContext.NetId = previous; }
    }

    private static async Task<string> Fight(ulong viewer)
    {
        var ally = Player.CreateForNewRun<FangYuanCharacter>(UnlockState.all, 1);
        var owner = Player.CreateForNewRun<FangYuanCharacter>(UnlockState.all, 2);
        var run = RunState.CreateForTest([ally, owner], [ModelDb.Act<Overgrowth>()], seed: "RETINUE-HIVE");
        LocalContext.NetId = viewer;
        RunManager.Instance.SetUpTest(run, new NetSingleplayerGameService(), shouldSave: false);
        try
        {
            LocalContext.NetId = viewer;
            var book = run.CreateCard<YuLangGu>(owner);
            book.SaveRoster([new RetainerRecord(ModelDb.Monster<ShrinkerBeetle>().Id, 50, 50, 9)]);
            owner.Deck.AddInternal(book, silent: true);
            var combat = await CombatSmokeCheck.EnterEncounter<EntomancerElite>(run);
            var enemy = combat.Enemies.Single(e => e.Monster is Entomancer);
            var fighter = Retinue.Team(owner).Single();
            static int Count(Player p) => p.PlayerCombatState!.AllCards.OfType<Dazed>().Count();
            static string Draw(Player p) => string.Join(',', p.PlayerCombatState!.DrawPile.Cards.Select(c => c.Id.Entry));
            void Check(bool ok, string step)
            {
                if (!ok) throw new InvalidOperationException($"Retinue Hive: {step}, viewer={viewer}, hp={enemy.CurrentHp}/{enemy.MaxHp}, Dazed={Count(ally)}/{Count(owner)}");
            }

            Check(enemy.GetPowerAmount<PersonalHivePower>() == 1 && fighter.Player == null && fighter.PetOwner == owner &&
                enemy.CurrentHp == enemy.MaxHp - 9 && Count(ally) == 0 && Count(owner) == 1 &&
                owner.PlayerCombatState!.DrawPile.Cards.OfType<Dazed>().Single().Owner == owner, "opening retainer attack");
            var opening = Draw(owner);
            await CombatSmokeCheck.NextPlayerTurn(ally, combat);
            Check(fighter.IsAlive && enemy.CurrentHp == enemy.MaxHp - 18 && Count(ally) == 0 && Count(owner) == 2,
                "next turn retainer attack");

            // The same Hive must still ignore non-attacks and penalize the player who attacks directly.
            var context = new ThrowingPlayerChoiceContext();
            await CreatureCmd.Damage(context, enemy, 1, ValueProp.Unpowered, fighter);
            Check(Count(ally) == 0 && Count(owner) == 2, "unpowered hit");
            await CreatureCmd.Damage(context, enemy, 1, ValueProp.Move, ally.Creature);
            Check(Count(ally) == 1 && Count(owner) == 2, "direct player attack");
            return $"{opening}:{Draw(ally)}:{Draw(owner)}:{enemy.CurrentHp}:{fighter.CurrentHp}:{OpeningDeckCheck.StreamState(run)}";
        }
        finally { RunManager.Instance.CleanUp(); }
    }
}
#endif
