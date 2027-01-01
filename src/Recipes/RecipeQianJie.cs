using GZR_KZB.Cards;
using GZR_KZB.Core;
using GZR_KZB.Shazhao;
using MegaCrit.Sts2.Core.Models;
using STS2RitsuLib.Interop.AutoRegistration;

namespace GZR_KZB.Recipes;

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class RecipeQianJie : ExtensionRecipeRelicBase
{
    private static readonly IReadOnlyList<ExtensionRecipeIngredient> Materials =
    [
        new("GZR_KZB_PATH_QIANJIE_CORE", static c => c is JieXianGu),
        new("GZR_KZB_PATH_QIANJIE_AUX", static c => c is GuZhenRenCardTemplate { IsUpgraded: true }
            and not AbstractGuWuCard and not AbstractXuYingCard && MainDaoResonanceSystem.IsStandardDroppableCard(c)
            && c.Tags.Contains(GuZhenRenTags.LuDao))
    ];
    public override CardModel RewardCard => ModelDb.Card<QianJie>();
    public override IReadOnlyList<ExtensionRecipeIngredient> Ingredients => Materials;
}
