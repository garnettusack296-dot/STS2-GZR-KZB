using GuZhenRen.CardPools;
using GuZhenRen.Cards;
using GuZhenRen.Tags;
using GZR_KZB.Assets;
using GZR_KZB.Powers;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Content;

namespace GZR_KZB.Cards;

/// <summary>
/// 宙道本命蛊：光阴蛊（1~9转随空窍自动成长）。
/// 打出时和每回合开始时获得瞬息。尚未拿到延迟牌时，瞬息也能护身。
/// </summary>
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class GuangYinGu : AbstractBenMingGuCard
{
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.ZhouDao];

    public override CardAssetProfile AssetProfile => new(
        PortraitPath: ModAssetPaths.CardArtOrPlaceholder(nameof(GuangYinGu)));

    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
    [
        .. CanonTips.Vital(base.AdditionalHoverTips, Rank),
        HoverTipFactory.FromCard<ShunXiToken>()
    ];

    public override IEnumerable<CardKeyword> CanonicalKeywords
    {
        get
        {
            if (Rank >= 8)
            {
                yield return CardKeyword.Innate;
            }
        }
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar("ShunXiCount", GuangYinBenMingPower.InstantCount(1)),
        new DynamicVar("TriggerDamage", GuangYinBenMingPower.TriggerDamage(1)),
        new DynamicVar("HasDraw", 0m),
        new DynamicVar("HasBoost", 0m)
    ];

    public GuangYinGu()
        : base(1, CardType.Power, CardRarity.Token, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var rank = Math.Clamp(Rank, 1, 9);
        var power = await PowerCmd.Apply<GuangYinBenMingPower>(choiceContext, Owner.Creature, rank, Owner.Creature, this);
        if (power != null) await power.GrantInstants(CombatState!, rank);
    }

    protected override void OnUpgrade()
    {
        var rank = Math.Clamp(Rank, 1, 9);
        var shunXi = GuangYinBenMingPower.InstantCount(rank);
        var dmg = GuangYinBenMingPower.TriggerDamage(rank);
        var hasDraw = rank >= 4 ? 1m : 0m;
        var hasBoost = rank >= 7 ? 1m : 0m;

        DynamicVars["ShunXiCount"].UpgradeValueBy(shunXi - DynamicVars["ShunXiCount"].BaseValue);
        DynamicVars["TriggerDamage"].UpgradeValueBy(dmg - DynamicVars["TriggerDamage"].BaseValue);
        DynamicVars["HasDraw"].UpgradeValueBy(hasDraw - DynamicVars["HasDraw"].BaseValue);
        DynamicVars["HasBoost"].UpgradeValueBy(hasBoost - DynamicVars["HasBoost"].BaseValue);

        if (rank >= 8)
        {
            AddKeyword(CardKeyword.Innate);
        }
        else
        {
            RemoveKeyword(CardKeyword.Innate);
        }
    }
}
