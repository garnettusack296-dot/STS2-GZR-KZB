using GZR_KZB.Cards;
using GZR_KZB.Shazhao;
using STS2RitsuLib.Interop.AutoRegistration;

namespace GZR_KZB.Recipes;

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class RecipeJingMianDianMang : PathRecipe<JingMianDianMang, CuiHuoGu, LeiLian> { }
[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class RecipeLongXingBingXue : PathRecipe<LongXingBingXue, LengCuiGu, BingLian> { }
[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class RecipeMenLeiShiGu : PathRecipe<MenLeiShiGu, FengMo, FengXiangGu> { }
[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class RecipeSiHaiJieZhun : PathRecipe<SiHaiJieZhun, WenLuGu, ShuiLianGu> { }
[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class RecipeYingXue : PathRecipe<YingXue, NingCuiGu, FanRanGu> { }
[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class RecipeTuiYiBuHaiKuoTianKong : PathRecipe<TuiYiBuHaiKuoTianKong, RongCaiGu, BaiZhanBuDaiGu> { }
