#if COMBAT_CHECK && !MY_GUZHENREN
using Godot;
using GZR_KZB.Cards;
using GZR_KZB.Powers;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Monsters;
using Strike = MegaCrit.Sts2.Core.Models.Cards.StrikeIronclad;

namespace GZR_KZB.Core;

internal static class WolfSmokeCheck
{
    private static void Require(bool ok, string label)
    {
        if (!ok) throw new InvalidOperationException("Wolf Pack: " + label);
    }

    internal static async Task Run(Player player, CombatState combat)
    {
        var context = new ThrowingPlayerChoiceContext();
        var owner = player.Creature;
        var state = player.PlayerCombatState!;
        int Wolves() => owner.GetPower<WolfPackPower>()?.Amount ?? 0;
        Require(Wolves() == 0, "unexpected pack before the first card");

        // Retain the soul resource, but isolate the results from other attack and draw triggers.
        await CardPileCmd.RemoveFromCombat(state.AllCards.ToArray(), skipVisuals: true);
        foreach (var power in owner.Powers.ToArray())
            if (power is not (SoulPower or SoulMarkPower) && owner.Powers.Contains(power)) await PowerCmd.Remove(power);
        state.ResetEnergy();
        for (var i = 0; i < 16; i++)
            await CardPileCmd.Add(combat.CreateCard<Strike>(player), PileType.Draw, skipVisuals: true);

        async Task Play<T>(Creature? target = null, bool plus = false) where T : CardModel
        {
            var card = combat.CreateCard<T>(player);
            if (plus) { card.UpgradeInternal(silent: true); card.FinalizeUpgradeInternal(); }
            await CardPileCmd.Add(card, PileType.Hand, skipVisuals: true);
            Require(card.Pile == state.Hand && card.CanPlayTargeting(target), $"cannot play {card.Id} at {state.Energy} energy");
            var (energy, stars) = await card.SpendResources();
            var paid = new ResourceInfo { EnergySpent = energy, EnergyValue = energy, StarsSpent = stars, StarValue = stars };
            await card.OnPlayWrapper(context, target, false, paid, skipCardPileVisuals: true).WaitAsync(TimeSpan.FromSeconds(3));
            Require(energy == 1 && card.Pile?.Type == (card is YuLangGu ? PileType.Exhaust : PileType.Discard),
                $"{card.Id} spent {energy}, moved to {card.Pile?.Type}");
        }

        var block = owner.Block;
        await Play<LangGuGu>();
        Require(Wolves() == 0 && owner.Block == block && state.Hand.Cards.Count == 2, "unassisted scouting");

        // The order must follow the selected target. The later automatic hunt must not.
        foreach (var earlier in combat.HittableEnemies.Where(e => e.CurrentHp <= 30).ToArray())
            await CreatureCmd.SetCurrentHp(earlier, earlier.MaxHp);
        var commanded = await CreatureCmd.Add<BigDummy>(combat);
        var wounded = await CreatureCmd.Add<BigDummy>(combat);
        await CreatureCmd.SetCurrentHp(commanded, 200);
        await CreatureCmd.SetCurrentHp(wounded, 30);
        await Play<LangHaoGu>(commanded);
        Require(Wolves() == 1 && commanded.CurrentHp == 191 && wounded.CurrentHp == 30, "first howl must recruit before pursuit");
        await CombatSmokeCheck.NextPlayerTurn(player, combat);
        Require(!owner.HasPower<WolfPackPower>() && commanded.CurrentHp == 191 && wounded.CurrentHp == 28,
            "one automatic hit on the weakest enemy, then the final stack leaves");

        block = owner.Block;
        await Play<LangYanGu>();
        Require(Wolves() == 2 && owner.Block == block + 8, "healing the pack without a Vital Gu");
        await Play<YuLangGu>(commanded);
        Require(Wolves() == 4 && commanded.CurrentHp == 181, "rank 1 wolf king");
        await Play<LangHaoGu>(commanded);
        Require(Wolves() == 5 && commanded.CurrentHp == 164 && wounded.CurrentHp == 28, "full pack order");
        await CombatSmokeCheck.NextPlayerTurn(player, combat);
        Require(Wolves() == 4 && commanded.CurrentHp == 164 && wounded.CurrentHp == 18, "full pack auto-hunt");

        await Play<LangHaoGu>(commanded);
        Require(Wolves() == 5 && commanded.CurrentHp == 147, "rally after attrition");
        await Play<LangHaoGu>(commanded, plus: true);
        Require(Wolves() == 5 && commanded.CurrentHp == 127 && wounded.CurrentHp == 18, "repeat order at cap");
        var cards = state.Hand.Cards.Count;
        block = owner.Block;
        await Play<LangGuGu>(plus: true);
        Require(Wolves() == 5 && state.Hand.Cards.Count == cards + 3 && owner.Block == block + 10,
            "scouting with a full pack");
        GD.Print("[CombatCheck] Wolf Pack: paid orders, weakest target, attrition, recovery, cap and scouting passed");
    }
}
#endif
