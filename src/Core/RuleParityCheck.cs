#if COMBAT_CHECK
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
using MegaCrit.Sts2.Core.Models.Monsters;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.ValueProps;

namespace GZR_KZB.Core;

internal static class RuleParityCheck
{
    private static void Check(bool ok, string why)
    {
        if (!ok) throw new InvalidOperationException("Rule parity: " + why);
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
            return card;
        }
        async Task Use(CardModel card, int? cost)
        {
            var target = card.TargetType == TargetType.AnyEnemy ? enemy : null;
            Check(card.Pile == state.Hand && card.CanPlayTargeting(target), "unplayable " + card.Id);
            ResourceInfo paid = default;
            if (cost != null)
            {
                var (energy, stars) = await card.SpendResources();
                Check(energy == cost, $"{card.Id} cost {energy}, expected {cost}");
                paid = new ResourceInfo { EnergySpent = energy, EnergyValue = energy, StarsSpent = stars, StarValue = stars };
            }
            await card.OnPlayWrapper(ctx, target, cost == null, paid, skipCardPileVisuals: true).WaitAsync(TimeSpan.FromSeconds(4));
        }
        static void Preview(CardModel card, Creature? target, int expected)
        {
            card.UpdateDynamicVarPreview(CardPreviewMode.Normal, target, card.DynamicVars);
            Check(card.DynamicVars.Damage.PreviewValue == expected,
                $"{card.Id} preview {card.DynamicVars.Damage.PreviewValue} != {expected}");
        }

        await CardPileCmd.RemoveFromCombat(state.AllCards.ToArray(), skipVisuals: true);
        state.ResetEnergy();
        await Use(await Put<QiangGu>(), 1);
        await Use(await Put<QiangGu>(true), 0);
        Check(body.GetPowerAmount<RuleStrongPower>() == 1, "Strong renewal");
        await Use(await Put<StartStoneSkin>(), 1);
        Check(!body.HasPower<RuleStrongPower>(), "block did not spend Strong");
        await Use(await Put<QiangGu>(), 1);
        await CombatSmokeCheck.NextPlayerTurn(player, combat);
        await CardPileCmd.RemoveFromCombat(state.AllCards.ToArray(), skipVisuals: true);
        await PlayerCmd.GainEnergy(30, player);
        int hp = enemy.CurrentHp;
        await CreatureCmd.Damage(ctx, enemy, 4, ValueProp.Unpowered, body);
        await Use(await Put<StartFlurry>(), null);
        Check(hp - enemy.CurrentHp == 10 && body.HasPower<RuleStrongPower>(), "indirect hit, autoplay or carry");
        var fist = await Put<StartFlurry>();
        Preview(fist, null, 6);
        Preview(fist, enemy, 6);
        fist.BaseReplayCount = 1;
        hp = enemy.CurrentHp;
        await Use(fist, 1);
        Check(hp - enemy.CurrentHp == 18 && !body.HasPower<RuleStrongPower>(), $"Strong: got {hp - enemy.CurrentHp}, expected 6x2 then 3x2");

        var other = await CreatureCmd.Add<BigDummy>(combat);
        await CreatureCmd.GainBlock(body, 120, ValueProp.Unpowered, null);
        await Use(await Put<RuoGu>(), 1);
        await Use(await Put<RuoGu>(true), 0);
        var intent = new MultiAttackIntent(11, 3);
        int block = body.Block;
        await CreatureCmd.Damage(ctx, body, 11, ValueProp.Move, enemy);
        await DamageCmd.Attack(11).FromMonster(enemy.Monster!).WithHitCount(0).WithNoAttackerAnim().Execute(ctx);
        Check(block - body.Block == 11 && intent.GetTotalDamage([body], enemy) == 15 &&
            intent.GetSingleDamage([body], enemy) == 5, $"script/empty attack/intent: {block - body.Block}, {intent.GetTotalDamage([body], enemy)}");
        await DamageCmd.Attack(11).FromMonster(enemy.Monster!).WithHitCount(3).WithNoAttackerAnim().Execute(ctx);
        Check(block - body.Block == 26 && intent.GetTotalDamage([body], enemy) == 33 &&
            intent.GetTotalDamage([body], other) == 15, $"Weak: all hits or independent enemies, lost {block - body.Block}");
        await PowerCmd.Apply<RuleLimitPower>(ctx, other, 6, body, null);
        Check(intent.GetTotalDamage([body], other) == 15, "halve before cap");
        await DamageCmd.Attack(11).FromMonster(other.Monster!).WithHitCount(3).WithNoAttackerAnim().Execute(ctx);
        Check(block - body.Block == 41 && !other.HasPower<RuleWeakPower>(), "second enemy did not spend Weak");

        static int Strength(Creature unit) => unit.GetPowerAmount<StrengthPower>();
        await PowerCmd.Apply<StrengthPower>(ctx, body, -2, body, null);
        await PowerCmd.Apply<StrengthPower>(ctx, enemy, 3, body, null);
        await PowerCmd.Apply<ArtifactPower>(ctx, enemy, 1, enemy, null);
        var swap = await Put<QiangRuoHuanWei>();
        await Use(swap, 2);
        Check(swap.Pile == state.ExhaustPile && !enemy.HasPower<ArtifactPower>() && Strength(body) == -2 && Strength(enemy) == 3, "Artifact minted Strength");
        await CardPileCmd.Add(swap, PileType.Hand, skipVisuals: true);
        CardCmd.Upgrade(swap);
        await Use(swap, 1);
        Check(Strength(body) == 3 && Strength(enemy) == -2, "swap through zero");
        await CardPileCmd.Add(swap, PileType.Hand, skipVisuals: true);
        await Use(swap, 1);
        Check(Strength(body) == -2 && Strength(enemy) == 3, "reverse swap");
        await PowerCmd.Remove<StrengthPower>(body);
        await PowerCmd.Remove<StrengthPower>(enemy);

        await Use(await Put<YiRuoShengQiang>(), 2);
        await PowerCmd.Apply<UnderdogPower>(ctx, body, 1, body, null);
        var buff = body.GetPower<UnderdogPower>()!;
        enemy.SetMaxHpInternal(body.MaxHp * 2);
        other.SetMaxHpInternal(body.MaxHp);
        enemy.SetCurrentHpInternal(body.MaxHp);
        other.SetCurrentHpInternal(body.MaxHp);
        Check(buff.Amount == 1 && buff.ModifyDamageMultiplicative(enemy, 10, ValueProp.Move, other, null, null) == 1m &&
            buff.ModifyDamageMultiplicative(body, 10, ValueProp.Unpowered, body, null, null) == 1m, "Underdog stacking or ownership");
        var blade = await Put<StartFlurry>(true);
        Preview(blade, enemy, 6);
        Preview(blade, other, 4);
        await CreatureCmd.Damage(ctx, new[] { enemy, other }, 10, ValueProp.Move, body);
        Check(body.MaxHp - enemy.CurrentHp == 15 && body.MaxHp - other.CurrentHp == 10, "per-target maximum HP");
        enemy.SetMaxHpInternal(body.MaxHp * 4);
        Preview(blade, enemy, 7);
        hp = enemy.CurrentHp;
        await Use(blade, 1);
        Check(hp - enemy.CurrentHp == 14, "live maximum HP");
        GD.Print("[CombatCheck] Rule parity: Strong, Weak, Strength exchange and Underdog passed");
    }
}
#endif
