using GZR_KZB.Assets;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Content;

namespace GZR_KZB.Cards;

// Real grid previews, never Gu: no rank, path, discovery, duplication or combat use.
public abstract class PilgrimageChoice() : ModCardTemplate(0, CardType.Skill, CardRarity.Token,
    TargetType.Self, showInCardLibrary: false)
{
    public sealed override int MaxUpgradeLevel => 0;
    public sealed override bool CanBeGeneratedInCombat => false;
    public sealed override bool CanBeGeneratedByModifiers => false;
    public sealed override bool IsAllowedInBlitz => false;
    protected sealed override bool IsPlayable => false;
    public sealed override CardAssetProfile AssetProfile => new(
        PortraitPath: ModAssetPaths.CardArtOrPlaceholder(GetType().Name));
    protected sealed override Task OnPlay(PlayerChoiceContext context, CardPlay play) => Task.CompletedTask;
    protected sealed override void OnUpgrade() { }
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class InquiryStudy : PilgrimageChoice { }

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class InquiryBranch : PilgrimageChoice { }

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class InquiryFormula : PilgrimageChoice { }

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class FurnaceTrial : PilgrimageChoice { }
