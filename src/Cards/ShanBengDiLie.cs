using GZR_KZB.Powers;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using STS2RitsuLib.Interop.AutoRegistration;

namespace GZR_KZB.Cards;

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class ShanBengDiLie() : ExtensionGuCardBase(2, CardType.Power, CardRarity.Rare, TargetType.Self)
{
    public override int Rank => 0;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.TuDao];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play) =>
        await PowerCmd.Apply<ShanBengDiLiePower>(context, Owner.Creature, 1, Owner.Creature, this);

    protected override void OnUpgrade() => EnergyCost.UpgradeBy(-1);
}
