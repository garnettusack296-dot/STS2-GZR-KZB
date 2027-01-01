#if COMBAT_CHECK
using Godot;
using GZR_KZB.Powers;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models.Monsters;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.ValueProps;

namespace GZR_KZB.Core;

internal static class RuleLimitCheck
{
    private static void Check(bool ok, string detail)
    {
        if (!ok) throw new InvalidOperationException("Rule limits: " + detail);
    }

    internal static async Task Run(Player player, CombatState combat)
    {
        var context = new ThrowingPlayerChoiceContext();
        var body = player.Creature;
        var enemy = combat.Enemies.Single();
        var other = await CreatureCmd.Add<BigDummy>(combat);
        var targets = new[] { body };
        var describe = AccessTools.DeclaredMethod(typeof(AttackIntent), "GetIntentDescription",
            [typeof(IEnumerable<Creature>), typeof(Creature)]);
        var strike = new SingleAttackIntent(30);
        var flurry = new MultiAttackIntent(6, 4);
        var heavy = new MultiAttackIntent(30, () => 3);

        void Preview(AttackIntent intent, Creature owner, int damage, int count)
        {
            var total = intent.GetTotalDamage(targets, owner);
            var label = intent.GetIntentLabel(targets, owner);
            var tip = (LocString)describe.Invoke(intent, [targets, owner])!;
            static bool Shows(LocString text, string key, int number) =>
                text.Variables.TryGetValue(key, out var value) && Convert.ToDecimal(value) == number;
            Check(intent.GetSingleDamage(targets, owner) == damage && total == damage * count &&
                Shows(label, "Damage", damage) && (intent is not MultiAttackIntent || Shows(label, "Repeat", count)) &&
                Shows(tip, "Damage", damage) && Shows(tip, "Repeat", count),
                $"expected {damage}x{count}, got total {total}, label {label.GetFormattedText()}, tip {tip.GetFormattedText()}");
        }

        async Task Attack(Creature attacker, int damage, int count, int perHit, int hits, bool unpowered = false)
        {
            int Health() => attacker.CurrentHp + attacker.Block;
            var before = Health();
            var block = body.Block;
            var callbacks = 0;
            var command = DamageCmd.Attack(damage).FromMonster(attacker.Monster!).WithHitCount(count).WithNoAttackerAnim()
                .BeforeDamage(() =>
                {
                    // The UI may refresh a different intent while the current command is still active.
                    _ = strike.GetTotalDamage(targets, attacker);
                    Check(Health() == before, "preview damaged the attacker");
                    callbacks++;
                    return Task.CompletedTask;
                });
            if (unpowered) command.Unpowered();
            await command.Execute(context);
            var results = command.Results.ToArray();
            Check(results.Length == hits && callbacks == hits && results.All(group => group is [var hit] &&
                hit.Receiver == body && hit.TotalDamage == perHit) && block - body.Block == perHit * hits &&
                Health() == before, $"{damage}x{count}: got {results.Length} hits, " +
                $"{block - body.Block} damage, {before - Health()} backlash, {callbacks} callbacks");
        }

        // Block keeps the same player alive through every command, including the uncapped controls.
        await CreatureCmd.GainBlock(body, 400, ValueProp.Unpowered, null);
        await PowerCmd.Apply<RuleLimitPower>(context, enemy, 1, body, null);
        var initial = (body.CurrentHp, body.Block, enemy.CurrentHp, enemy.Block);
        for (int i = 0; i < 5; i++)
        {
            Preview(strike, enemy, 1, 1);
            Preview(flurry, enemy, 1, 1);
            Preview(heavy, enemy, 1, 1);
        }
        Check(initial == (body.CurrentHp, body.Block, enemy.CurrentHp, enemy.Block), "preview changed HP or Block");
        await Attack(enemy, 1, 1, 1, 1);
        await Attack(enemy, 30, 1, 1, 1);
        await Attack(enemy, 6, 4, 1, 1);
        await PowerCmd.Apply<RuleLimitPower>(context, enemy, 1, body, null);
        Check(enemy.GetPower<RuleLimitPower>()?.Amount == 1, "Minimize stacked");
        await PowerCmd.Apply<RuleSinglePower>(context, enemy, 1, body, null);
        Preview(heavy, other, 30, 3);
        var reads = 0;
        var zero = new MultiAttackIntent(30, () => { reads++; return 0; });
        Check(zero.GetTotalDamage(targets, enemy) == 0 && reads == 1, "invented a hit or re-read dynamic repeats");
        Check(flurry.Repeats == 4 && heavy.Repeats == 3, "changed the shared intent");
        await Attack(enemy, 6, 4, 1, 1);
        await Attack(enemy, 30, 3, 1, 1);
        await Attack(other, 11, 2, 11, 2);
        await Attack(enemy, 11, 2, 11, 2, unpowered: true);

        var block = body.Block;
        int hp = enemy.CurrentHp;
        await CreatureCmd.Damage(context, body, 11, ValueProp.Unpowered, enemy);
        await CreatureCmd.Damage(context, body, 12, ValueProp.Move, null, null, null);
        await CreatureCmd.Damage(context, body, 13, ValueProp.Move, enemy);
        Check(block - body.Block == 36 && enemy.CurrentHp == hp, "indirect, sourceless or scripted damage changed");

        await PowerCmd.Apply<RuleSinglePower>(context, other, 1, body, null);
        Preview(heavy, other, 30, 1);
        await Attack(other, 30, 3, 30, 1);
        await CombatSmokeCheck.NextPlayerTurn(player, combat);
        Check(!enemy.HasPower<RuleLimitPower>() && !enemy.HasPower<RuleSinglePower>() &&
            !other.HasPower<RuleSinglePower>(), "rule survived the enemy turn");
        Preview(heavy, enemy, 30, 3);
        await CreatureCmd.GainBlock(body, 40, ValueProp.Unpowered, null);
        await Attack(enemy, 6, 4, 6, 4);
        GD.Print("[CombatCheck] Minimize: 30 -> 1, 6x4 -> 1x1, no recoil, previews, controls and expiry passed");
    }
}
#endif
