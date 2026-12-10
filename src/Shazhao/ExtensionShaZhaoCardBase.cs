using GuZhenRen.Cards;
using GZR_KZB.Assets;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using STS2RitsuLib.Cards.DynamicVars;
using STS2RitsuLib.Scaffolding.Content;

namespace GZR_KZB.Shazhao;

/// <summary>
/// Base class for all GZR_KZB ShaZhao cards.
/// Inherits GuZhenRen's AbstractShaZhaoCard so it automatically gets excluded from normal reward/shop pools
/// and displays the ShaZhao golden banner & keyword tooltip.
/// </summary>
public abstract class ExtensionShaZhaoCardBase : AbstractShaZhaoCard
{
    protected virtual string ArtFileName => GetType().Name;

    public override CardAssetProfile AssetProfile => new(
        PortraitPath: ModAssetPaths.CardArtOrPlaceholder(ArtFileName));

    protected ExtensionShaZhaoCardBase(
        int energyCost,
        CardType cardType,
        TargetType targetType,
        bool upgrades = false)
        : base(energyCost, cardType, CardRarity.Ancient, targetType, upgrades)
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
