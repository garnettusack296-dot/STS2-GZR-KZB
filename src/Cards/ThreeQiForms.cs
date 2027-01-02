using GZR_KZB.Core;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using STS2RitsuLib.Interop.AutoRegistration;

namespace GZR_KZB.Cards;

public abstract class ThreeQiForm(int kind) : ExtensionGuCardBase(0, CardType.Skill, CardRarity.Token, TargetType.AnyEnemy, false)
{
    public sealed override int Rank => 0;
    public sealed override IEnumerable<CardTag> Tags => [ExpansionDaoTags.QiDao];
    public sealed override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust, CardKeyword.Ethereal];
    public sealed override bool CanBeGeneratedInCombat => false;
    public sealed override bool CanBeGeneratedByModifiers => false;
    public sealed override bool IsAllowedInBlitz => false;
    protected sealed override bool IsPlayable => UnravelCast.Ready;
    protected sealed override IEnumerable<IHoverTip> AdditionalHoverTips => [.. base.AdditionalHoverTips, CanonTips.Tip("SAN_QI_FINISH")];
    protected sealed override void OnUpgrade() { }

    internal static async Task Deal<T>(CardPlay play) where T : ThreeQiForm
    {
        // A fatal hit may have removed the previous target. Only the caster and
        // battle need to survive in order to choose a fresh target for the next form.
        if (!MetalForge.Live(play) || play.Player.Creature.CombatState is not { } combat ||
            play.Card.CombatState != combat) return;
        await CardPileCmd.AddGeneratedCardToCombat(combat.CreateCard<T>(play.Player), PileType.Hand, play.Player);
    }

    protected sealed override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        if (!play.IsFirstInSeries || !MetalForge.CanStrike(play) || play.Target is not { IsHittable: true } target ||
            (!target.IsEnemy && target.Player == null)) return;
        await ThreeQiEffects.Strike(context, this, target, kind);
        if (kind == 0) await Deal<DiQiGuiLai>(play);
        else if (kind == 1) await Deal<RenQiGuiLai>(play);
    }
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class TianQiGuiLai() : ThreeQiForm(0) { }

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class DiQiGuiLai() : ThreeQiForm(1) { }

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class RenQiGuiLai() : ThreeQiForm(2) { }
