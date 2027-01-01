#if COMBAT_CHECK
using Godot;
using GZR_KZB.Cards;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.ValueProps;

namespace GZR_KZB.Core;

internal static class TribulationBalanceCheck
{
    private static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException("Tribulation: " + message);
    }

    private static void CheckPool()
    {
        var all = TribulationBalance.Pool;
        Check(TribulationBalance.Active && all.Count(d => d.Type == TribulationType.Earthly) == 7 &&
            all.Count(d => d.Type == TribulationType.Heavenly) == 8 && all.Count(d => d.Type == TribulationType.Grand) == 9,
            "inactive patch or unexpected pool");
        foreach (var first in all)
        foreach (var second in all)
        {
            var resolved = TribulationBalance.ResolveConflict(first, second);
            Check(resolved.Type == second.Type && TribulationSystem.TryDecodeDefinition(TribulationSystem.EncodeDefinition(resolved),
                out var decoded) && ReferenceEquals(resolved, decoded), "unregistered or cross-tier selection");
            if (second.Type > TribulationType.Grand || first.Type > TribulationType.Grand)
                Check(resolved == second, "higher tiers changed");
            if (first.Name == second.Name && first.Type <= TribulationType.Grand && first.Name is not ("灼伤" or "缓慢" or "虚空"))
                Check(resolved != second, "shared applier " + first.Id);
        }
        TribulationDefinition Pick(string name) => all.Single(d => d.Name == name);
        Check(TribulationBalance.ResolveConflict(Pick("鬼卦衣"), Pick("死期将至")).Name == "缓慢" &&
            TribulationBalance.ResolveConflict(Pick("木魅蛊"), Pick("松针")).Name == "虚空" &&
            TribulationBalance.ResolveConflict(Pick("铁壁"), Pick("魂爆蛊")).Name == "灼伤" &&
            TribulationBalance.ResolveConflict(Pick("铁壁"), Pick("镇锁")).Name == "镇锁", "party risk budget");
    }

    internal static async Task Run(Player player, CombatState combat)
    {
        CheckPool();
        var context = new ThrowingPlayerChoiceContext();
        var body = player.Creature;
        var enemy = combat.Enemies.Single();
        var pool = TribulationBalance.Pool;
        async Task Clear()
        {
            foreach (var owner in new[] { body, enemy })
                foreach (var p in owner.Powers.ToArray())
                    if (owner.Powers.Contains(p)) await PowerCmd.Remove(p);
        }
        async Task<T> Apply<T>(string name) where T : PowerModel
        {
            await Clear();
            var id = TribulationSystem.EncodeDefinition(pool.Single(d => d.Name == name));
            await PowerCmd.Apply<PlayerTribulationPower>(context, body, id, body, null);
            var power = (typeof(T) == typeof(SlowPower) ? body : enemy).GetPower<T>();
            Check(body.GetPower<PlayerTribulationPower>()?.Amount == id && power?.Applier == body, "opening " + name);
            return power!;
        }
        CardPlay Play<T>(Player p, bool auto = false) where T : CardModel => new()
        {
            Card = combat.CreateCard<T>(p), Player = p, Target = enemy, ResultPile = PileType.Discard,
            Resources = default, IsAutoPlay = auto, PlayIndex = 0, PlayCount = 1
        };
        static void Tip(PowerModel p, string token)
        {
            var text = p.DumbHoverTip.Description;
            Check(!text.Contains('{') && !text.Contains("GZR_KZB_") && text.Contains(token), $"{p.Id} tooltip: {text}");
        }

        Check((await Apply<HunBaoGuPower>("魂爆蛊")).Amount == 12, "solo explosion");
        Check((await Apply<SiQiJiangZhiPower>("死期将至")).Amount == 8, "death timer");
        var needles = await Apply<SongZhenPower>("松针");
        await needles.AfterSideTurnStart(CombatSide.Enemy, [enemy], combat);
        Check(enemy.GetPower<ThornsPower>()?.Amount == 1, "thorn growth");
        var initialMax = enemy.MaxHp;
        var wood = await Apply<MuMeiGuPower>("木魅蛊");
        Check(enemy.MaxHp == initialMax - initialMax / 2, "wood did not halve max HP");
        await CreatureCmd.SetCurrentHp(enemy, enemy.MaxHp - 9);
        await wood.AfterSideTurnEnd(context, CombatSide.Enemy, [enemy]);
        Check(enemy.CurrentHp == enemy.MaxHp - 4, "wood rounding");
        Tip(wood, "50%");

        // Exercise the actual parent Select postfix and the real game power callbacks with a
        // second player in the combat. No networking or extra profile is needed for this test.
        var other = Player.CreateForNewRun<FangYuanCharacter>(player.UnlockState, 2);
        _ = RunState.CreateForTest([other], seed: "SECOND");
        other.ResetCombatState();
        combat.AddPlayer(other);
        try
        {
            Check(combat.Players.Count == 2, "second player not in combat");
            var sample = new Rng(other.RunState.Rng.CombatCardSelection.ToSerializable());
            var options = pool.Where(d => d.Type == TribulationType.Grand).ToArray();
            var replaced = 0;
            for (var i = 0; i < 64; i++)
            {
                var raw = sample.NextItem(options.AsEnumerable())!;
                var selected = TribulationSystem.Select(TribulationType.Grand, other);
                var expect = raw.Name is "松针" or "鬼卦衣" ? "虚空" : raw.Name;
                Check(selected.Name == expect, $"unexpected replacement {raw.Name} -> {selected.Name}");
                if (raw != selected) replaced++;
            }
            Check(replaced > 0 && sample.NextFloat() == new Rng(other.RunState.Rng.CombatCardSelection.ToSerializable()).NextFloat(),
                "no substitutions or extra RNG consumed");

            var mine = Play<StartFist>(player);
            var theirs = Play<StartFist>(other);
            var slow = await Apply<SlowPower>("缓慢");
            await slow.AfterCardPlayed(context, theirs);
            Check(slow.DisplayAmount == 0, "ally triggered Slow");
            for (int i = 0; i < 9; i++) await slow.AfterCardPlayed(context, mine);
            Check(slow.DisplayAmount == 60 && slow.ModifyDamageMultiplicative(body, 10, ValueProp.Move, enemy, null, null) == 1.6m,
                "Slow cap or multiplier");
            Tip(slow, "60%");
            Check(slow.SmartDescription.LocEntryKey == "GZR_KZB_TRIAL_SLOW", "smart tooltip");
            await slow.AfterSideTurnStart(CombatSide.Player, [body], combat);
            Check(slow.DisplayAmount == 0, "Slow reset");
            var plain = await PowerCmd.Apply<SlowPower>(context, enemy, 1, body, null);
            for (var i = 0; i < 8; i++) await plain!.AfterCardPlayed(context, theirs);
            Check(plain!.DisplayAmount == 80 && plain.SmartDescription.LocEntryKey != slow.SmartDescription.LocEntryKey,
                "unrelated Slow modified");

            var small = await Apply<XiaoJiaZiQiPower>("小家子气");
            await small.AfterCardPlayed(context, mine);
            await small.AfterCardPlayed(context, theirs);
            Check(small.Amount == 0, "ally continued path");
            await small.AfterCardPlayed(context, Play<StartIgnite>(other));
            await small.AfterCardPlayed(context, mine);
            Check(small.Amount == 5, "ally broke path");
            for (var i = 0; i < 6; i++) await small.AfterCardPlayed(context, mine);
            Check(small.Amount == 15, "Small cap");
            Tip(small, "15");
            await CreatureCmd.GainBlock(body, 25, ValueProp.Unpowered, null);
            var before = body.Block;
            await small.AfterSideTurnEnd(context, CombatSide.Player, [body, other.Creature]);
            Check(small.Amount == 0 && body.Block == before - 15, "Small settlement");
            var great = await Apply<DaJiaZhiQiPower>("大家之气");
            foreach (var play in new[] { mine, Play<StartIgnite>(player), Play<StartEdge>(player), Play<StartStoneSkin>(player) })
                await great.AfterCardPlayed(context, play);
            Check(great.Amount == 15, "Great cap");
            Tip(great, "15");

            var gate = await Apply<GuanPower>("关");
            var limit = gate.Amount;
            var damage = new DamageResult(enemy, ValueProp.Move) { UnblockedDamage = 1 };
            await gate.AfterDamageReceived(context, enemy, damage, ValueProp.Move, other.Creature, theirs.Card);
            await gate.AfterDamageReceived(context, enemy, damage, ValueProp.Move, null, null);
            Check(gate.Amount == limit && limit > 1, "ally/ambient damage advanced Gate");
            await gate.AfterDamageReceived(context, enemy, damage, ValueProp.Move, body, mine.Card);
            Check(gate.Amount == limit - 1, "bearer did not advance Gate");
            Tip(gate, "20%");
            var calm = await Apply<LangJingPower>("浪静");
            await calm.AfterDamageReceived(context, enemy, damage, ValueProp.Move, other.Creature, theirs.Card);
            Check(calm.DisplayAmount == 0, "ally raised reduction");
            for (var i = 0; i < 6; i++) await calm.AfterDamageReceived(context, enemy, damage, ValueProp.Move, body, mine.Card);
            Check(calm.DisplayAmount == 3 && calm.ModifyDamageAdditive(enemy, 9, ValueProp.Move, body, mine.Card, mine) == -3 &&
                calm.ModifyDamageAdditive(enemy, 9, ValueProp.Move, other.Creature, theirs.Card, theirs) == 0, "Calm reduction");
            Tip(calm, "3");
            var mud = await Apply<HuoXiNiPower>("和稀泥");
            var state = player.PlayerCombatState!;
            await CardPileCmd.Add(mine.Card, PileType.Draw, skipVisuals: true);
            await CardPileCmd.Add(theirs.Card, PileType.Draw, skipVisuals: true);
            var exhausted = state.ExhaustPile.Cards.Count;
            foreach (var target in new[] { other.Creature, body, body })
                await mud.AfterDamageGiven(context, enemy, new DamageResult(target, ValueProp.Move) { BlockedDamage = 3 }, ValueProp.Move, target, null);
            Check(state.ExhaustPile.Cards.Count == exhausted + 1 && theirs.Card.Pile?.Type == PileType.Draw, "Mud ownership or multi-hit");
            Tip(mud, "1");
            // Put a real target in the parent's table without sending a network request.
            // An unmarked card would survive even if the protection were missing.
            var echo = await Apply<YingShengChongPower>("应声虫");
            var auto = Play<StartFist>(player, auto: true);
            var duplicate = Play<StartFist>(player);
            await CardPileCmd.Add(auto.Card, PileType.Hand, skipVisuals: true);
            await CardPileCmd.Add(duplicate.Card, PileType.Hand, skipVisuals: true);
            Check(auto.Card.Pile?.Type == PileType.Hand && duplicate.Card.Pile?.Type == PileType.Hand, "unregistered Echo cards");
            AccessTools.DeclaredMethod(typeof(YingShengChongPower), "SetTarget").Invoke(echo, [player.NetId, auto.Card, false]);
            Tip(echo, auto.Card.Title);
            await echo.BeforeCardPlayed(duplicate);
            await echo.BeforeCardPlayed(auto);
            Check(body.IsAlive && echo.Description.Variables.GetValueOrDefault("CardName") as string == auto.Card.Title,
                "unmarked duplicate or auto play spent the marked card");
            var clock = await Apply<SiQiJiangZhiPower>("死期将至");
            clock.SetAmount(1);
            var hp = body.CurrentHp;
            try
            {
                body.SetCurrentHpInternal(0);
                await clock.AfterSideTurnStart(CombatSide.Enemy, [enemy], combat);
                Check(other.Creature.IsAlive && !enemy.HasPower<SiQiJiangZhiPower>(), "dead bearer's timer changed target");
            }
            finally { body.SetCurrentHpInternal(hp); }
            await Clear();
            await TribulationImprintCheck.Party(player, other);
            GD.Print($"[CombatCheck] Tribulation: pool 7/8/9, {replaced}/64 protected rolls, counters, caps, tooltips and control passed");
        }
        finally { combat.RemoveCreature(other.Creature); }
        await TribulationImprintCheck.Run();
    }
}
#endif
