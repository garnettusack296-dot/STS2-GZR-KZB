using GZR_KZB.Powers;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using STS2RitsuLib.Interop.AutoRegistration;

namespace GZR_KZB.Shazhao;

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class YiRuoShengQiang() : ExtensionShaZhaoCardBase(2, CardType.Power, TargetType.Self, upgrades: false)
{
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.LuDao];
    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
        [.. base.AdditionalHoverTips, HoverTipFactory.FromPower<UnderdogPower>()];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        var me = Owner.Creature;
        if (!me.HasPower<UnderdogPower>()) await PowerCmd.Apply<UnderdogPower>(context, me, 1, me, this);
    }

    protected override void OnUpgrade() { }
}
