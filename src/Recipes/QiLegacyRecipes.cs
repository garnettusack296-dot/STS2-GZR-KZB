using GZR_KZB.Cards;
using GZR_KZB.Shazhao;
using STS2RitsuLib.Interop.AutoRegistration;

namespace GZR_KZB.Recipes;

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class RecipeGuiHaiQiZong() : QiRecipe<GuiHaiQiZong, TianQiXianGu>(static c => c is DiQiXianGu) { }

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class RecipeShangQiBuJieXiaQi() : QiRecipe<ShangQiBuJieXiaQi, ShangQiXianGu>(static c => c is XiaQiXianGu) { }
