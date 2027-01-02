using GZR_KZB.Cards;
using GZR_KZB.Core;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using STS2RitsuLib.Interop.AutoRegistration;

namespace GZR_KZB.Shazhao;

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class SanQiGuiLai() : ExtensionShaZhaoCardBase(3, CardType.Skill, TargetType.AnyEnemy)
{
    public override int Rank => 8;
    public override IEnumerable<CardTag> Tags => [ExpansionDaoTags.QiDao];
    public override bool IsAllowedInBlitz => false;
    protected override bool IsPlayable => UnravelCast.Ready && IsInCombat && !ThreeQiEffects.IsSealed(Owner);
    public override bool ShouldPlay(CardModel card, AutoPlayType autoPlayType) => card != this || IsPlayable;

    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
        [.. base.AdditionalHoverTips, CanonTips.Tip(IsMutable && IsInCombat && ThreeQiEffects.IsSealed(Owner)
            ? "SAN_QI_SEALED" : "SAN_QI_FORMS"), CanonTips.Tip("SAN_QI_FINISH"), CanonTips.Tip("SAN_QI_DUKE")];

    // The engine decides the destination before OnPlay. A paid self-cast is scoped
    // to this exact play, so neither a cancelled drag nor retrieval changes the card.
    protected override CardLocation GetResultLocationForCardPlay()
    {
        var result = base.GetResultLocationForCardPlay();
        if (result.pileType == PileType.Discard && UnravelCast.Healing(this)) result.pileType = PileType.Exhaust;
        return result;
    }

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        if (!play.IsFirstInSeries || !IsPlayable || !MetalForge.CanStrike(play)) return;
        if (play.Target == Owner.Creature)
        {
            if (!play.IsAutoPlay && UnravelCast.Healing(this))
                await CreatureCmd.Heal(Owner.Creature, Owner.Creature.MaxHp);
            return;
        }
        if (play.Target is not { IsEnemy: true, IsHittable: true } target) return;
        if (target.Block > 0) await ThreeQiEffects.Backlash(context, this);
        else await ThreeQiForm.Deal<TianQiGuiLai>(play);
    }

    protected override void OnUpgrade() { }
}
