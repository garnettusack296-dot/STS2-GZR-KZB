using GuZhenRen.Cards;
using GZR_KZB.Assets;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using STS2RitsuLib.Cards.DynamicVars;
using STS2RitsuLib.Scaffolding.Content;

namespace GZR_KZB.Cards;

/// <summary>
/// Reusable base class for all GZR_KZB Gu cards.
/// Automatically resolves res://GZR_KZB/images/cards/{ClassName}.png if present on disk,
/// otherwise falls back to RitsuLib's built-in card placeholder art.
/// </summary>
public abstract class ExtensionGuCardBase : GuZhenRenCardTemplate
{
    protected virtual string ArtFileName => GetType().Name;

    public override CardAssetProfile AssetProfile => new(
        PortraitPath: ModAssetPaths.CardArtOrPlaceholder(ArtFileName));

    protected ExtensionGuCardBase(
        int energyCost,
        CardType cardType,
        CardRarity rarity,
        TargetType targetType,
        bool upgrades = true)
        : base(energyCost, cardType, rarity, targetType, upgrades)
    {
    }

    protected static PowerVar<TPower> PowerVarWithTip<TPower>(decimal amount)
        where TPower : PowerModel
    {
        var powerVar = new PowerVar<TPower>(amount);
        powerVar.WithTooltip(_ => CreatePowerTooltip<TPower>());
        return powerVar;
    }

    private static IHoverTip CreatePowerTooltip<TPower>()
        where TPower : PowerModel
    {
        var power = ModelDb.Power<TPower>();
        var description = power.Description;
        description.Add("Amount", "[blue]X[/blue]");
        description.Add("singleStarIcon", "[img]res://images/packed/sprite_fonts/star_icon.png[/img]");
        description.Add("energyPrefix", EnergyIconHelper.GetPrefix(power));
        return new HoverTip(power, description.GetFormattedText(), isSmart: false);
    }
}
