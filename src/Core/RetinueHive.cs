#if !MY_GUZHENREN
using GZR_KZB.Powers;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;

namespace GZR_KZB.Core;

internal static class RetinueHive
{
    internal static void Initialize()
    {
        var hook = AccessTools.DeclaredMethod(typeof(PersonalHivePower), nameof(PersonalHivePower.AfterDamageReceived));
        if (hook == null)
        {
            Entry.Logger.Warn("[RetinueHive] Personal Hive damage callback not found.");
            return;
        }
        new Harmony(Entry.ModId + ".RetinueHive").Patch(hook, prefix: new HarmonyMethod(typeof(RetinueHive), nameof(ResolveOwner)));
    }

    // Hive only translates Osty to its owner before creating Dazed from dealer.Player.
    // Change this callback's argument only: the fighter still deals the hit, and the
    // original Hive handles its stack count, random insertion and card-generation hooks.
    private static void ResolveOwner(PersonalHivePower __instance, Creature target, ValueProp props, ref Creature? dealer)
    {
        if (target == __instance.Owner && props.IsPoweredAttack() &&
            dealer is { Player: null, PetOwner: { } owner } && dealer.HasPower<RetainerPower>())
            dealer = owner.Creature;
    }
}
#endif
