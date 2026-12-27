#if COMBAT_CHECK
using Godot;
using GZR_KZB.Cards;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Encounters.Mocks;
using MegaCrit.Sts2.Core.Models.Monsters;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Runs;
using STS2RitsuLib.Cards.DynamicVars;

namespace GZR_KZB.Core;

internal static class SingleKillCheck
{
    private static void Check(bool ok, string reason)
    {
        if (!ok) throw new InvalidOperationException("Sha Gu: " + reason);
    }

    internal static async Task Run()
    {
        var manager = RunManager.Instance;
        manager.CleanUp();
        var (player, run) = OpeningDeckCheck.Fresh();
        try
        {
            manager.SetUpNewSingleplayer(run, false);
            await OpeningDeckCheck.Add(player, ModelDb.Card<ShaGu>());
            var owned = player.Deck.Cards.OfType<ShaGu>().Single();
            var combat = await CombatSmokeCheck.EnterEncounter<MockMonsterEncounter>(run);
            var state = player.PlayerCombatState!;
            var vital = state.AllCards.OfType<ShaGu>().Single();
            var strike = state.AllCards.OfType<StartFinish>().Single();
            Check(owned.Rank == 1 && owned.PermanentDamageBonus == 0 && vital.DeckVersion == owned &&
                vital.DynamicVars.GetComputedValue("Damage") == 8, "unexpected first battle damage or deck link");

            // Leave the encounter's original enemy alive so both linked cards can still be inspected.
            var target = await CreatureCmd.Add<BigDummy>(combat);
            await CreatureCmd.SetCurrentHp(target, 1);
            Check(!target.IsSecondaryEnemy && !target.HasPower<MinionPower>() && combat.Enemies.Contains(target),
                "ineligible target");
            if (strike.Pile != state.Hand) await CardPileCmd.Add(strike, PileType.Hand, skipVisuals: true);
            Check(strike.DeckVersion is StartFinish && strike.Tags.Contains(GuZhenRenTags.JianDao) &&
                strike.Pile == state.Hand && strike.CanPlayTargeting(target), "missing playable Sword starter");
            var (energy, stars) = await strike.SpendResources();
            var paid = new ResourceInfo { EnergySpent = energy, EnergyValue = energy, StarsSpent = stars, StarValue = stars };
            await strike.OnPlayWrapper(new ThrowingPlayerChoiceContext(), target, false, paid, true).WaitAsync(TimeSpan.FromSeconds(4));
            Check(energy == 1 && target.IsDead && CombatManager.Instance.History.CardPlaysFinished.All(e => e.CardPlay.Card is not ShaGu),
                "expected a Sword kill without playing Sha Gu");
            Check(owned.PermanentDamageBonus == 1 && vital.PermanentDamageBonus == 1 && vital.DynamicVars.GetComputedValue("Damage") == 9,
                $"kill did not grow both copies once: deck={owned.PermanentDamageBonus}, battle={vital.PermanentDamageBonus}");

            await CombatSmokeCheck.EnterEncounter<MockMonsterEncounter>(run);
            var next = player.PlayerCombatState!.AllCards.OfType<ShaGu>().Single();
            Check(next != vital && next.DeckVersion == owned && next.PermanentDamageBonus == 1 &&
                next.DynamicVars.GetComputedValue("Damage") == 9, "damage did not carry into the next battle");
            GD.Print("[CombatCheck] Sha Gu: Sword kill, unplayed Vital 8 -> 9, still 9 next battle");
        }
        finally { manager.CleanUp(); }
    }
}
#endif
