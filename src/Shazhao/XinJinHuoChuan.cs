using GZR_KZB.Powers;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using STS2RitsuLib.Interop.AutoRegistration;

namespace GZR_KZB.Shazhao;

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class XinJinHuoChuan() : ExtensionShaZhaoCardBase(3, CardType.Power, TargetType.Self, upgrades: false)
{
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.YanDao];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        var body = Owner.Creature;
        if (!body.HasPower<XinJinHuoChuanPower>())
            await PowerCmd.Apply<XinJinHuoChuanPower>(context, body, 1, body, this);
    }

    protected override void OnUpgrade() { }
}
