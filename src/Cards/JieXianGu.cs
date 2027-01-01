using GZR_KZB.Core;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using STS2RitsuLib.Interop.AutoRegistration;

namespace GZR_KZB.Cards;

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class JieXianGu() : RulePathCard(2, CardType.Skill, CardRarity.Rare, TargetType.Self)
{
    public override int Rank => 6;
    protected override bool IsPlayable => UnravelCast.Ready;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Retain, CardKeyword.Exhaust];
    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
        [.. base.AdditionalHoverTips, CanonTips.Tip("UNRAVEL")];
    protected override Task OnPlay(PlayerChoiceContext context, CardPlay play) => UnravelCast.Resolve(context, play);
    protected override void OnUpgrade() => EnergyCost.UpgradeBy(-1);
}
