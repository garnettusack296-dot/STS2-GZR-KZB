#if COMBAT_CHECK
using Godot;
using GZR_KZB.Cards;
using GZR_KZB.Powers;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;

namespace GZR_KZB.Core;

internal static class RuleSequenceCheck
{
    private static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException("Rule sequence: " + message);
    }

    internal static async Task Run(Player player, CombatState combat)
    {
        var ctx = new ThrowingPlayerChoiceContext();
        var state = player.PlayerCombatState!;
        var body = player.Creature;
        var enemy = combat.Enemies.Single();
        async Task<T> Put<T>(bool plus = false) where T : CardModel
        {
            var card = combat.CreateCard<T>(player);
            if (plus) { card.UpgradeInternal(silent: true); card.FinalizeUpgradeInternal(); }
            await CardPileCmd.Add(card, PileType.Hand, skipVisuals: true);
            Check(card.Pile == state.Hand, "not added: " + card.Id);
            return card;
        }
        async Task Use(CardModel card, int price)
        {
            var target = card.TargetType == TargetType.AnyEnemy ? enemy : null;
            int before = state.Energy;
            bool canPlay = card.CanPlay(out var reason, out var preventer);
            Check(card.Pile == state.Hand && canPlay && card.IsValidTarget(target),
                $"cannot play {card.Id}+{card.CurrentUpgradeLevel} in {card.Pile?.Type} for {price} with {before} energy: {reason}, {preventer?.Id}, amp {body.GetPowerAmount<RuleAmplifyPower>()}, gate {body.HasPower<RuleGatePower>()}");
            int Quote() => card.EnergyCost.CostsX ? card.EnergyCost.GetAmountToSpend() : RulePricing.Signed(card);
            int quote = Quote();
            Check(quote == price && Quote() == quote && before == state.Energy,
                $"{card.Id} preview {quote}, expected {price}");
            var (energy, stars) = await card.SpendResources();
            Check(energy == Math.Max(0, price) && state.Energy == before - price, $"{card.Id} {before}->{state.Energy}, price {price}");
            var paid = new ResourceInfo { EnergySpent = energy, EnergyValue = energy, StarsSpent = stars, StarValue = stars };
            await card.OnPlayWrapper(ctx, target, false, paid, skipCardPileVisuals: true).WaitAsync(TimeSpan.FromSeconds(4));
        }

        Check(RulePricing.Ready, "cost hooks not installed");
        await CardPileCmd.RemoveFromCombat(state.AllCards.ToArray(), skipVisuals: true);
        await PlayerCmd.GainEnergy(20, player);
        var mortal = await Put<GongBeiGu>();
        await Use(mortal, 1);
        var beforeBlock = body.Block;
        await Use(await Put<FangBeiXianGu>(), 1);
        Check(body.Block == beforeBlock && body.GetPowerAmount<BlockNextTurnPower>() == 20 &&
              mortal.Pile?.Type == PileType.Exhaust && body.HasPower<RuleNextHitPower>(), "precaution or mortal exhaust");
        var blade = await Put<StartFlurry>();
        blade.UpdateDynamicVarPreview(CardPreviewMode.Normal, enemy, blade.DynamicVars);
        int hp = enemy.CurrentHp;
        await Use(blade, 1);
        Check(hp - enemy.CurrentHp == 9 && !body.HasPower<RuleNextHitPower>(), $"expected 6+3, got {hp - enemy.CurrentHp}");
        await CombatSmokeCheck.NextPlayerTurn(player, combat);
        Check(body.Block == 20 && !body.HasPower<BlockNextTurnPower>(), $"next turn Block {body.Block}");
        await CardPileCmd.RemoveFromCombat(state.AllCards.ToArray(), skipVisuals: true);
        await PlayerCmd.GainEnergy(20, player);
        var upgraded = await Put<GongBeiGu>(true);
        await Use(upgraded, 1);
        Check(upgraded.Pile?.Type == PileType.Discard && !upgraded.Keywords.Contains(CardKeyword.Exhaust), "upgraded mortal");
        var amp = await Put<GongBeiXianGu>();
        await Use(amp, 0);
        hp = enemy.CurrentHp;
        await Use(await Put<StartFlurry>(), 2);
        Check(amp.Pile?.Type == PileType.Discard && hp - enemy.CurrentHp == 15 && !body.HasPower<RuleAmplifyPower>(), "replay 6+3 then 3+3");
        // Immortal Gu are unique: upgrade and replay the original, not a second body.
        var repeat = amp;
        await CardPileCmd.Add(repeat, PileType.Hand, skipVisuals: true);
        CardCmd.Upgrade(repeat);
        await Use(repeat, 0);
        Check(repeat.Pile == state.Hand, $"amplifier sent to {repeat.Pile?.Type}, upgraded={repeat.IsUpgraded}, exhaust={repeat.Keywords.Contains(CardKeyword.Exhaust)}");
        await Use(repeat, 1);
        Check(repeat.Pile == state.Hand && body.GetPowerAmount<RuleAmplifyPower>() == 2, "returning amplifier");
        await Use(await Put<FangBeiXianGu>(true), 3);
        Check(body.GetPowerAmount<BlockNextTurnPower>() == 78, "3x upgraded precaution");
        var gate = await Put<GuanXianGu>();
        await Use(gate, 1);
        await Use(await Put<StartStoneSkin>(), 0);
        Check(gate.Pile?.Type == PileType.Exhaust && !body.HasPower<RuleGatePower>(), "gate exhaust");
        await CardPileCmd.Add(gate, PileType.Hand, skipVisuals: true);
        CardCmd.Upgrade(gate);
        await Use(gate, 0);
        await Use(repeat, 0);
        Check(!body.HasPower<RuleGatePower>(), "zero cost play did not consume gate");
        await Use(await Put<StartStoneSkin>(), 2);

        state.ResetEnergy();
        int pool = state.Energy;
        await CardPileCmd.Add(gate, PileType.Hand, skipVisuals: true);
        await Use(gate, 0);
        var whirlwind = await Put<MegaCrit.Sts2.Core.Models.Cards.Whirlwind>();
        hp = enemy.CurrentHp;
        await Use(whirlwind, 0);
        Check(whirlwind.EnergyCost.CapturedXValue == pool && hp - enemy.CurrentHp == pool * 5, "free X retains its value");
        await Use(repeat, 0);
        await CardPileCmd.Add(whirlwind, PileType.Hand, skipVisuals: true);
        hp = enemy.CurrentHp;
        await Use(whirlwind, pool);
        Check(whirlwind.EnergyCost.CapturedXValue == pool - 1 && hp - enemy.CurrentHp == (pool - 1) * 10, "amplified X");
        await PlayerCmd.GainEnergy(10, player);
        await Use(await Put<LianXianGu>(), 1);
        var duel = await Put<DouXianGu>();
        await Use(duel, 1);
        await Use(await Put<StartStoneSkin>(), 1);
        await Use(duel, 0);
        Check(duel.Left == 8 && RulePricing.Signed(duel) == 0 && duel.Pile == state.Hand, "Link floor/return");
        await Use(await Put<LianXianGu>(true), 0);
        Check(RulePricing.Signed(duel) == -1, "upgrade Link without losing discounts");
        CardCmd.Upgrade(duel);
        int before = state.Energy;
        duel.BaseReplayCount = 1;
        await Use(duel, -2);
        Check(state.Energy == before + 2 && duel.Left == 6 && RulePricing.Signed(duel) == -3, "refund once on replay");
        await CombatSmokeCheck.NextPlayerTurn(player, combat);
        await CardPileCmd.RemoveFromCombat(state.AllCards.ToArray(), skipVisuals: true);
        var last = await Put<DouXianGu>(true);
        for (int i = 0; i < 6; i++)
        {
            if (i == 5) last.BaseReplayCount = 2;
            await Use(last, -i);
        }
        Check(last.Left == 0 && !last.CanPlay(out _, out _) &&
              body.GetPowerAmount<StrengthPower>() == 10 && body.GetPowerAmount<DexterityPower>() == -10,
              $"ten-play cap, remaining {last.Left}, strength {body.GetPowerAmount<StrengthPower>()}, dex {body.GetPowerAmount<DexterityPower>()}");
        GD.Print("[CombatCheck] Rule sequence: one hit, paid replays, delayed Block, Gate, signed prices, refunds and ten-use cap passed");
    }
}
#endif
