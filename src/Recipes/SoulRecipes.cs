using GZR_KZB.Cards;
using GZR_KZB.Shazhao;
using STS2RitsuLib.Interop.AutoRegistration;

namespace GZR_KZB.Recipes;

// Each pair includes one distinct common Gu. PathRecipe requires a second,
// upgraded Soul card even for a dual-path move.
[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class RecipeHunYa : PathRecipe<HunYa, GuiJiaoGu, HunXiaoGu> { }
[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class RecipeRanHunBaoYun : PathRecipe<RanHunBaoYun, GuiHuoGu, LianJingHuaShenGu> { }
[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class RecipeLuoPoYin : PathRecipe<LuoPoYin, MuJiGu, JingHunGu> { }
[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class RecipeBaiBaShiNu : PathRecipe<BaiBaShiNu, LangHunGu, SheHunGu> { }
[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class RecipeHunShouZhaoLai : PathRecipe<HunShouZhaoLai, DanShiGu, HunShouLingGu> { }
[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class RecipeHunShouZhanChang : PathRecipe<HunShouZhanChang, SouHunGu, ZangHunChan> { }
[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class RecipeYanDi : PathRecipe<YanDi, GuiLianGu, QianHunShouYiGu> { }
