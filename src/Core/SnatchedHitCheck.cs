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
using MegaCrit.Sts2.Core.Models.Encounters.Mocks;
using MegaCrit.Sts2.Core.Models.Monsters;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.ValueProps;

namespace GZR_KZB.Core;

internal static class SnatchedHitCheck
{
    private static void Check(bool ok, string detail)
    {
        if (!ok) throw new InvalidOperationException("Snatched hit: " + detail);
    }

    internal static async Task Run(Player player, CombatState combat)
    {
        Check(combat.Encounter is MockMonsterEncounter && RuleIntent.SingleReady, "expected fresh fight and intent hooks");
        var context = new ThrowingPlayerChoiceContext();
        var body = player.Creature;
        var enemy = combat.Enemies.Single();
        var other = await CreatureCmd.Add<BigDummy>(combat);
        var describe = AccessTools.DeclaredMethod(typeof(AttackIntent), "GetIntentDescription",
            [typeof(IEnumerable<Creature>), typeof(Creature)]);
        var reads = 0;
        var repeats = 3;
        var flurry = new MultiAttackIntent(6, () => { reads++; return repeats; });

        void Preview(Creature owner, int expected, Creature? target = null)
        {
            var targets = new[] { target ?? body };
            var before = reads;
            var total = flurry.GetTotalDamage(targets, owner);
            Check(reads == before + 1 && total == 6 * expected, $"6x{expected}: total {total}, reads {reads - before}");
            var label = flurry.GetIntentLabel(targets, owner);
            Check(reads == before + 2, "label re-read dynamic repeats");
            var tip = (LocString)describe.Invoke(flurry, [targets, owner])!;
            bool Shows(LocString text) => text.Variables["Damage"] is 6m && text.Variables["Repeat"] is decimal n && n == expected;
            Check(reads == before + 3 && Shows(label) && Shows(tip),
                $"6x{expected}: label {label.GetFormattedText()}, tip {tip.GetFormattedText()}, reads {reads - before}");
            if (target is null)
                Check(SnatchedHitPower.Remaining(owner, repeats) == expected, "stealable count disagrees with preview");
        }

        async Task Strike(Creature attacker, int count, int expected, bool unpowered = false)
        {
            var block = body.Block;
            var attack = DamageCmd.Attack(6).FromMonster(attacker.Monster!).WithHitCount(count).WithNoAttackerAnim();
            if (unpowered) attack.Unpowered();
            await attack.Execute(context);
            var results = attack.Results.ToArray();
            Check(results.Length == expected && block - body.Block == 6 * expected &&
                results.All(group => group is [var hit] && hit.Receiver == body && hit.TotalDamage == 6),
                $"6x{count}: expected {expected} hits; got {results.Length}, {block - body.Block} damage");
        }

        await CreatureCmd.GainBlock(body, 300, ValueProp.Unpowered, null);
        Preview(enemy, 3);
        await Strike(enemy, 3, 3);
        await PowerCmd.Apply<SnatchedHitPower>(context, enemy, 1, body, null);
        var before = (body.CurrentHp, body.Block, enemy.CurrentHp, enemy.Block);
        for (int i = 0; i < 4; i++) Preview(enemy, 2);
        Preview(other, 3);
        Preview(enemy, 3, other);
        var single = new SingleAttackIntent(6);
        Check(single.GetTotalDamage([body], enemy) == 6 && single.GetIntentLabel([body], enemy).Variables["Damage"] is 6m,
            "single attack preview changed");
        repeats = 0;
        Preview(enemy, 0);
        repeats = 3;
        Check(before == (body.CurrentHp, body.Block, enemy.CurrentHp, enemy.Block) &&
            enemy.GetPower<SnatchedHitPower>()?.Amount == 1 && flurry.Repeats == 3, "preview changed combat or intent");
        await Strike(enemy, 3, 2);
        await Strike(enemy, 3, 2); // Each separate attack is shortened, not just the first.
        await Strike(other, 3, 3);
        await Strike(enemy, 1, 1);
        await Strike(enemy, 0, 0);
        await Strike(enemy, 3, 3, unpowered: true);
        var block = body.Block;
        await CreatureCmd.Damage(context, body, 6, ValueProp.Move, enemy);
        await CreatureCmd.Damage(context, body, 6, ValueProp.Unpowered, enemy);
        Check(block - body.Block == 12, "scripted or indirect damage changed");

        await PowerCmd.Apply<SnatchedHitPower>(context, enemy, 1, body, null);
        Preview(enemy, 1);
        await Strike(enemy, 3, 1);
        await PowerCmd.Apply<SnatchedHitPower>(context, enemy, 1, body, null);
        Check(enemy.GetPower<SnatchedHitPower>()?.Amount == 3, "missing stacks");
        Preview(enemy, 1);
        await Strike(enemy, 3, 1);
        repeats = 5;
        Preview(enemy, 2);
        await Strike(enemy, 5, 2);

        // A five-hit attack would still have multiple hits after theft alone on either enemy.
        await PowerCmd.Apply<RuleSinglePower>(context, enemy, 1, body, null);
        await PowerCmd.Apply<RuleSinglePower>(context, other, 1, body, null);
        Preview(other, 1);
        await PowerCmd.Apply<SnatchedHitPower>(context, other, 1, body, null);
        Check(enemy.HasPower<RuleSinglePower>() && other.HasPower<SnatchedHitPower>(), "second effect not applied");
        Preview(enemy, 1);
        Preview(other, 1);
        await Strike(enemy, 5, 1);
        await Strike(other, 5, 1);
        repeats = 0;
        Preview(enemy, 0);
        await Strike(other, 0, 0);

        await CombatSmokeCheck.NextPlayerTurn(player, combat);
        Check(!enemy.HasPower<SnatchedHitPower>() && !other.HasPower<SnatchedHitPower>() &&
            !enemy.HasPower<RuleSinglePower>() && !other.HasPower<RuleSinglePower>(), "survived the enemy turn");
        repeats = 3;
        Preview(enemy, 3);
        await CreatureCmd.GainBlock(body, 40, ValueProp.Unpowered, null);
        await Strike(enemy, 3, 3);
        GD.Print("[CombatCheck] Snatched hit: 6x3 -> 6x2 -> 6x1, dynamic previews, both One orders, controls and expiry passed");
    }
}
#endif
