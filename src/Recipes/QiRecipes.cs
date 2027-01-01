using GZR_KZB.Cards;
using GZR_KZB.Shazhao;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using STS2RitsuLib.Interop.AutoRegistration;

namespace GZR_KZB.Recipes;

// These formulas have exactly one core, unlike the interchangeable PathRecipe
// cores. A domain teaches its move on acquisition; the formula can recover a lost one.
public abstract class QiRecipe<TMove, TCore>(Func<CardModel, bool> auxiliary) : ExtensionRecipeRelicBase
    where TMove : ExtensionShaZhaoCardBase
    where TCore : QiCard
{
    private static readonly string Key = "GZR_KZB_PATH_" + typeof(TMove).Name.ToUpperInvariant();
    public sealed override CardModel RewardCard => ModelDb.Card<TMove>();
    public sealed override IReadOnlyList<ExtensionRecipeIngredient> Ingredients { get; } =
    [
        new(Key + "_CORE", static c => c is TCore),
        new(Key + "_AUX", auxiliary)
    ];

    internal sealed override bool CanAssemble(Player player) =>
        MeetsRequirements(player) && !player.Deck.Cards.Any(c => c is TMove);

    // Only the nine actual Gu derive from QiCard with a rank. No Vital Gu,
    // opening action, rankless fragment or combat-only path conversion qualifies.
    protected static bool UpgradedQi(CardModel card) => card is QiCard { IsUpgraded: true, Rank: > 0 };
}

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class RecipeQiWall() : QiRecipe<QiWall, QiJiaGu>(static c => c is YingQiGu) { }

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class RecipeQiShear() : QiRecipe<QiShear, FengQiGu>(static c => c is BaoQiGu) { }

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class RecipeYiQiDaQinNa() : QiRecipe<YiQiDaQinNa, BaoQiGu>(UpgradedQi) { }

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class RecipeWuLiangQiHai() : QiRecipe<WuLiangQiHai, DaQiXianGu>(UpgradedQi) { }

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class RecipeXiXi() : QiRecipe<XiXi, YangMeiTuQiGu>(static c => c is ZhaoQiGu { IsUpgraded: true })
{
    internal override bool MeetsRequirements(Player player) => XiXi.HasDomain(player);
}

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class RecipeHuAng() : QiRecipe<HuAng, HuaQiXianGu>(static c => c is BaoQiGu { IsUpgraded: true })
{
    internal override bool MeetsRequirements(Player player) => HuAng.HasDomain(player);
}
