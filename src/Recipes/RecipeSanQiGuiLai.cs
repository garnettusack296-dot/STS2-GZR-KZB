using GZR_KZB.Cards;
using GZR_KZB.Shazhao;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using STS2RitsuLib.Interop.AutoRegistration;

namespace GZR_KZB.Recipes;

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class RecipeSanQiGuiLai : ExtensionRecipeRelicBase
{
    // The three named Gu are paid first. A spare copy can fill the final slot;
    // the printed Gu type and rank, not a temporary Qi tag, define eligibility.
    private static readonly IReadOnlyList<ExtensionRecipeIngredient> Materials =
    [
        new("GZR_KZB_PATH_SANQIGUILAI_TIAN", static c => c is TianQiXianGu) { AllowWildcard = false },
        new("GZR_KZB_PATH_SANQIGUILAI_DI", static c => c is DiQiXianGu) { AllowWildcard = false },
        new("GZR_KZB_PATH_SANQIGUILAI_REN", static c => c is RenQiXianGu) { AllowWildcard = false },
        new("GZR_KZB_PATH_SANQIGUILAI_AUX", static c => c is QiCard { Rank: > 0 }) { AllowWildcard = false }
    ];

    public override CardModel RewardCard => ModelDb.Card<SanQiGuiLai>();
    public override IReadOnlyList<ExtensionRecipeIngredient> Ingredients => Materials;
    internal override bool CanAssemble(Player player) =>
        MeetsRequirements(player) && !player.Deck.Cards.Any(c => c is SanQiGuiLai);
}
