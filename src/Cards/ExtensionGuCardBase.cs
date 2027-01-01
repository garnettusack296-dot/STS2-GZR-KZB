using GZR_KZB.Assets;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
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

    // Intrinsic roots work even when discarded without ever being played.
    public override Task BeforeCardPlayed(CardPlay play)
    {
        if (WoodGrowth.Natural(this)) WoodGrowth.Grow(this, play);
        return Task.CompletedTask;
    }

    public override decimal ModifyDamageAdditive(Creature? target, decimal amount, ValueProp props,
        Creature? dealer, CardModel? cardSource, CardPlay? cardPlay) =>
        cardSource == this && WoodGrowth.Natural(this) && props.IsPoweredAttack() ? WoodGrowth.Bonus(this) : 0;

    public override decimal ModifyBlockAdditive(Creature target, decimal block, ValueProp props,
        CardModel? cardSource, CardPlay? cardPlay) =>
        cardSource == this && WoodGrowth.Natural(this) && props.IsPoweredCardOrMonsterMoveBlock() ? WoodGrowth.Bonus(this) : 0;

    protected override IEnumerable<IHoverTip> AdditionalHoverTips
    {
        get
        {
            if (this is RefiningCard or BranchGu) yield return CanonTips.Tip("HEAT");
            if (this is HumanCard or StartHatch or StartHone or StartCocoon or StartRelic or CaiJianGu)
                yield return CanonTips.Human(this);
            if (this is ShuShengGu) yield return CanonTips.Tip("SCHOLAR");
            if (this is StartPrism or FenGuang or HongDun or BaoYueGuangWangGu) yield return CanonTips.Tip("REFRACT");
            if (this is StartBeam or HuiGuang) yield return HoverTipFactory.FromPower<ShanYaoPower>();
            if (WoodGrowth.Natural(this) || this is MuBenGu or DiZangHuaGu or CaoMuJieBingGu or MuMeiGu)
                yield return CanonTips.Tip("ROOT");
            if (this is OpeningRoll or LuckRollCard or ZhaoZaiGu or MingYunGu or ZhuanFuGu or
                NaYun or SanYun or XiaoZai or PoYun or ZouYunGu or ShiYunGu)
                yield return CanonTips.Tip("LUCK");
            if (this is OpeningRoll or LuckRollCard and not ElementLuckCard or MingYunGu)
                yield return CanonTips.Tip("SPARE_LUCK");
            if (this is StartLining or TieShouGu or TongPiGu or YanChiGu or JinGangGu or JinLvYiGu or JinZhongZhaoGu or ArmorBladeToken)
                yield return CanonTips.Tip("ARMOR_FORGE");
            if (this is ShaKengGu or PanShiGu or LingTuGu or StartPit) yield return CanonTips.Tip("EARTH_GUARD");
            if (this is BoneGu or SongGuGu or StartRibs or StartBamboo or StartSpike or StartToss or BoneVolley)
                yield return CanonTips.Tip("BONE_SHELL");
            if (this is LongJuanGu or FengHuaGu or FengLiGu or ShanFengGu or FengDun or StartTailwind)
                yield return CanonTips.Tip("WIND");
            if (this is LongJuanGu or FengHuaGu or FengDun or StartTailwind) yield return CanonTips.Tip("CYCLE");
            if (this is DaDaoXianGu or WuXiangShou or ShenBuZhi or GuiBuJue or JianMianBuXiangShi or ZeiChao)
                yield return CanonTips.Tip("SNATCH");
            if (Tags.Contains(GuZhenRenTags.TouDao)) yield return CanonTips.Tip("SPOILS");
            if (this is RefinedGu) yield return CanonTips.Tip("REFINED");
            if (this is SoulCard or SoulOrder or YanDiHaoLing || this is RefinedGu && Tags.Contains(ExpansionDaoTags.HunDao))
                yield return CanonTips.Soul(this);
#if !MY_GUZHENREN
            if (this is LangHunGu) yield return CanonTips.Tip("BIND");
            if (this is LangHunGu or LangHaoGu or LangYanGu or LangGuGu) yield return CanonTips.Tip("PACK");
#endif
            if (this is ChiKu or ChiKui or ChiJi or JiuChong or SiWeiJiuChong or ChaGu or FanDaiCaoGu)
                yield return CanonTips.Tip("NOURISH");
            if (this is PinChang or JinXiuShiHeGu) yield return CanonTips.Tip("TASTE");
            if (this is JiuYanJiuChong) yield return HoverTipFactory.FromPower<VigorPower>();
            if (this is CaoRenGu or JiaoLeiTuDouGu or DouShuaiHua or CaoMuJieBingGu or QingTengGu)
                yield return HoverTipFactory.FromPower<Powers.HuiChunPower>();
            if (this is LianYunGu or DuanYunGu) yield return HoverTipFactory.FromPower<Powers.LinkedLuckPower>();
            if (this is FengDun or FenGuang or HuiGuang or HongDun or QingShang or DaDaoGuiShou or WuXiangShou or ShenBuZhi or GuiBuJue or JianMianBuXiangShi or ChiKu or ChiKui or ChiJi ||
                this is FeiQian or BiHuo or NaYun or SanYun or XiaoZai or PoYun or ShanBengDiLie
                or QiWallFragment or QiShearFragment or TuQiRuLanFragment or QiQunYunBaoFragment or LongQiFragment || this is RefiningCard && Rank == 0)
                yield return CanonTips.Tip("TECHNIQUE");
            // Some sources establish the name or mortal/immortal status only.
            var original = this is QiangRuoHuanWei or WillGu or SuoHouGu or CangFengGu or NianShouLinGu or NianShouTongGu or BranchGu
                or CuiHuoGu or WenLuGu or NingCuiGu or RongCaiGu or LengCuiGu or DingHuoGu or FengXiangGu or JingLianGu;
            var adapted = original || this is QiangGu or RuoGu or QiangXianGu or RuoXianGu
                or QiJiaGu or BaoQiGu or YingQiGu or ZhaoQiGu or YangMeiTuQiGu
                or ShangQiXianGu or XiaQiXianGu
                or GongBeiXianGu or FangBeiXianGu or DouXianGu or GuanXianGu or LianXianGu
                or ElementLuckCard or ZouYunGu or ShiYunGu or LiangFengGu or FengLiGu or FengHuaGu or DaoQuXianGu
                or FanRanGu or JianJiaoXianGu or BuGuaGuiXianGu or BaiBaShiNuXianGu
                or QingTengGu or SanBuFangCaoGu or MuBenGu or ChaGu or HunXiaoGu
                or LingChiGu or SheHunGu or LongHunGu
#if !MY_GUZHENREN
                or LangGuGu
#endif
                or YuGuGu or DuanYunGu or HengGu or LingJiaGu or KeGu or YueGu or LiLiZaiMu;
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

    // Match the real loss, including partial blocks; a failed theft cannot create Block.
    protected Task<int> StealBlock(PlayerChoiceContext context, CardPlay play) =>
        Theft.TakeBlock(context, play, DynamicVars["Steal"].IntValue);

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
