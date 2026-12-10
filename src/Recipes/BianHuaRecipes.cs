using GuZhenRen.CardPools;
using GuZhenRen.Cards;
using GuZhenRen.Tags;
using GZR_KZB.Cards;
using GZR_KZB.Shazhao;
using MegaCrit.Sts2.Core.Models;
using STS2RitsuLib.Interop.AutoRegistration;

namespace GZR_KZB.Recipes;

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class RecipeBenLeiHuangNiaoBian : ExtensionRecipeRelicBase
{
    private static readonly IReadOnlyList<ExtensionRecipeIngredient> Required =
    [
        new("GZR_KZB_INGREDIENT_TAIDU_UPGRADED", static c => c is TaiDuGu { IsUpgraded: true }),
        new("GZR_KZB_INGREDIENT_ANY_BIANHUA_GU", static c =>
            c is GuZhenRenCardTemplate { Rank: >= 1 and <= 9 }
            && GuZhenRenTagRules.HasEffectiveTag(c, GuZhenRenTags.BianHuaDao))
    ];

    public override CardModel RewardCard => ModelDb.Card<BenLeiHuangNiaoBian>();
    public override IReadOnlyList<ExtensionRecipeIngredient> Ingredients => Required;
}

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class RecipeNeiXiLvYuBian : ExtensionRecipeRelicBase
{
    private static readonly IReadOnlyList<ExtensionRecipeIngredient> Required =
    [
        new("GZR_KZB_INGREDIENT_BIANTONG_UPGRADED", static c => c is BianTong { IsUpgraded: true }),
        new("GZR_KZB_INGREDIENT_ANY_BIANHUA_GU", static c =>
            c is GuZhenRenCardTemplate { Rank: >= 1 and <= 9 }
            && GuZhenRenTagRules.HasEffectiveTag(c, GuZhenRenTags.BianHuaDao))
    ];

    public override CardModel RewardCard => ModelDb.Card<NeiXiLvYuBian>();
    public override IReadOnlyList<ExtensionRecipeIngredient> Ingredients => Required;
}

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class RecipeHuLunLanBaoBian : ExtensionRecipeRelicBase
{
    private static readonly IReadOnlyList<ExtensionRecipeIngredient> Required =
    [
        new("GZR_KZB_INGREDIENT_BIANYI_UPGRADED", static c => c is BianYiGu { IsUpgraded: true }),
        new("GZR_KZB_INGREDIENT_ANY_BIANHUA_GU", static c =>
            c is GuZhenRenCardTemplate { Rank: >= 1 and <= 9 }
            && GuZhenRenTagRules.HasEffectiveTag(c, GuZhenRenTags.BianHuaDao))
    ];

    public override CardModel RewardCard => ModelDb.Card<HuLunLanBaoBian>();
    public override IReadOnlyList<ExtensionRecipeIngredient> Ingredients => Required;
}

/// <summary>
/// 自由残缺变蛊方（方案1·双轨制）：任意 2 张三怪杀招 + 任意六转以上变化道仙蛊。
/// </summary>
[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class RecipeZiYouCanQueBian : ExtensionRecipeRelicBase
{
    private static bool IsThreeBeastShaZhao(CardModel c) =>
        c is BenLeiHuangNiaoBian or NeiXiLvYuBian or HuLunLanBaoBian;

    private static readonly IReadOnlyList<ExtensionRecipeIngredient> Required =
    [
        new("GZR_KZB_INGREDIENT_BEAST_SHAZHAO_1", IsThreeBeastShaZhao),
        new("GZR_KZB_INGREDIENT_BEAST_SHAZHAO_2", IsThreeBeastShaZhao),
        new("GZR_KZB_INGREDIENT_BIANHUA_XIANGU", static c =>
            c is GuZhenRenCardTemplate { Rank: >= 6 and <= 9 }
            && GuZhenRenTagRules.HasEffectiveTag(c, GuZhenRenTags.BianHuaDao))
    ];

    public override CardModel RewardCard => ModelDb.Card<ZiYouCanQueBian>();
    public override IReadOnlyList<ExtensionRecipeIngredient> Ingredients => Required;
}

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class RecipeShangGuJianJiaoBian : ExtensionRecipeRelicBase
{
    private static readonly IReadOnlyList<ExtensionRecipeIngredient> Required =
    [
        new("GZR_KZB_INGREDIENT_JIAO_COMPONENT_UPGRADED", static c =>
            c is JiaoZhuaGu { IsUpgraded: true }
                or JiaoJingGu { IsUpgraded: true }
                or JiaoJiaoGu { IsUpgraded: true }),
        new("GZR_KZB_INGREDIENT_JIAN_OR_BIANHUA_GU", static c =>
            c is GuZhenRenCardTemplate { Rank: >= 1 and <= 9 }
            && (GuZhenRenTagRules.HasEffectiveTag(c, GuZhenRenTags.JianDao)
                || GuZhenRenTagRules.HasEffectiveTag(c, GuZhenRenTags.BianHuaDao)))
    ];

    public override CardModel RewardCard => ModelDb.Card<ShangGuJianJiaoBian>();
    public override IReadOnlyList<ExtensionRecipeIngredient> Ingredients => Required;
}

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class RecipeBuGuaGuiBianHua : ExtensionRecipeRelicBase
{
    private static readonly IReadOnlyList<ExtensionRecipeIngredient> Required =
    [
        new("GZR_KZB_INGREDIENT_BUGUAGUIBEI_UPGRADED", static c => c is BuGuaGuiBei { IsUpgraded: true }),
        new("GZR_KZB_INGREDIENT_GUI_COMPONENT", static c => c is GuiXiGu or LingJiaGu)
    ];

    public override CardModel RewardCard => ModelDb.Card<BuGuaGuiBianHua>();
    public override IReadOnlyList<ExtensionRecipeIngredient> Ingredients => Required;
}
