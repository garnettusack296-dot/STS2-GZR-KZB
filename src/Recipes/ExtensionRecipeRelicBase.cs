using System.Reflection;
using GZR_KZB.Relics;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Entities.RestSite;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Saves.Runs;
using STS2RitsuLib.Interactions.RightClick;

namespace GZR_KZB.Recipes;

public sealed record ExtensionRecipeIngredient(
    string PromptKey,
    Func<CardModel, bool> Matches)
{
    public LocString Prompt => new("card_selection", PromptKey);

    // Matches identifies the real material (e.g. for core priority). Crafting
    // and missing-material hints must also agree on permitted substitutes.
    internal bool AllowWildcard { get; init; } = true;
    internal bool Accepts(CardModel card) => Matches(card) || AllowWildcard && card is FangWeiGu { IsUpgraded: true };
}

/// <summary>
/// Base class for all GZR_KZB ShaZhao recipe relics.
/// Works seamlessly with ExtensionRecipeCraftSystem at campfires and ExtensionRecipeDropPatch in combat rewards.
/// </summary>
public abstract class ExtensionRecipeRelicBase : ExtensionRelicBase, IModRightClickableRelic
{
    // Never maintain a parallel charge: this also checks expiration and return-in-progress.
    private static readonly Func<Parent.Relics.WeiLaiShenRelic, bool>? TryBorrow =
        typeof(Parent.Relics.WeiLaiShenRelic).GetMethod("TryUseRecipeBorrow",
            BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public, Type.EmptyTypes)
            is { ReturnType: var result } method && result == typeof(bool)
                ? method.CreateDelegate<Func<Parent.Relics.WeiLaiShenRelic, bool>>() : null;

    private bool _isCrafted;

    public override RelicRarity Rarity => RelicRarity.Event;

    protected override string FallbackIconPath => ParentMod.Images + "relics/Recipe_BianHuaDao.png";
    protected override string FallbackOutlinePath => ParentMod.Images + "relics/outline/Recipe_BianHuaDao.png";

    public override bool IsUsedUp => IsCrafted;

    public abstract CardModel RewardCard { get; }

    public abstract IReadOnlyList<ExtensionRecipeIngredient> Ingredients { get; }

    // Non-consumable prerequisites also apply to Future Self. Owning the finished
    // card can make synthesis redundant, but does not forbid a temporary loan.
    internal virtual bool MeetsRequirements(Player player) => true;
    internal virtual bool CanAssemble(Player player) => MeetsRequirements(player);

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

    private Parent.Relics.WeiLaiShenRelic? BorrowSource(Player player) =>
        TryBorrow != null && !IsCrafted && !IsMelted && CombatManager.Instance.IsInProgress &&
        player.Relics.Contains(this) && Owner == player && MeetsRequirements(player)
            ? player.GetRelic<Parent.Relics.WeiLaiShenRelic>() : null;

    public bool CanHandleRightClickLocal(ModRightClickContext context) =>
        context.Model == this && BorrowSource(context.Player) != null;

    public async Task OnRightClick(ModRightClickExecutionContext context)
    {
        // RitsuLib already queued and synchronized this exact relic for each peer.
        // The parent's second message would look up only its own AbstractRecipeRelic.
        var player = context.Player;
        if (context.Model != this || BorrowSource(player) is not { } future ||
            player.Creature.CombatState is not { } combat || TryBorrow?.Invoke(future) != true) return;

        Flash();
        await CardPileCmd.AddGeneratedCardToCombat(combat.CreateCard(RewardCard, player), PileType.Hand, player);
    }

#if MY_GUZHENREN
    public override bool ShouldDisableRemainingRestSiteOptions(Player player) =>
        player != Owner || IsCrafted || !KaiCampfireBridge.KeepCrafting(player);
#endif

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
