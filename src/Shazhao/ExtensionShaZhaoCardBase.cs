using GZR_KZB.Assets;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Commands.Builders;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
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
    internal bool IsSoulTrial { get; set; }

    protected override IEnumerable<IHoverTip> AdditionalHoverTips => this switch
    {
        GangRouFengKui => base.AdditionalHoverTips.Append(Cards.CanonTips.Tip("WIND")),
        TianJiangSanShan => base.AdditionalHoverTips.Append(Cards.CanonTips.Tip("EARTH_GUARD")),
        HuiXuanLongYa => base.AdditionalHoverTips.Append(Cards.CanonTips.Tip("BONE_SHELL")),
        XueYunJinDao => base.AdditionalHoverTips.Append(Cards.CanonTips.Tip("LUCK")),
        _ when IsSoulTrial => base.AdditionalHoverTips.Append(Cards.CanonTips.Tip("TRIAL")).Append(Cards.CanonTips.Soul(this)),
        _ when Tags.Contains(Cards.ExpansionDaoTags.HunDao) => base.AdditionalHoverTips.Append(Cards.CanonTips.Soul(this)),
        _ when Tags.Contains(Cards.ExpansionDaoTags.RenDao) => base.AdditionalHoverTips.Append(Cards.CanonTips.Human(this)),
        _ when Tags.FirstOrDefault() == Cards.ExpansionDaoTags.LianDao => base.AdditionalHoverTips.Append(Cards.CanonTips.Tip("HEAT")),
        _ => base.AdditionalHoverTips
    };

    // AttackCommand does not inherit DamageVar's flags. Keep normal attack hooks and
    // animation; Unpowered suppresses Strength, it does not bypass block.
    private static readonly Action<AttackCommand, ValueProp>? SetDamageProps = typeof(AttackCommand)
        .GetProperty(nameof(AttackCommand.DamageProps))?.SetMethod?.CreateDelegate<Action<AttackCommand, ValueProp>>();

    protected Task PiercingHit(PlayerChoiceContext context, CardPlay play, decimal damage) =>
        PiercingHit(this, context, play, damage);

    internal static Task PiercingHit(CardModel source, PlayerChoiceContext context, CardPlay play, decimal damage)
    {
        ArgumentNullException.ThrowIfNull(play.Target);
        if (SetDamageProps == null)
            return CreatureCmd.Damage(context, play.Target, damage, ValueProp.Move | ValueProp.Unblockable, source, play);

        var attack = DamageCmd.Attack(damage).FromCard(source, play).Targeting(play.Target).WithHitFx(VfxCmd.slashPath);
        SetDamageProps(attack, attack.DamageProps | ValueProp.Unblockable);
        return attack.Execute(context);
    }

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
