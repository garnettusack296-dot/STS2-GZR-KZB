using GZR_KZB.Cards;
using GZR_KZB.Powers;
using HarmonyLib;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.UI;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.addons.mega_text;

namespace GZR_KZB.Core;

// Keep the vanilla spending API non-negative. Only Link+ may earn energy, and only
// at the single payment boundary (never during previews, auto-plays or replays).
internal static class RulePricing
{
    internal static bool Ready { get; private set; }
    internal static void Initialize()
    {
        var h = new Harmony(Entry.ModId + ".RulePricing");
        HarmonyMethod Handler(string name) => new(typeof(RulePricing), name);
        try
        {
            h.Patch(AccessTools.DeclaredMethod(typeof(Hook), nameof(Hook.ModifyEnergyCostInCombat)),
                postfix: Handler(nameof(Cost)));
            h.Patch(AccessTools.DeclaredMethod(typeof(CardModel), nameof(CardModel.SpendResources)),
                prefix: Handler(nameof(Reserve)), postfix: Handler(nameof(Paid)));
            h.Patch(AccessTools.DeclaredMethod(typeof(CardEnergyCost), nameof(CardEnergyCost.GetAmountToSpend)),
                postfix: Handler(nameof(FreeX)));
            h.Patch(AccessTools.DeclaredMethod(typeof(Hook), nameof(Hook.ModifyCardPlayCount)),
                postfix: Handler(nameof(CapLimitedUses)));
            h.Patch(AccessTools.DeclaredMethod(typeof(NCard), "UpdateEnergyCostVisuals", [typeof(PileType)]),
                postfix: Handler(nameof(Label)));
            Ready = true;
        }
        catch (Exception ex)
        {
            h.UnpatchAll(h.Id);
            Entry.Logger.Warn($"[RulePricing] Dynamic cost unavailable: {ex.Message}");
        }
    }

    internal static void Refresh(Player player)
    {
        if (player.PlayerCombatState is not { } state) return;
        foreach (var c in state.Hand.Cards.ToArray()) c.InvokeEnergyCostChanged();
    }

    private static void Cost(CardModel __1, decimal __2, ref decimal __result)
    {
        var card = __1;
        if (!card.IsMutable || __2 < 0 || card.CombatState == null || card.EnergyCost.CostsX) return;
        var body = card.Owner.Creature;
        var link = body.GetPower<RuleLinkPower>();
        var extra = body.GetPowerAmount<RuleAmplifyPower>();
        bool free = body.HasPower<RuleGatePower>();
        if (extra == 0 && !free && link == null) return;
        decimal price = Math.Max(0, __result) + extra - (link?.Discount(card) ?? 0);
        if (link?.PaysSurplus != true) price = Math.Max(0, price);
        __result = free ? Math.Min(0, price) : price;
    }

    internal static int Signed(CardModel card)
    {
        var cost = card.EnergyCost;
        if (!card.IsMutable || card.CombatState is not { } fight || cost.CostsX || cost.Canonical < 0 ||
            card.Owner.Creature.GetPower<RuleLinkPower>() is not { PaysSurplus: true } link || link.Discount(card) == 0)
            return cost.GetResolved();
        return (int)Hook.ModifyEnergyCostInCombat(fight, card, cost.GetWithModifiers(CostModifiers.Local));
    }

    private static void Reserve(CardModel __instance, out int __state)
    {
        __state = 0;
        if (__instance.Pile?.Type == PileType.Hand && !__instance.EnergyCost.CostsX &&
            __instance.Owner.Creature.GetPower<RuleLinkPower>() is { PaysSurplus: true } link && link.Discount(__instance) > 0)
            __state = Math.Max(0, -Signed(__instance));
    }

    private static void Paid(CardModel __instance, int __state, ref Task<(int, int)> __result)
    {
        if (__state > 0) __result = Rebate(__result, __instance.Owner, __state);
    }

    private static async Task<(int, int)> Rebate(Task<(int, int)> payment, Player owner, int amount)
    {
        var paid = await payment;
        if (paid.Item1 == 0 && owner.Creature.IsAlive && owner.PlayerCombatState != null)
            await PlayerCmd.GainEnergy(amount, owner);
        return paid;
    }

    private static void FreeX(CardEnergyCost __instance, CardModel ____card, ref int __result)
    {
        if (__instance.CostsX && ____card.IsMutable && ____card.CombatState != null &&
            ____card.Owner.Creature.HasPower<RuleGatePower>()) __result = 0;
    }

    private static void CapLimitedUses(CardModel __1, ref int __result)
    {
        if (__1 is DouXianGu duel) __result = Math.Min(__result, duel.Left);
        if (__1 is TouShengXianGu life) __result = Math.Min(__result, life.Remaining);
        if (__1 is Shazhao.SanQiGuiLai or ThreeQiForm) __result = Math.Min(__result, 1);
    }

    private static void Label(NCard __instance, PileType __0, MegaLabel ____energyLabel)
    {
        if (__0 != PileType.Hand || __instance.Visibility != ModelVisibility.Visible ||
            __instance.Model is not { IsMutable: true } card || card.EnergyCost.CostsX ||
            card.Pile?.Type != PileType.Hand || card.Owner.Creature.GetPower<RuleLinkPower>() is not { PaysSurplus: true }) return;
        var signed = Signed(card);
        if (signed < 0) ____energyLabel.SetTextAutoSize(signed.ToString());
    }
}
