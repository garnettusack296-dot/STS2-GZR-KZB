using GZR_KZB.Cards;
using GZR_KZB.Shazhao;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;
using STS2RitsuLib.Interop.AutoRegistration;

namespace GZR_KZB.Recipes;

// Two interchangeable cores + a separate upgraded card. Use printed tags, not
// temporary combat conversions, and never sacrifice a Vital Gu or a killer move.
public abstract class PathRecipe<TMove, TFirst, TSecond> : ExtensionRecipeRelicBase
    where TMove : ExtensionShaZhaoCardBase
    where TFirst : ExtensionGuCardBase
    where TSecond : GuZhenRenCardTemplate
{
    public sealed override CardModel RewardCard => ModelDb.Card<TMove>();
    private static readonly string Key = "GZR_KZB_PATH_" + typeof(TMove).Name.ToUpperInvariant();
    private static readonly ExtensionRecipeIngredient[] Materials =
    [
        new(Key + "_CORE", static c => c is TFirst or TSecond),
        new(Key + "_AUX", static c => c is GuZhenRenCardTemplate { IsUpgraded: true }
            and not AbstractBenMingGuCard and not AbstractShaZhaoCard and not AbstractGuWuCard
            && c.Rarity is CardRarity.Common or CardRarity.Uncommon or CardRarity.Rare
            && (c.Tags.Contains(ModelDb.Card<TMove>().Tags.First()) ||
                typeof(TMove) == typeof(TianGuangLunZhuan) && c.Tags.Contains(GuZhenRenTags.GuChongDao)))
    ];
    public sealed override IReadOnlyList<ExtensionRecipeIngredient> Ingredients => Materials;
}

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class RecipeQiShaHongGuang : PathRecipe<QiShaHongGuang, GuangHongGu, BaoYueGuangWangGu> { }
[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class RecipeBaiHongLueYing : PathRecipe<BaiHongLueYing, DaoGuangGu, GuangHongGu> { }
// Both cores are natural Rare cards. The workshop's Light Gu is not the Vital Light Source Gu.
[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class RecipeWanXiangLiuGuang : PathRecipe<WanXiangLiuGuang, BaoYueGuangWangGu, Gu.GuangGu> { }
[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class RecipeGangRouFengKui : PathRecipe<GangRouFengKui, LongJuanGu, XuanFengGu> { }
[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class RecipeImmortalGhostHand : PathRecipe<ImmortalGhostHand, DaDaoXianGu, DaDaoGuiShou> { }
[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class RecipeTunShiTianDi : PathRecipe<TunShiTianDi, ChiKu, ChiKui> { }
[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class RecipeTianGuangLunZhuan : PathRecipe<TianGuangLunZhuan, QingTongSheLiGu, BaiYinSheLiGu> { }
[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class RecipeZhongWangSuoGui : PathRecipe<ZhongWangSuoGui, ChiTieSheLiGu, HuangJinSheLiGu> { }
[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class RecipeRenZhongHaoJie : PathRecipe<RenZhongHaoJie, DaXiaGu, ShuShengGu> { }
[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class RecipeLiangBaiJuShang : PathRecipe<LiangBaiJuShang, QingShang, FuShangXianGu> { }
[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class RecipeJinDingNiuMao : PathRecipe<JinDingNiuMao, JinZhenGu, JinGangGu> { }
[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class RecipeXueYunJinDao : PathRecipe<XueYunJinDao, DuanYunGu, ChaYunGu> { }
[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class RecipeDaErHuaXiao : PathRecipe<DaErHuaXiao, XiaoGu, DaGu> { }
[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class RecipeGuMuQiuLong : PathRecipe<GuMuQiuLong, QingTengGu, CaoRenGu> { }
[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class RecipeTianJiangSanShan : PathRecipe<TianJiangSanShan, PanShiGu, ShanQiuJuKuiGu> { }
[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class RecipeHuiXuanLongYa : PathRecipe<HuiXuanLongYa, GuYiGu, JingTieGuGu> { }
[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class RecipeJuLunGuang : PathRecipe<JuLunGuang, GuangHongGu, LvYaoGu> { }
