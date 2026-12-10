using GuZhenRen.CardPools;
using GuZhenRen.Cards;
using GuZhenRen.Tags;
using GZR_KZB.Cards;
using GZR_KZB.Shazhao;
using MegaCrit.Sts2.Core.Models;
using STS2RitsuLib.Interop.AutoRegistration;

namespace GZR_KZB.Recipes;

public abstract class ZhouDaoRecipeRelicBase : ExtensionRecipeRelicBase
{
    protected override string FallbackIconPath => "res://GuZhenRen/images/relics/Recipe_ZhouDao.png";
    protected override string FallbackOutlinePath => "res://GuZhenRen/images/relics/outline/Recipe_ZhouDao.png";

    protected static bool IsAnyZhouDaoGu(CardModel c) =>
        c is GuZhenRenCardTemplate { Rank: >= 1 and <= 9 }
        && GuZhenRenTagRules.HasEffectiveTag(c, GuZhenRenTags.ZhouDao);
}

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class RecipeDuRiRuNian : ZhouDaoRecipeRelicBase
{
    private static readonly IReadOnlyList<ExtensionRecipeIngredient> Required =
    [
        new("GZR_KZB_INGREDIENT_RIGU_UPGRADED", static c => c is RiGu { IsUpgraded: true }),
        new("GZR_KZB_INGREDIENT_ANY_ZHOUDAO_GU", IsAnyZhouDaoGu)
    ];

    public override CardModel RewardCard => ModelDb.Card<DuRiRuNian>();
    public override IReadOnlyList<ExtensionRecipeIngredient> Ingredients => Required;
}

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class RecipeSanXiHouXian : ZhouDaoRecipeRelicBase
{
    private static readonly IReadOnlyList<ExtensionRecipeIngredient> Required =
    [
        new("GZR_KZB_INGREDIENT_YIHOU_UPGRADED", static c => c is YiHouXianGu { IsUpgraded: true }),
        new("GZR_KZB_INGREDIENT_HUISU_OR_YUEGU", static c => c is HuiSuGu or YueGu)
    ];

    public override CardModel RewardCard => ModelDb.Card<SanXiHouXian>();
    public override IReadOnlyList<ExtensionRecipeIngredient> Ingredients => Required;
}

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class RecipeHouHuanWuQiong : ZhouDaoRecipeRelicBase
{
    private static readonly IReadOnlyList<ExtensionRecipeIngredient> Required =
    [
        new("GZR_KZB_INGREDIENT_YIHOU_UPGRADED", static c => c is YiHouXianGu { IsUpgraded: true }),
        new("GZR_KZB_INGREDIENT_KEGU_OR_SHANRUGU", static c => c is KeGu or ShanRuGu)
    ];

    public override CardModel RewardCard => ModelDb.Card<HouHuanWuQiong>();
    public override IReadOnlyList<ExtensionRecipeIngredient> Ingredients => Required;
}

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class RecipeNianFuLiQiang : ZhouDaoRecipeRelicBase
{
    private static readonly IReadOnlyList<ExtensionRecipeIngredient> Required =
    [
        new("GZR_KZB_INGREDIENT_NIANGU_UPGRADED", static c => c is NianGu { IsUpgraded: true }),
        new("GZR_KZB_INGREDIENT_ANY_ZHOUDAO_GU", IsAnyZhouDaoGu)
    ];

    public override CardModel RewardCard => ModelDb.Card<NianFuLiQiang>();
    public override IReadOnlyList<ExtensionRecipeIngredient> Ingredients => Required;
}

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class RecipeLiuNianBuLi : ZhouDaoRecipeRelicBase
{
    private static readonly IReadOnlyList<ExtensionRecipeIngredient> Required =
    [
        new("GZR_KZB_INGREDIENT_SISHUI_UPGRADED", static c => c is SiShuiLiuNian { IsUpgraded: true }),
        new("GZR_KZB_INGREDIENT_ANY_ZHOUDAO_GU", IsAnyZhouDaoGu)
    ];

    public override CardModel RewardCard => ModelDb.Card<LiuNianBuLi>();
    public override IReadOnlyList<ExtensionRecipeIngredient> Ingredients => Required;
}

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class RecipeChunJian : ZhouDaoRecipeRelicBase
{
    private static readonly IReadOnlyList<ExtensionRecipeIngredient> Required =
    [
        new("GZR_KZB_INGREDIENT_CHUNGU_UPGRADED", static c => c is ChunGu { IsUpgraded: true }),
        new("GZR_KZB_INGREDIENT_ANY_ZHOUDAO_GU", IsAnyZhouDaoGu)
    ];

    public override CardModel RewardCard => ModelDb.Card<ChunJian>();
    public override IReadOnlyList<ExtensionRecipeIngredient> Ingredients => Required;
}

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class RecipeXiaShan : ZhouDaoRecipeRelicBase
{
    private static readonly IReadOnlyList<ExtensionRecipeIngredient> Required =
    [
        new("GZR_KZB_INGREDIENT_XIAGU_UPGRADED", static c => c is XiaGu { IsUpgraded: true }),
        new("GZR_KZB_INGREDIENT_ANY_ZHOUDAO_GU", IsAnyZhouDaoGu)
    ];

    public override CardModel RewardCard => ModelDb.Card<XiaShan>();
    public override IReadOnlyList<ExtensionRecipeIngredient> Ingredients => Required;
}

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class RecipeQiuHao : ZhouDaoRecipeRelicBase
{
    private static readonly IReadOnlyList<ExtensionRecipeIngredient> Required =
    [
        new("GZR_KZB_INGREDIENT_QIUGU_UPGRADED", static c => c is QiuGu { IsUpgraded: true }),
        new("GZR_KZB_INGREDIENT_ANY_ZHOUDAO_GU", IsAnyZhouDaoGu)
    ];

    public override CardModel RewardCard => ModelDb.Card<QiuHao>();
    public override IReadOnlyList<ExtensionRecipeIngredient> Ingredients => Required;
}

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class RecipeDongQiu : ZhouDaoRecipeRelicBase
{
    private static readonly IReadOnlyList<ExtensionRecipeIngredient> Required =
    [
        new("GZR_KZB_INGREDIENT_DONGGU_UPGRADED", static c => c is DongGu { IsUpgraded: true }),
        new("GZR_KZB_INGREDIENT_ANY_ZHOUDAO_GU", IsAnyZhouDaoGu)
    ];

    public override CardModel RewardCard => ModelDb.Card<DongQiu>();
    public override IReadOnlyList<ExtensionRecipeIngredient> Ingredients => Required;
}
