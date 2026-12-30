#if COMBAT_CHECK
using Godot;
using GZR_KZB.Cards;
using GZR_KZB.Powers;
using GZR_KZB.Relics;
using GZR_KZB.Shazhao;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Monsters;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using Strike = MegaCrit.Sts2.Core.Models.Cards.StrikeIronclad;

namespace GZR_KZB.Core;

internal static class SoulMovesSmokeCheck
{
    private static void Require(bool ok, string label)
    {
        if (!ok) throw new InvalidOperationException("Soul moves: " + label);
    }

    // The caller supplies a fresh MockMonsterEncounter. Do not advance the turn:
    // end-of-turn hunts and start-of-turn inheritance are tested separately.
    internal static async Task Run(Player player, CombatState combat)
    {
        var context = new ThrowingPlayerChoiceContext();
        var body = player.Creature;
        var state = player.PlayerCombatState!;
        int Souls() => SoulPower.Current(body);
        int Luck() => body.GetPower<YunDaoDaoHenPower>()?.Amount ?? 0;
        await CardPileCmd.RemoveFromCombat(state.AllCards.ToArray(), skipVisuals: true);
        for (var i = 0; i < 8; ++i)
            await CardPileCmd.Add(combat.CreateCard<Strike>(player), PileType.Draw, skipVisuals: true);
        await PlayerCmd.GainEnergy(20, player);

        async Task Play<T>(int cost, Creature? target = null, bool plus = false) where T : ExtensionShaZhaoCardBase
        {
            var card = combat.CreateCard<T>(player);
            Require(card.Tags.First() == ExpansionDaoTags.HunDao && card.IsUpgradable, $"tag or upgrade: {card.Id}");
            if (plus) { card.UpgradeInternal(silent: true); card.FinalizeUpgradeInternal(); }
            await CardPileCmd.Add(card, PileType.Hand, skipVisuals: true);
            Require(card.Pile == state.Hand && card.CanPlayTargeting(target), $"cannot play {card.Id} with {state.Energy} energy");
            var (energy, stars) = await card.SpendResources();
            var paid = new ResourceInfo { EnergySpent = energy, EnergyValue = energy, StarsSpent = stars, StarValue = stars };
            await card.OnPlayWrapper(context, target, false, paid, skipCardPileVisuals: true).WaitAsync(TimeSpan.FromSeconds(3));
            Require(energy == cost && card.Pile?.Type == (card is RanHunBaoYun ? PileType.Exhaust : PileType.Discard),
                $"{card.Id} spent {energy}, moved to {card.Pile?.Type}");
        }

        var enemy = combat.Enemies.Single();
        var other = await CreatureCmd.Add<BigDummy>(combat);
        var block = body.Block;
        var energy = state.Energy;
        Require(Souls() == 0 && Luck() == 0 && SoulPower.Threshold(body) == 3, "initial state");
        await Play<RanHunBaoYun>(0);
        Require(state.Hand.Cards.Count == 1 && state.Energy == energy && Luck() == 0, "empty burn should only draw");
        await Play<HunYa>(1);
        Require(body.Block == block + 10 && combat.Enemies.All(e => e.GetPower<WeakPower>()?.Amount == 1), "unassisted pressure");
        await SoulPower.Gain(context, body, 3, null);
        await Play<HunYa>(1, plus: true);
        Require(body.Block == block + 27 && combat.Enemies.All(e => e.GetPower<WeakPower>()?.Amount == 3) && Souls() == 3,
            "pressure must strengthen both defense and area Weak without spending Soul");
        energy = state.Energy;
        await Play<RanHunBaoYun>(0);
        Require(Souls() == 0 && Luck() == 3 && state.Energy == energy + 1 && state.Hand.Cards.Count == 2, "three-Soul burn");
        await SoulPower.Gain(context, body, 6, null);
        await Play<RanHunBaoYun>(0, plus: true);
        Require(Souls() == 2 && Luck() == 7 && state.Energy == energy + 3 && state.Hand.Cards.Count == 4, "four-Soul cap");
        await Play<RanHunBaoYun>(0);
        Require(Souls() == 0 && Luck() == 9 && state.Energy == energy + 4, "remaining pair");

        var sealTarget = await CreatureCmd.Add<BigDummy>(combat);
        await CreatureCmd.SetCurrentHp(sealTarget, 200);
        await CreatureCmd.GainBlock(sealTarget, 50, ValueProp.Unpowered, null);
        await Play<LuoPoYin>(2, sealTarget);
        Require(sealTarget.CurrentHp == 170 && sealTarget.Block == 50, "seal without valley or sessions");
        var ledger = await RelicCmd.Obtain<SoulLedger>(player);
        ledger.Sessions = 6;
        await Play<LuoPoYin>(2, sealTarget);
        Require(sealTarget.CurrentHp == 128 && sealTarget.Block == 50, "six sessions add 12");
        ledger.Sessions = 15;
        await RelicCmd.Obtain<Parent.Relics.LuoPoGu>(player);
        await Play<LuoPoYin>(2, sealTarget, plus: true);
        Require(sealTarget.CurrentHp == 48 && sealTarget.Block == 50 && ledger.Sessions == 15, "upgraded seal with valley");

        var source = combat.CreateCard<LangHunGu>(player);
        var nativeUnits = 0;
#if MY_GUZHENREN
        if (ParentMod.FindType("Powers.NuLiPower") is { } slave)
        {
            // Only a living, owned pet with the native power qualifies. No capture or roster writes.
            var pet = await PlayerCmd.AddPet<BigDummy>(player);
            var hp = other.CurrentHp;
            await Play<BaiBaShiNu>(2);
            Require(other.CurrentHp == hp - 17 && !other.HasPower<VulnerablePower>(), "unmarked pet counted");
            var power = ModelDb.AllPowers.Single(p => p.GetType() == slave);
            await PowerCmd.Apply(context, power.ToMutable(), pet, 1, pet, null);
            nativeUnits = 1;
        }
        else await Unassisted();
#else
        await Unassisted();
        await WolfPackPower.Rally(context, source, 1);
        nativeUnits = 1;
#endif
        async Task Unassisted()
        {
            var hp = other.CurrentHp;
            await Play<BaiBaShiNu>(2);
            Require(other.CurrentHp == hp - 17 && !other.HasPower<VulnerablePower>(), "unassisted army");
        }

        await SoulBeastPower.Rally(context, source, 2 - nativeUnits);
        var before = other.CurrentHp;
        var first = enemy.CurrentHp;
        await Play<BaiBaShiNu>(2);
        Require(other.CurrentHp == before - 23 && enemy.CurrentHp == first - 23 && Souls() == 0 &&
            other.GetPower<VulnerablePower>()?.Amount == 2 && enemy.GetPower<VulnerablePower>()?.Amount == 2,
            "two units must supply pressure without granting real Soul");
        await SoulBeastPower.Rally(context, source, 5);
        var fresh = await CreatureCmd.Add<BigDummy>(combat);
        var previous = fresh.CurrentHp;
        await Play<BaiBaShiNu>(2, plus: true);
        Require(fresh.CurrentHp == previous - 37 && fresh.GetPower<VulnerablePower>()?.Amount == 2 &&
            body.GetPower<SoulBeastPower>()?.Amount == 5 && Souls() == 0, "combined army cap or consumed beasts");
        await SoulPower.Gain(context, body, 4, null);
        fresh = await CreatureCmd.Add<BigDummy>(combat);
        previous = fresh.CurrentHp;
        await Play<BaiBaShiNu>(2, plus: true);
        Require(fresh.CurrentHp == previous - 44 && Souls() == 4 && fresh.GetPower<VulnerablePower>()?.Amount == 2,
            "army weight should unlock Pressure, but only one real surplus Soul may boost 37 to 44");
        GD.Print($"[CombatCheck] Soul moves: guard 10/17, burn 0/3/4/2, seal 30/42/80, army 17/23/37 (native={nativeUnits}) passed");
    }
}
#endif
