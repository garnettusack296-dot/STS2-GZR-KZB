using System.Runtime.CompilerServices;
using GZR_KZB.Cards;
using GZR_KZB.Powers;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;

namespace GZR_KZB.Core;

// Only the workshop's own probability cards use this bridge. A shadow roll is
// followed by a batch (in Kai, a synchronized action); it is not a second play.
internal static class NativeLuck
{
    private sealed record Extras(int Count);
    private static readonly ConditionalWeakTable<CardModel, Extras> Pending = new();

    internal static void Initialize()
    {
        // This guard is independent of optional probability bonuses and shadow patches.
        try
        {
            var attempt = AccessTools.DeclaredMethod(typeof(YiLuan), nameof(YiLuan.TryBlockManualPlay),
                [typeof(PlayCardAction), typeof(Task).MakeByRefType()]);
            if (attempt?.ReturnType != typeof(bool)) throw new MissingMethodException("YiLuan.TryBlockManualPlay");
            new Harmony(Entry.ModId + ".YiLuan").Patch(attempt,
                prefix: new HarmonyMethod(typeof(NativeLuck), nameof(CheckAttempt)));
        }
        catch (Exception e) { Entry.Logger.Warn($"Yi Luan queue guard unavailable: {e.Message}"); }
        var patch = new Harmony(Entry.ModId + ".NativeLuck");
        try
        {
            patch.Patch(AccessTools.DeclaredMethod(typeof(AbstractXuYingCard), "TriggerBatch",
                [typeof(PlayerChoiceContext), typeof(IEnumerable<(AbstractXuYingCard, CardPlay)>) ]),
                prefix: new HarmonyMethod(typeof(NativeLuck), nameof(ExpandShadows)));
            patch.Patch(AccessTools.DeclaredMethod(typeof(ShiBaiGu), "OnPlay", [typeof(PlayerChoiceContext), typeof(CardPlay)]),
                postfix: new HarmonyMethod(typeof(NativeLuck), nameof(AfterConversion)));
            patch.Patch(AccessTools.DeclaredMethod(typeof(ProbabilitySystem), nameof(ProbabilitySystem.GetEffectiveChance)),
                postfix: new HarmonyMethod(typeof(NativeLuck), nameof(Preview)));
            patch.Patch(AccessTools.DeclaredMethod(typeof(ProbabilitySystem), nameof(ProbabilitySystem.Roll)),
                prefix: new HarmonyMethod(typeof(NativeLuck), nameof(Roll)));
        }
        catch (Exception e)
        {
            patch.UnpatchAll(patch.Id);
            Entry.Logger.Warn($"Native Luck hooks unavailable; leaving workshop cards unchanged: {e.Message}");
        }
    }

    // The parent's prefix runs BEFORE PlayCardAction validates its card and target.
    // A queued move may already have left the hand, lost its target or become
    // unaffordable. Let vanilla cancel it without a failure roll or a 6 HP penalty.
    // Never query the local UI or change how valid plays draw from the shared RNG.
    private static bool CheckAttempt(PlayCardAction __0, ref Task __1, ref bool __result)
    {
        if (__0.NetCombatCard.ToCardModelOrNull() is not AbstractShaZhaoCard card) return true;
        if (__0.Player.PlayerCombatState is { } state && card.Pile == state.Hand && card.Owner == __0.Player &&
            card.Owner.Creature.IsAlive && (!state.Hand.Cards.Any(c => c is YiLuan) || card.CanPlayTargeting(__0.Target))) return true;
        __1 = Task.CompletedTask;
        __result = false;
        return false;
    }

    private static bool Active(CardModel card) => card.IsMutable && card.Owner?.PlayerCombatState != null &&
        card.CombatState != null && LuckRoll.Stock(card.Owner) > 0;

    private static void Preview(CardModel __0, decimal __1, ref decimal __result)
    {
        if (__0 is not (AbstractXuYingCard or ShiBaiGu or YiLuan or LuanFangHunXiangWu) || !Active(__0)) return;
        var player = __0.Owner;
        // Confusion checks the *failure* chance. Dizzy is a capped status, not a repeated stun.
        __result = __0 switch
        {
            YiLuan => Math.Max(0, __result - LuckRoll.Stock(player) * StoredLuckPower.PointsPerStack),
            LuanFangHunXiangWu => Math.Min(100, __result + LuckRoll.Stock(player) * StoredLuckPower.PointsPerStack),
            _ => Math.Max(__result, LuckRoll.Effective(player, __1))
        };
    }

    private static bool Roll(CardModel __0, decimal __1, ref bool __result)
    {
        if (__0 is not (AbstractXuYingCard or ShiBaiGu)) return true;
        Pending.Remove(__0);
        if (!Active(__0)) return true;
        var total = ProbabilitySystem.GetEffectiveChance(__0, __1);
        if (total <= 100) return true;
        int extras = LuckRoll.RollTotal(__0.Owner, total) - 1;
        if (extras > 0) Pending.Add(__0, new Extras(extras));
        __result = true;
        return false;
    }

    private static int Take(CardModel card) => Pending.TryGetValue(card, out var item) && Pending.Remove(card) ? item.Count : 0;

    private static void ExpandShadows(ref IEnumerable<(AbstractXuYingCard Shadow, CardPlay Play)> __1)
    {
        __1 = Expand(__1);
    }

    private static IEnumerable<(AbstractXuYingCard, CardPlay)> Expand(IEnumerable<(AbstractXuYingCard Shadow, CardPlay Play)> batch)
    {
        foreach (var pair in batch)
        {
            // Force triggers from Li Qi use the shadow itself as the source and never roll.
            int extras = pair.Play.Card is AbstractXuYingCard ? 0 : Take(pair.Shadow);
            yield return pair;
            for (int i = 0; i < extras; i++) yield return pair;
        }
    }

    private static void AfterConversion(ShiBaiGu __instance, ref Task __result)
    {
        if (Active(__instance)) __result = FinishConversion(__result, __instance);
    }

    private static async Task FinishConversion(Task original, ShiBaiGu source)
    {
        await original;
        // The normal play pays HP, removes the deck original and grants the first
        // Success Gu. Only the combat reward can repeat, never the permanent cost.
        int extras = Take(source);
        var player = source.Owner;
        for (int i = 0; i < extras && player.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding &&
            player.Creature.CombatState is { } combat; i++)
            await CardPileCmd.AddGeneratedCardToCombat(combat.CreateCard<ChengGongGu>(player), PileType.Hand, player);
    }
}
