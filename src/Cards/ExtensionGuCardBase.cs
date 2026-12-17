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

    protected override IEnumerable<IHoverTip> AdditionalHoverTips
    {
        get
        {
            if (this is ChiKu or ChiKui or ChiJi or JiuChong or SiWeiJiuChong or JiuYanJiuChong or ChaGu or FanDaiCaoGu)
                yield return CanonTips.Tip("NOURISH");
            if (this is CaoRenGu or JiaoLeiTuDouGu or DouShuaiHua or CaoMuJieBingGu or QingTengGu)
                yield return HoverTipFactory.FromPower<Powers.HuiChunPower>();
            if (this is FengDun or DaDaoGuiShou or WuXiangShou or ShenBuZhi or GuiBuJue or JianMianBuXiangShi or ChiKu or ChiKui or ChiJi)
                yield return CanonTips.Tip("TECHNIQUE");
            // Some sources establish the name or mortal/immortal status only.
            var original = this is KillingGu or NianShouLinGu or NianShouTongGu;
            var adapted = original || this is LiangFengGu or FengLiGu or FengHuaGu or DaoQuXianGu
                or QingTengGu or SanBuFangCaoGu or MuBenGu or ChaGu or JiuNangHuaGu or JinXiuShiHeGu or FanDaiCaoGu
                or JinZhongZhaoGu or YuGuGu or DuanYunGu or HengGu or XiaoGu
                or JiaoZhuaGu or JiaoJingGu or JiaoJiaoGu or GuiXiGu or LingJiaGu
                or KeGu or YueGu or HuiSuGu or ShanRuGu or JiangRuGu or SanGengGu
                or LiLiZaiMu or ZhouMaoXianGu;
            var tips = base.AdditionalHoverTips;
            foreach (var tip in adapted ? CanonTips.AdaptedRank(tips, Rank, original) : tips) yield return tip;
        }
    }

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
        // Theft's live description reads Owner.Player. A card preview has no power owner.
        var theft = power is TouDaoDaoHenPower;
        var description = theft ? new LocString("powers", power.Id.Entry + ".description") : power.Description;
        if (theft) description.Add("Remaining", "[blue]X[/blue]");
        description.Add("Amount", "[blue]X[/blue]");
        description.Add("singleStarIcon", "[img]res://images/packed/sprite_fonts/star_icon.png[/img]");
        description.Add("energyPrefix", EnergyIconHelper.GetPrefix(power));
        return new HoverTip(power, description.GetFormattedText(), isSmart: false);
    }
}
