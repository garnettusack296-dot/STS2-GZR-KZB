using GZR_KZB.Cards;
using GZR_KZB.Shazhao;
using MegaCrit.Sts2.Core.Models;
using STS2RitsuLib.Interop.AutoRegistration;

namespace GZR_KZB.Recipes;

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class RecipeYiRuoShengQiang : ExtensionRecipeRelicBase
{
    private static readonly IReadOnlyList<ExtensionRecipeIngredient> Required =
    [
        new("GZR_KZB_PATH_YIRUOSHENGQIANG_CORE", static c => c is QiangGu),
        new("GZR_KZB_PATH_YIRUOSHENGQIANG_AUX", static c => c is RuoGu)
    ];

    public override CardModel RewardCard => ModelDb.Card<YiRuoShengQiang>();
    public override IReadOnlyList<ExtensionRecipeIngredient> Ingredients => Required;
}
