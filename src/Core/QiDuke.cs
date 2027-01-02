using System.Runtime.CompilerServices;
using GZR_KZB.Cards;
using GZR_KZB.Powers;
using GZR_KZB.Relics;
using GZR_KZB.Shazhao;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Vfx;
using MegaCrit.Sts2.Core.ValueProps;

namespace GZR_KZB.Core;

internal static class QiDuke
{
    private const int HpPerCard = 20, MaxCards = 3;
    private sealed record Share(bool Heaven, bool Earth, bool Human)
    {
        internal bool Complete => Heaven && Earth && Human;
    }

    // A transition happens on the enemy turn, before the player's energy, Block
    // and Inhale counters reset. A new combat gets a different key, even on retry.
    private static readonly ConditionalWeakTable<PlayerCombatState, Share> Pending = new();

    internal static void Initialize()
    {
        var harmony = new Harmony(Entry.ModId + ".QiDuke");
        try
        {
            var change = AccessTools.DeclaredMethod(typeof(Parent.Monsters.LongGong), "PerformSanQiGuiLai",
                [typeof(IReadOnlyList<Creature>)]);
            var draw = AccessTools.DeclaredMethod(typeof(Hook), nameof(Hook.BeforeHandDraw),
                [typeof(ICombatState), typeof(Player), typeof(PlayerChoiceContext)]);
            if (change?.ReturnType != typeof(Task) || draw?.ReturnType != typeof(Task))
                throw new MissingMethodException("Three Qi transition or opening draw changed");
            harmony.Patch(change, prefix: new HarmonyMethod(typeof(QiDuke), nameof(BeforeReturn)),
                postfix: new HarmonyMethod(typeof(QiDuke), nameof(AfterReturn)));
            harmony.Patch(draw, postfix: new HarmonyMethod(typeof(QiDuke), nameof(BeforeDraw)));
        }
        catch (Exception ex)
        {
            harmony.UnpatchAll(harmony.Id);
            Entry.Logger.Warn($"[QiDuke] Keeping the original Three Qi Returns: {ex.Message}");
        }

        // Keep the ordinary contest independent if a later parent version changes its death hooks.
        var counter = new Harmony(Entry.ModId + ".QiDuke.Counter");
        try
        {
            var type = typeof(Parent.Monsters.LongGong);
            var die = AccessTools.DeclaredMethod(type, nameof(MonsterModel.ShouldDie), [typeof(Creature)]);
            var death = AccessTools.DeclaredMethod(type, nameof(MonsterModel.AfterDeath),
                [typeof(PlayerChoiceContext), typeof(Creature), typeof(CardModel), typeof(bool), typeof(float)]);
            if (die?.ReturnType != typeof(bool) || death?.ReturnType != typeof(Task))
                throw new MissingMethodException("Long Gong death hooks changed");
            counter.Patch(death, postfix: new HarmonyMethod(typeof(QiDuke), nameof(AfterDeath)));
            counter.Patch(die, prefix: new HarmonyMethod(typeof(QiDuke), nameof(BeforeDeathCheck)));
        }
        catch (Exception ex)
        {
            counter.UnpatchAll(counter.Id);
            Entry.Logger.Warn($"[QiDuke] Keeping Long Gong's original first life: {ex.Message}");
        }
    }

    // Only ownership of the finished move matters, never the local viewer, battle copy or seal.
    private static bool Countered(Parent.Monsters.LongGong boss, Creature dying) =>
        dying == boss.Creature && dying.IsEnemy && !boss.IsInSecondPhase &&
        dying.CombatState is { Encounter: Parent.Encounters.LongGongEncounter } combat &&
        combat.Players.Any(p => p.Character is FangYuanCharacter && p.Deck.Cards.Any(c => c is Shazhao.SanQiGuiLai));

    private static bool BeforeDeathCheck(Parent.Monsters.LongGong __instance, Creature __0, ref bool __result)
    {
        // Letting ShouldDie run even once would set the saved transition flag and block victory.
        if (!Countered(__instance, __0)) return true;
        __result = true;
        return false;
    }

    private static void AfterDeath(Parent.Monsters.LongGong __instance, Creature __1, CardModel? __2, bool __3,
        ref Task __result)
    {
        if (!__3 && Countered(__instance, __1)) __result = DismissGuards(__result, __1, __2);
    }

    private static async Task DismissGuards(Task original, Creature boss, CardModel? source)
    {
        await original;
        // Native AfterDeath only dismisses survivors in phase two. Mirror it before combat removal.
        if (boss.IsAlive || boss.CombatState is not { } combat) return;
        var guards = combat.Enemies.Where(e => e != boss && e.IsAlive).ToArray();
        if (guards.Length > 0) await CreatureCmd.Kill(guards, source, force: true);
    }

    private static Creature? Wall(Player p)
    {
        if (p.Character is not FangYuanCharacter || p.PlayerCombatState is not { DrawPile.IsEmpty: false } ||
            !QiSea.XiReady(p) || p.Creature.CombatState is not { Encounter: Parent.Encounters.LongGongEncounter } combat ||
            !combat.Enemies.Any(e => e.IsAlive && e.Monster is Parent.Monsters.LongGong)) return null;
        return combat.HittableEnemies.FirstOrDefault(e => e.CurrentHp > 1 &&
            e.Monster is Parent.Monsters.QiQiang or Parent.Monsters.YouLongQiQiang);
    }

    internal static bool CanDrain(Player p) => Wall(p) != null;

    internal static async Task Drain(PlayerChoiceContext ctx, Player p)
    {
        if (Wall(p) is not { } wall || p.PlayerCombatState is not { } state || !QiSea.SpendXi(p)) return;
        var before = wall.CurrentHp;
        // This transfers wall vitality, not attack damage. No strength, redirection,
        // lethal hit or automatic reshuffle. Entry effects still belong to the cards.
        await CreatureCmd.SetCurrentHp(wall, Math.Max(1, before - HpPerCard * MaxCards));
        var removed = Math.Clamp(before - wall.CurrentHp, 0, HpPerCard * MaxCards);
        if (removed == 0 || p.PlayerCombatState != state || p.Creature.CombatState != wall.CombatState) return;
        int take = (removed + HpPerCard - 1) / HpPerCard;
        p.GetRelic<XiDi>()?.Flash();
        await QiSea.Swallow(ctx, p, state.DrawPile.Cards.Take(take));
    }

    // Observe only the named phase-change move, not the preparation debuffs or
    // SanQiGuiLaiPower's repeat heal. Never replace an action or gate on a local UI.
    private static void BeforeReturn(Parent.Monsters.LongGong __instance, out bool __state) =>
        __state = !__instance.IsInSecondPhase && __instance.Creature.IsEnemy &&
            __instance.CombatState.Encounter is Parent.Encounters.LongGongEncounter;

    private static void AfterReturn(Parent.Monsters.LongGong __instance, bool __state, ref Task __result)
    {
        if (__state) __result = Contest(__result, __instance);
    }

    private static async Task Contest(Task original, Parent.Monsters.LongGong boss)
    {
        await original;
        var dragon = boss.Creature;
        if (!boss.IsInSecondPhase || !dragon.IsAlive || CombatManager.Instance.IsOverOrEnding ||
            dragon.CombatState is not { } combat || !dragon.HasPower<SanQiGuiLaiPower>()) return;
        bool counter = false;
        foreach (var p in combat.Players)
        {
            if (p.Character is not FangYuanCharacter || !p.Creature.IsAlive || p.Creature.CombatState != combat ||
                p.PlayerCombatState is not { } state) continue;
            var deck = p.Deck.Cards;
            bool joined = deck.Any(c => c is GuiHaiQiZong);
            var share = new Share(joined || deck.Any(c => c is TianQiXianGu),
                joined || deck.Any(c => c is DiQiXianGu), deck.Any(c => c is RenQiXianGu));
            if (!share.Heaven && !share.Earth && !share.Human) continue;
            Pending.AddOrUpdate(state, share);
            counter |= share.Complete;
        }
        // The restored scales are shared. Several complete decks still break just two.
        if (counter && dragon.GetPower<JiuLongWenHuShenPower>() is { Amount: > 0 } scales)
            await PowerCmd.ModifyAmount(new ThrowingPlayerChoiceContext(), scales, -Math.Min(2, scales.Amount), dragon, null);
    }

    private static void BeforeDraw(ICombatState __0, Player __1, PlayerChoiceContext __2, ref Task __result)
    {
        if (__1.PlayerCombatState is { } state && Pending.TryGetValue(state, out var share) && Pending.Remove(state))
            __result = Receive(__result, __0, __1, __2, state, share);
    }

    private static async Task Receive(Task original, ICombatState combat, Player p, PlayerChoiceContext ctx,
        PlayerCombatState state, Share share)
    {
        await original;
        var body = p.Creature;
        if (p.PlayerCombatState != state || body.CombatState != combat || !body.IsAlive || CombatManager.Instance.IsOverOrEnding) return;
        if (share.Heaven) await CreatureCmd.GainBlock(body, 18, ValueProp.Unpowered, null);
        if (share.Earth) await PlayerCmd.GainEnergy(1, p);
        if (share.Human) QiSea.Grant(p, 2);
        if (share.Complete) await PowerCmd.Apply<QiDaoDaoHenPower>(ctx, body, 2, body, null);
        TalkCmd.Play(new LocString("card_keywords", share.Complete ? "GZR_KZB_QI_DUKE.counter" : "GZR_KZB_QI_DUKE.contest"),
            body, VfxColor.Blue, VfxDuration.Long);
    }
}
