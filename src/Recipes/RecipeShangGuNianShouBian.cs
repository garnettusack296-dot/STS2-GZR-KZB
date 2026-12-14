using GuZhenRen.CardPools;
using GZR_KZB.Cards;
using GZR_KZB.Shazhao;
using MegaCrit.Sts2.Core.Models;
using STS2RitsuLib.Interop.AutoRegistration;

namespace GZR_KZB.Recipes;

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class RecipeShangGuNianShouBian : ZhouDaoRecipeRelicBase
{
    private static readonly IReadOnlyList<ExtensionRecipeIngredient> Required =
    [
        new("GZR_KZB_INGREDIENT_YEAR_SCALE", static c => c is NianShouLinGu { IsUpgraded: true }),
        new("GZR_KZB_INGREDIENT_YEAR_EYE", static c => c is NianShouTongGu or NianGu)
    ];

    public override CardModel RewardCard => ModelDb.Card<ShangGuNianShouBian>();
    public override IReadOnlyList<ExtensionRecipeIngredient> Ingredients => Required;
}
