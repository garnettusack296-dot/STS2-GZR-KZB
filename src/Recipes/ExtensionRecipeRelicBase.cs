using GZR_KZB.Relics;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Entities.RestSite;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Saves.Runs;

namespace GZR_KZB.Recipes;

public sealed record ExtensionRecipeIngredient(
    string PromptKey,
    Func<CardModel, bool> Matches)
{
    public LocString Prompt => new("card_selection", PromptKey);
}

/// <summary>
/// Base class for all GZR_KZB ShaZhao recipe relics.
/// Works seamlessly with ExtensionRecipeCraftSystem at campfires and ExtensionRecipeDropPatch in combat rewards.
/// </summary>
public abstract class ExtensionRecipeRelicBase : ExtensionRelicBase
{
    private bool _isCrafted;

    public override RelicRarity Rarity => RelicRarity.Event;

    protected override string FallbackIconPath => "res://GuZhenRen/images/relics/Recipe_BianHuaDao.png";
    protected override string FallbackOutlinePath => "res://GuZhenRen/images/relics/outline/Recipe_BianHuaDao.png";

    public override bool IsUsedUp => IsCrafted;

    public abstract CardModel RewardCard { get; }

    public abstract IReadOnlyList<ExtensionRecipeIngredient> Ingredients { get; }

    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
    [
        HoverTipFactory.FromCard(RewardCard, false)
    ];

    [SavedProperty]
    public bool IsCrafted
    {
        get => _isCrafted;
        set
        {
            AssertMutable();
            _isCrafted = value;
            Status = value ? RelicStatus.Disabled : RelicStatus.Normal;
        }
    }

    public override bool TryModifyRestSiteOptions(Player player, ICollection<RestSiteOption> options)
    {
        if (!ExtensionRecipeCraftSystem.GetAvailableRecipes(player).Any()
            || options.OfType<AssembleExtensionShaZhaoRestSiteOption>().Any())
        {
            return false;
        }

        options.Add(new AssembleExtensionShaZhaoRestSiteOption(player));
        return true;
    }
}
