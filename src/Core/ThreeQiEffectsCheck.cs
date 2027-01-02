#if COMBAT_CHECK
using Godot;
using GZR_KZB.Cards;
using GZR_KZB.Powers;
using GZR_KZB.Shazhao;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Encounters.Mocks;
using MegaCrit.Sts2.Core.Models.Monsters;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Models.Powers.Mocks;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.ValueProps;

namespace GZR_KZB.Core;

internal static class ThreeQiEffectsCheck
{
    private static void Check(bool ok, string reason)
    {
        if (!ok) throw new InvalidOperationException("Three Qi effects: " + reason);
    }

    internal static async Task Run(Player player, RunState run)
    {
        var ctx = new ThrowingPlayerChoiceContext();
        var body = player.Creature;
        int initial = body.CurrentHp;
        var combat = await CombatSmokeCheck.EnterEncounter<MockMonsterEncounter>(run);
        async Task<Creature> Dummy(int hp)
        {
            var unit = await CreatureCmd.Add<BigDummy>(combat);
            unit.SetMaxHpInternal(hp);
            unit.SetCurrentHpInternal(hp);
            return unit;
        }
        Task Hit(Creature target, int kind)
        {
            CardModel form = kind switch
            {
                0 => combat.CreateCard<TianQiGuiLai>(player),
                1 => combat.CreateCard<DiQiGuiLai>(player),
                _ => combat.CreateCard<RenQiGuiLai>(player)
            };
            return ThreeQiEffects.Strike(ctx, form, target, kind);
        }
        static bool Clear(Creature unit) => !unit.Powers.OfType<ThreeQiImbalancePower>().Any();
        bool Sealed() => ThreeQiEffects.IsSealed(player);

        var a = await Dummy(109);
        var b = await Dummy(100);
        await CreatureCmd.GainBlock(a, 33, ValueProp.Unpowered, null);
        await PowerCmd.Apply<IntangiblePower>(ctx, a, 1, a, null);
        await Hit(a, 0);
        await Hit(a, 0);
        Check(a.CurrentHp == 89 && a.Block == 33 && a.GetPowerAmount<TianQiShiHengPower>() == 1,
            "duplicate, rounding, block or Intangible");
        await CreatureCmd.GainBlock(body, 80, ValueProp.Unpowered, null);
        int guard = body.Block;
        await CreatureCmd.Damage(ctx, body, 20, ValueProp.Move, a);
        await CreatureCmd.Damage(ctx, body, 20, ValueProp.Unpowered, a);
        Check(guard - body.Block == 34, "Heaven should reduce only the attack to 14");
        await PowerCmd.Apply<ArtifactPower>(ctx, a, 1, a, null);
        await Hit(a, 1);
        Check(a.CurrentHp == 79 && a.Block == 33 && !a.HasPower<DiQiShiHengPower>() && !a.HasPower<ArtifactPower>(),
            "Artifact must prevent the mark, not true HP loss");
        await Hit(a, 1);
        await CreatureCmd.GainBlock(a, 30, ValueProp.Unpowered, null);
        Check(a.Block == 0 && a.HasPower<DiQiShiHengPower>(), "Earth did not clear and deny block");
        await Hit(b, 2);
        await CreatureCmd.Heal(b, 10);
        Check(b.CurrentHp == 90 && !Sealed(), "healing allowed or split-target marks combined");
        await CreatureCmd.Damage(ctx, b, 20, ValueProp.Move, body);
        await CreatureCmd.Damage(ctx, b, 20, ValueProp.Unpowered, body);
        Check(b.CurrentHp == 45, "Human should amplify only the attack to 25");
        await PowerCmd.Remove<RenQiShiHengPower>(b);
        await CreatureCmd.Heal(b, 10);
        Check(b.CurrentHp == 55 && Clear(b), "cleansing left healing disabled");
        await CombatSmokeCheck.NextPlayerTurn(player, combat);
        Check(a.HasPower<TianQiShiHengPower>() && a.HasPower<DiQiShiHengPower>(), "marks expired with the turn");
        await PowerCmd.Remove<DiQiShiHengPower>(a);
        await CreatureCmd.GainBlock(a, 8, ValueProp.Unpowered, null);
        Check(a.Block == 8, "cleansing left block disabled");
        await Hit(a, 2);
        Check(!Sealed(), "cleansed mark counted toward the finisher");
        await PowerCmd.Apply<MinionPower>(ctx, a, 1, a, null);
        await Hit(a, 1);
        Check(a.IsDead && Sealed(), "minion survived the finisher or caster not sealed");
        var spare = await Dummy(9);
        foreach (int kind in new[] { 1, 2, 0 }) await Hit(spare, kind);
        Check(spare.CurrentHp == 6 && Clear(spare), "sealed forms suppressed, repeated finisher, stale marks or wrong minimum");
        await CombatSmokeCheck.NextPlayerTurn(player, combat);
        Check(Sealed(), "seal reset after a turn");

        combat = await CombatSmokeCheck.EnterEncounter<MockMonsterEncounter>(run);
        Check(!Sealed(), "seal carried into a new fight");
        var elite = await CreatureCmd.Add<Entomancer>(combat);
        int health = elite.CurrentHp;
        foreach (int kind in new[] { 0, 1, 2 }) await Hit(elite, kind);
        Check(elite.CurrentHp == health - 4 * (elite.MaxHp / 10) && Clear(elite) && Sealed(),
            "elite in a regular room was executed or the bonus hit was lost");

        combat = await CombatSmokeCheck.EnterEncounter<MockMonsterEncounter>(run);
        body.SetCurrentHpInternal(body.MaxHp);
        await CreatureCmd.GainBlock(body, 40, ValueProp.Unpowered, null);
        guard = body.Block;
        await PowerCmd.Apply<IntangiblePower>(ctx, body, 1, body, null);
        await ThreeQiEffects.Backlash(ctx, combat.CreateCard<SanQiGuiLai>(player));
        Check(body.CurrentHp == body.MaxHp - (int)(body.MaxHp * 0.3m) && body.Block == guard, "backlash");
        body.SetCurrentHpInternal(body.MaxHp);
        foreach (int kind in new[] { 2, 0, 1 }) await Hit(body, kind);
        Check(body.CurrentHp == body.MaxHp - 4 * (body.MaxHp / 10) && body.Block == 0 && Clear(body) && Sealed(),
            "self-finisher, fixed amounts or clearing all three marks");
        body.SetCurrentHpInternal(initial);

        combat = await CombatSmokeCheck.EnterEncounter<MockMonsterEncounter>(run);
        var revived = await Dummy(100);
        await PowerCmd.Apply<MockPreventDeathPower>(ctx, revived, 90, revived, null);
        await Hit(revived, 0);
        await Hit(revived, 1);
        await CreatureCmd.SetCurrentHp(revived, 7);
        await Hit(revived, 2);
        Check(revived.CurrentHp == 90 && Clear(revived) && Sealed(), "lethal third hit crossed a revival or failed to seal");
        await CombatSmokeCheck.EnterEncounter<MockMonsterEncounter>(run);
        Check(!Sealed() && body.IsAlive, "clean handoff");
        GD.Print("[CombatCheck] Three Qi effects: true HP, attack modifiers, block, heal, cleanse, minion, self, revival and lock passed");
    }
}
#endif
