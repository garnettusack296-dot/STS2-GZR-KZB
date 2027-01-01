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
        await PowerCmd.Apply<RuleLimitPower>(ctx, other, 1, body, null);
        Check(intent.GetTotalDamage([body], other) == 1, "halve before minimizing");
        await DamageCmd.Attack(11).FromMonster(other.Monster!).WithHitCount(3).WithNoAttackerAnim().Execute(ctx);
        Check(block - body.Block == 27 && !other.HasPower<RuleWeakPower>(), "second enemy did not spend Weak");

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

        await PowerCmd.Remove<UnderdogPower>(body);
        var might = await Put<QiangXianGu>();
        var diminish = await Put<RuoXianGu>();
        Check(might is { Rank: 8, Type: CardType.Power, Rarity: CardRarity.Rare } &&
            diminish is { Rank: 8, Type: CardType.Skill, Rarity: CardRarity.Rare }, "immortal types");
        await Use(might, 4);
        diminish.BaseReplayCount = 1;
        await Use(diminish, 3);
        int Left() => body.GetPowerAmount<RuleDiminishPower>();
        Check(diminish.Pile == state.ExhaustPile && Left() == 2, "immortal Weak replay or duration");
        await PowerCmd.Apply<RuleMightPower>(ctx, body, 1, body, null);
        var later = await CreatureCmd.Add<BigDummy>(combat);
        Check(intent.GetTotalDamage([body], later) == 15 && intent.GetTotalDamage([body], enemy) == 15, "late enemy preview");
        hp = enemy.CurrentHp;
        var flurry = await Put<StartFlurry>();
        Preview(flurry, enemy, 6);
        await Use(flurry, 1);
        await CreatureCmd.Damage(ctx, enemy, 4, ValueProp.Unpowered, body);
        Check(hp - enemy.CurrentHp == 20, "immortal Strong: multi-hit and non-card damage");
        await CombatSmokeCheck.NextPlayerTurn(player, combat);
        await CreatureCmd.GainBlock(body, 60, ValueProp.Unpowered, null);
        block = body.Block;
        await DamageCmd.Attack(12).FromMonster(later.Monster!).WithHitCount(3).WithNoAttackerAnim().Execute(ctx);
        await CreatureCmd.Damage(ctx, body, 10, ValueProp.Move, enemy);
        Check(block - body.Block == 23 && intent.GetTotalDamage([body], later) == 15 && Left() == 1,
            "field lost on turn change or strike");
        await CombatSmokeCheck.NextPlayerTurn(player, combat);
        Check(!body.HasPower<RuleDiminishPower>() && intent.GetTotalDamage([body], later) == 33, "base Weak expiry");
        await CreatureCmd.GainBlock(body, 60, ValueProp.Unpowered, null);
        block = body.Block;
        await DamageCmd.Attack(12).FromMonster(later.Monster!).WithHitCount(3).WithNoAttackerAnim().Execute(ctx);
        Check(block - body.Block == 36, "expired field reduced real damage");

        // Recover the original exhausted immortal, not a duplicate. The upgraded
        // version still costs three and replay must not turn three turns into six.
        await CardPileCmd.Add(diminish, PileType.Hand, skipVisuals: true);
        CardCmd.Upgrade(diminish);
        await PlayerCmd.GainEnergy(8, player);
        await Use(diminish, 3);
        Check(diminish.Pile == state.ExhaustPile && Left() == 3, "upgraded Weak duration or exhaust");
        var text = body.GetPower<RuleDiminishPower>()!.HoverTips.OfType<MegaCrit.Sts2.Core.HoverTips.HoverTip>().First().Description;
        Check(text.Contains('3') && !text.Contains('{'), "remaining duration tooltip: " + text);
        for (int i = 3; i > 0; --i)
        {
            Check(Left() == i && intent.GetTotalDamage([body], enemy) == 15, $"Weak+ missing turn {i}");
            await CombatSmokeCheck.NextPlayerTurn(player, combat);
        }
        Check(!body.HasPower<RuleDiminishPower>() && intent.GetTotalDamage([body], enemy) == 33, "Weak+ expiry");
        await Use(await Put<QiangXianGu>(true), 3);
        Check(body.GetPowerAmount<RuleMightPower>() == 1, "Strong+ stacked");
        Check(body.HasPower<RuleMightPower>() && body.GetPower<RuleMightPower>()!
            .ModifyDamageMultiplicative(body, 10, ValueProp.Unpowered, body, null, null) == 1m, "self damage or duration");
        GD.Print("[CombatCheck] Rule Immortals: Strong 4/3, Weak 3 energy for 2/3 enemy turns, expiry, exhaust, replay, reinforcements and source passed");
    }
}
#endif
