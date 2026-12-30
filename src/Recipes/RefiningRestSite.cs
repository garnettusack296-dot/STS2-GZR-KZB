using GZR_KZB.Assets;
using GZR_KZB.Core;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.RestSite;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Runs;
using STS2RitsuLib;
using STS2RitsuLib.Patching.Core;
using STS2RitsuLib.Patching.Models;
using STS2RitsuLib.Scaffolding.Content;

namespace GZR_KZB.Recipes;

internal static class RefiningRestSite
{
    private static bool _active;

    internal static void Initialize()
    {
        if (_active) return;
        var patcher = RitsuLibFramework.CreatePatcher(Entry.ModId, "refining-rest-site");
#if MY_GUZHENREN
        // Do not offer a potentially free action if Kai's pruning contract changes.
        patcher.RegisterPatch<KaiActionPatch>();
#endif
        patcher.RegisterPatch<AddOptionPatch>();
        patcher.RegisterPatch<CampSelection>();
        _active = patcher.PatchAll();
        if (!_active) Entry.Logger.Warn("Campfire refinement unavailable; keeping the original rest options.");
        CampPager.Initialize();
    }

    // The game generates each owner's full option list on every peer and sends
    // an index. Never consult the local character, local preferences or page.
    internal static bool CanOffer(Player player) => player.Character is FangYuanCharacter &&
        (RunManager.Instance.NetService?.Type switch
        {
            NetGameType.Singleplayer => player.RunState.Players.Count == 1,
            NetGameType.Host or NetGameType.Client or NetGameType.Replay => NormalCamp(player),
            _ => false
        });

    private static bool NormalCamp(Player player) => player.RunState is
        { GameMode: GameMode.Standard or GameMode.Dread, IsCustomGame: false };

    // Keep pre-existing solo promotions in other modes, but not the wager.
    internal static bool CanOfferFurnace(Player player) => CanOffer(player) && NormalCamp(player);

    // Refinement belongs to Fang Yuan, not to a particular recipe or starter relic.
    private sealed class AddOptionPatch : IPatchMethod
    {
        public static string PatchId => "gzr_kzb_refining_rest_site";
        public static string Description => "Offer Gu refinement at Fang Yuan rest sites";
        public static bool IsCritical => true;
        public static ModPatchTarget[] GetTargets() =>
            [PatchTarget.Method<RestSiteOption>(nameof(RestSiteOption.Generate), typeof(Player))];

        public static void Postfix(Player player, List<RestSiteOption> __result)
        {
            if (!_active || !CanOffer(player)) return;
            if (!__result.Any(o => o is RefiningRestSiteOption))
                __result.Add(new RefiningRestSiteOption(player));
            if (CanOfferFurnace(player) && !__result.Any(o => o is FurnaceRestSiteOption))
                __result.Add(new FurnaceRestSiteOption(player));
        }
    }

#if MY_GUZHENREN
    // Kai normally recognizes only MegaCrit and MyGuZhenRen namespaces. Let its
    // existing success, tent, extra smith and craft-only checks handle this one too.
    private sealed class KaiActionPatch : IPatchMethod
    {
        public static string PatchId => "gzr_kzb_refining_kai_action";
        public static string Description => "Count refinement as a regular action for Kai's campfire filter";
        public static bool IsCritical => true;
        public static ModPatchTarget[] GetTargets() =>
            [PatchTarget.Method<Parent.Patches.RestSiteChoiceSyncPatch>("ConsumesCampfireAction", typeof(RestSiteOption))];

        public static void Postfix(RestSiteOption option, ref bool __result)
        {
            if (option is RefiningRestSiteOption or FurnaceRestSiteOption) __result = true;
        }
    }
#endif
}

internal sealed class RefiningRestSiteOption(Player owner) : ModRestSiteOptionTemplate(owner)
{
    public override string OptionId => "GZR_KZB_REFINE";
    public override RestSiteOptionAssetProfile AssetProfile => new(ModAssetPaths.RelicIcon(nameof(Relics.LianGuDing)));
    public override bool IsEnabled => RefiningRestSite.CanOffer(Owner) && PromotionSystem.HasRoutes(Owner);

    // The synchronizer records and spends the action only when the selection succeeds.
    public override Task<bool> OnSelect() => IsEnabled ? PromotionSystem.TryRefine(Owner) : Task.FromResult(false);
}

internal sealed class FurnaceRestSiteOption(Player owner) : ModRestSiteOptionTemplate(owner)
{
    internal const string Id = "GZR_KZB_FURNACE";
    public override string OptionId => Id;
    public override RestSiteOptionAssetProfile AssetProfile => new(ModAssetPaths.RelicIcon(nameof(Relics.LianGuDing)));
    public override bool IsEnabled => FreeFurnace.CanOfferAtCamp(Owner);
    public override Task<bool> OnSelect() => FreeFurnace.TryAtCamp(Owner);
}
