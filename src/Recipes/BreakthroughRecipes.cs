using GZR_KZB.Cards;
using GZR_KZB.Core;
using GZR_KZB.Shazhao;
using MegaCrit.Sts2.Core.Models;
using STS2RitsuLib.Interop.AutoRegistration;

namespace GZR_KZB.Recipes;

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class RecipeXinJinHuoChuan : ExtensionRecipeRelicBase
{
    private static readonly IReadOnlyList<ExtensionRecipeIngredient> Required =
    [
        new("GZR_KZB_PATH_XINJINHUOCHUAN_CORE", static c => c is Gu.TunHuoGu { IsUpgraded: true }),
        new("GZR_KZB_PATH_XINJINHUOCHUAN_AUX", static c => c is GuZhenRenCardTemplate { Rank: >= 6 and <= 9 }
            and not AbstractGuWuCard and not AbstractXuYingCard && MainDaoResonanceSystem.IsStandardDroppableCard(c) &&
            c.Tags.Contains(GuZhenRenTags.YanDao))
    ];

    public override CardModel RewardCard => ModelDb.Card<XinJinHuoChuan>();
    public override IReadOnlyList<ExtensionRecipeIngredient> Ingredients => Required;
}

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class RecipeTouDeGuangYin : ZhouDaoRecipeRelicBase
{
    private static readonly IReadOnlyList<ExtensionRecipeIngredient> Required =
    [
        new("GZR_KZB_PATH_TOUDEGUANGYIN_CORE", static c => c.IsUpgraded && c is ShunBuZhuan or ZhouMaoXianGu),
        new("GZR_KZB_PATH_TOUDEGUANGYIN_AUX", static c => c is SanGengGu)
    ];

    public override CardModel RewardCard => ModelDb.Card<TouDeGuangYin>();
    public override IReadOnlyList<ExtensionRecipeIngredient> Ingredients => Required;
}
