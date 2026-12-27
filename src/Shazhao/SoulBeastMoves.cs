using GZR_KZB.Cards;
using GZR_KZB.Powers;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Interop.AutoRegistration;

namespace GZR_KZB.Shazhao;

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class HunShouZhaoLai() : ExtensionShaZhaoCardBase(1, CardType.Skill, TargetType.Self, upgrades: true)
{
    public override IEnumerable<CardTag> Tags => [ExpansionDaoTags.HunDao];
    public override bool GainsBlock => true;
    protected override IEnumerable<IHoverTip> AdditionalHoverTips => base.AdditionalHoverTips.Append(CanonTips.Tip("BEASTS"));
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(5, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, play);
        await SoulBeastPower.Rally(context, this, 3);
    }

    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(3);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class HunShouZhanChang() : ExtensionShaZhaoCardBase(2, CardType.Power, TargetType.Self, upgrades: true)
{
    public override IEnumerable<CardTag> Tags => [ExpansionDaoTags.HunDao];
    protected override IEnumerable<IHoverTip> AdditionalHoverTips => base.AdditionalHoverTips.Append(CanonTips.Tip("BEASTS"));
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("Beasts", 3)];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        await SoulBeastPower.Rally(context, this, DynamicVars["Beasts"].IntValue);
        if (!Owner.Creature.HasPower<SoulHuntPower>())
            await PowerCmd.Apply<SoulHuntPower>(context, Owner.Creature, 1, Owner.Creature, this);
    }

    protected override void OnUpgrade() => DynamicVars["Beasts"].UpgradeValueBy(1);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class YanDi() : ExtensionShaZhaoCardBase(2, CardType.Power, TargetType.Self, upgrades: true)
{
    public override IEnumerable<CardTag> Tags => [ExpansionDaoTags.HunDao];
    public override bool GainsBlock => true;
    protected override IEnumerable<IHoverTip> AdditionalHoverTips => base.AdditionalHoverTips.Append(CanonTips.Tip("YAMA"));
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("Children", 2), new BlockVar(15, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, play);
        if (Owner.GetRelic<Parent.Relics.GuiBuJue>() is { IsMelted: false })
            await SoulPower.Gain(context, Owner.Creature, 2, this);
        await YamaPower.Summon(context, play, DynamicVars["Children"].IntValue);
    }

    protected override void OnUpgrade() => DynamicVars["Children"].UpgradeValueBy(1);
}
