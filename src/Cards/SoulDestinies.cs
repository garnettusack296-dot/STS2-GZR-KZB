using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using STS2RitsuLib.Interop.AutoRegistration;

namespace GZR_KZB.Cards;

// Choice previews only. The ledger resolves the selection and stores it for this run.
public abstract class SoulDestiny() : ExtensionGuCardBase(0, CardType.Skill, CardRarity.Token, TargetType.Self, false)
{
    public sealed override bool CanBeGeneratedInCombat => false;
    public sealed override bool CanBeGeneratedByModifiers => false;
    public sealed override IEnumerable<CardKeyword> CanonicalKeywords => [];
    protected sealed override bool IsPlayable => false;
    public sealed override bool IsAllowedInBlitz => false;
    public sealed override IEnumerable<CardTag> Tags => [ExpansionDaoTags.HunDao];
    protected sealed override Task OnPlay(PlayerChoiceContext context, CardPlay play) => Task.CompletedTask;
    protected sealed override void OnUpgrade() { }
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class RenHunGuShou : SoulDestiny
{
    public override int Rank => 0;
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class HuangHunTuPo : SoulDestiny
{
    public override int Rank => 0;
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class BoQingFenHun : SoulDestiny
{
    public override int Rank => 0;
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class ZiShanFenHun : SoulDestiny
{
    public override int Rank => 0;
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class QinBaiShengFenHun : SoulDestiny
{
    public override int Rank => 0;
}
