using GZR_KZB.Assets;
using MegaCrit.Sts2.Core.Entities.Cards;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Content;

namespace GZR_KZB.Cards;

// Use the native Curse / Unplayable contract, not a Gu with an artificial rank.
// Register for saves and localization, never in the shared random curse pool.
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class SpentGuMaterial() : ModCardTemplate(-1, CardType.Curse, CardRarity.Curse,
    TargetType.None, showInCardLibrary: false)
{
    public override int MaxUpgradeLevel => 0;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Unplayable];
    public override bool CanBeGeneratedInCombat => false;
    public override bool CanBeGeneratedByModifiers => false;
    public override bool IsAllowedInBlitz => false;
    public override CardAssetProfile AssetProfile => new(PortraitPath:
        ModAssetPaths.CardArtOrPlaceholder(nameof(SpentGuMaterial)) ?? ModAssetPaths.CardArt(nameof(RongCaiGu)));
}
