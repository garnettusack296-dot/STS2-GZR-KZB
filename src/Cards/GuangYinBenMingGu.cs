using GuZhenRen.CardPools;
using GuZhenRen.Cards;
using GuZhenRen.Tags;
using GZR_KZB.Assets;
using GZR_KZB.Powers;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Content;

namespace GZR_KZB.Cards;

/// <summary>
/// 宙道本命蛊：光阴蛊（1~9转随空窍自动成长）。
/// </summary>
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class GuangYinGu : AbstractBenMingGuCard
{
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.ZhouDao];

    public override CardAssetProfile AssetProfile => new(
        PortraitPath: ModAssetPaths.CardArtOrPlaceholder(nameof(GuangYinGu)));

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
        new DynamicVar("BlockPerTrigger", 2m)
    ];

    public GuangYinGu()
        : base(1, CardType.Power, CardRarity.Basic, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var rank = Math.Clamp(Rank, 1, 9);
        await PowerCmd.Apply<GuangYinBenMingPower>(choiceContext, Owner.Creature, rank, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        var targetBlock = Math.Clamp(Rank, 1, 9) + 1m;
        DynamicVars["BlockPerTrigger"].UpgradeValueBy(targetBlock - DynamicVars["BlockPerTrigger"].BaseValue);
        if (Rank >= 8)
        {
            AddKeyword(CardKeyword.Innate);
        }
        else
        {
            RemoveKeyword(CardKeyword.Innate);
        }
    }
}
