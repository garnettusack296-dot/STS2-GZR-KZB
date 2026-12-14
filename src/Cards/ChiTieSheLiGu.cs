using GuZhenRen.CardPools;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using STS2RitsuLib.Interop.AutoRegistration;

namespace GZR_KZB.Cards;

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class ChiTieSheLiGu() : WormPathCard(0, CardType.Skill, CardRarity.Common, TargetType.Self)
{
    public override int Rank => 2;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new PowerVar<VigorPower>(3)];
    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        await UpgradeOne(context);
        await PowerCmd.Apply<VigorPower>(context, Owner.Creature, DynamicVars["VigorPower"].BaseValue, Owner.Creature, this);
    }
    protected override void OnUpgrade() => DynamicVars["VigorPower"].UpgradeValueBy(3);
}
