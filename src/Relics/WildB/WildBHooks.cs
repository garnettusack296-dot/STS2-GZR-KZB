using GZR_KZB.Cards;
using GZR_KZB.Core;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;

namespace GZR_KZB.Relics;

internal static class WildBHooks
{
    internal static void Initialize()
    {
        DaoHenConversionTracker.RegisterListener(static (owner, _, _) =>
            owner.Player?.GetRelic<RecklessTotem>()?.Finish() ?? Task.CompletedTask);

        // There is no AfterCardUpgraded hook. Listen after the real upgrade on
        // a card in a combat pile. A preview, a saved upgrade loaded into the
        // deck, and a clone upgraded before entering a pile must all be inert.
        try
        {
            var upgrade = AccessTools.DeclaredMethod(typeof(CardModel), nameof(CardModel.UpgradeInternal), [typeof(bool)]);
            new Harmony(Entry.ModId + ".WildUpgrades").Patch(upgrade,
                postfix: new HarmonyMethod(typeof(WildBHooks), nameof(Upgraded)));
        }
        catch (Exception e) { Entry.Logger.Warn($"Combat upgrade relics disabled: {e.Message}"); }
    }

    private static void Upgraded(CardModel __instance, bool __0)
    {
        if (__0 || __instance.Pile?.Type is not (PileType.Hand or PileType.Draw or PileType.Discard or PileType.Exhaust or PileType.Play) ||
            __instance.Owner is not { PlayerCombatState: { } state } p || !state.AllCards.Contains(__instance)) return;
        p.GetRelic<EmperorCityFresco>()?.Note(__instance);
        p.GetRelic<ScholarInkstone>()?.Train(__instance);
    }

    internal static Task Rolled(PlayerChoiceContext context, Player player, int count) => count switch
    {
        0 when player.GetRelic<FoxtailGrass>() is { } grass => grass.Miss(context),
        >= 3 when player.GetRelic<GiantSunDiceCup>() is { } dice => dice.Jackpot(),
        _ => Task.CompletedTask
    };

    internal static IEnumerable<Creature> Retainers(Player p) =>
#if MY_GUZHENREN
        KaiDominion.Retainers(p);
#else
        Retinue.Team(p);
#endif
}
