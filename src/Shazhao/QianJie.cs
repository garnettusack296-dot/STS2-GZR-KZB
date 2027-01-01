using GZR_KZB.Cards;
using GZR_KZB.Core;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using STS2RitsuLib.Interop.AutoRegistration;

namespace GZR_KZB.Shazhao;

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class QianJie() : ExtensionShaZhaoCardBase(3, CardType.Skill, TargetType.Self, upgrades: false)
{
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.LuDao];
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Retain];
    public override bool GainsBlock => true;
    protected override bool IsPlayable => UnravelCast.Ready;
    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
        [.. base.AdditionalHoverTips, CanonTips.Tip("UNRAVEL_FIELD"), CanonTips.Tip("UNRAVEL_CARDS")];
    protected override Task OnPlay(PlayerChoiceContext context, CardPlay play) => UnravelCast.Resolve(context, play);
    protected override void OnUpgrade() { }
}
