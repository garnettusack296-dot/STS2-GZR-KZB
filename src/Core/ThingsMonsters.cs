using MegaCrit.Sts2.Core.Models;

namespace GZR_KZB.Core;

// STS2_Things 3.4.1 loads its implementation from an embedded assembly. Match
// the registered model, not the bootstrap DLL, a localized title or a loose ID prefix.
internal static class ThingsMonsters
{
    private static string? Identity(MonsterModel model)
    {
        var type = model.GetType();
        return type.Namespace == "STS2_Things.Monsters" && type.Assembly.GetName().Name == "STS2_Things"
            ? type.Name : null;
    }

    // Kai can also have native recruits that the original book cannot deploy.
    // Only the named principals cost extra, not their tentacles, minions or props.
    internal static int Cost(MonsterModel model) => Identity(model) switch
    {
        "ThingsScaleBeetle" or "ThingsSnappingJaxtree" or "ThingsOriginFogmog" or "ThingsBowlbugProgenitor"
            or "ThingsAbyssalInkmaw" or "ThingsCaveGodBody" or "ThingsGravetideSlug" or "ThingsTheLegacy"
            or "ThingsImaginationBeast" or "ThingsSunCelestial" or "ThingsMoonCelestial" or "ThingsEclipseCelestial"
            or "ThingsHumanFaceTowerBastion" or "ThingsHumanFaceTowerLament" or "ThingsHumanFaceTowerMockery"
            or "ThingsHumanFaceTowerWrath" => 3,
        "ThingsReverseSalamander" or "ThingsRadioJellyfish" or "ThingsBrakeFiend" or "ThingsCoalbellyFurnace"
            or "ThingsEclipseDevourer" or "ThingsGreedyTome" or "ThingsVakuuRemnant" or "ThingsCorsairGalleon"
            or "ThingsMycorrhizalBulwark" or "ThingsMycorrhizalVanguard" or "ThingsHumanFaceColumn" or "ThingsSoulRoes" => 2,
        _ => 1
    };

#if !MY_GUZHENREN
    // Only standalone bodies. Do not opt future types, encounter controllers,
    // phase transitions, held cards or enemy-side death scripts into the roster.
    internal static bool CanDeploy(MonsterModel model) => Identity(model) is
        ("ThingsLanternFish" or "ThingsCaveMaw" or "ThingsScalePeeler" or "ThingsWaterSponge"
        or "ThingsSilkMoth" or "ThingsGreatSilkMoth" or "ThingsHangingWorm" or "ThingsHangingCocoon"
        or "ThingsBloodwingMoth" or "ThingsLagavulinHatchling" or "ThingsSoulRoe" or "ThingsMisprintTypeImp"
        or "ThingsStainedGlassSparrow" or "ThingsTeapotHermitCrab" or "ThingsFleetingEcho"
        or "ThingsChromaticSlimeSmallAmber" or "ThingsChromaticSlimeSmallAzure" or "ThingsChromaticSlimeSmallCrimson"
        or "ThingsReverseSalamander" or "ThingsRadioJellyfish" or "ThingsBrakeFiend" or "ThingsCoalbellyFurnace"
        or "ThingsScaleBeetle" or "ThingsSnappingJaxtree") &&
        model.Id.Entry is { Length: > 0 } entry && !entry.Contains(',') && !entry.Contains(';') &&
        ModelDb.GetByIdOrNull<AbstractModel>(model.Id)?.GetType() == model.GetType();
#endif
}
