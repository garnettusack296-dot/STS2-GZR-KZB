using GZR_KZB.Powers;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using STS2RitsuLib.Interop.AutoRegistration;

namespace GZR_KZB.Shazhao;

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class BaiHongLueYing() : ExtensionShaZhaoCardBase(1, CardType.Power, TargetType.Self, true)
{
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.GuangDao];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        var body = Owner.Creature;
        if (!body.HasPower<RainbowReturnPower>())
            await PowerCmd.Apply<RainbowReturnPower>(context, body, 1, body, this);
    }

    protected override void OnUpgrade() => EnergyCost.UpgradeBy(-1);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class WanXiangLiuGuang() : ExtensionShaZhaoCardBase(2, CardType.Power, TargetType.Self, true)
{
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.GuangDao];
    protected override IEnumerable<DynamicVar> CanonicalVars => [PowerVarWithTip<Parent.Powers.ShanYaoPower>(1)];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        var body = Owner.Creature;
        // Every play grants real Shining (including its history); only the passive is unique.
        await Parent.Powers.ShanYaoPower.Apply(context, body, DynamicVars[nameof(Parent.Powers.ShanYaoPower)].BaseValue, body, this);
        if (body.IsAlive && !body.HasPower<PrismaticPower>())
            await PowerCmd.Apply<PrismaticPower>(context, body, 1, body, this);
    }

    protected override void OnUpgrade() => EnergyCost.UpgradeBy(-1);
}
