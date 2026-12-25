using GZR_KZB.Powers;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using STS2RitsuLib.Interop.AutoRegistration;

namespace GZR_KZB.Cards;

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class HunShouLingGu() : SoulCard(1, CardType.Skill, CardRarity.Rare, TargetType.Self)
{
    public override int Rank => 8;
    protected override IEnumerable<IHoverTip> AdditionalHoverTips => base.AdditionalHoverTips.Append(CanonTips.Tip("BEASTS"));
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("Beasts", 2)];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        var amount = DynamicVars["Beasts"].IntValue;
        var present = Owner.Creature.GetPower<SoulBeastPower>()?.Amount ?? 0;
        // The basic order works on an empty reserve. Never pay for a beast that won't fit.
        if (present + amount < SoulBeastPower.Limit && await SoulPower.Spend(context, this, 2)) amount++;
        await SoulBeastPower.Rally(context, this, amount);
    }

    protected override void OnUpgrade() => DynamicVars["Beasts"].UpgradeValueBy(1);
}

// Choices, not free plays. Only the issuing YamaPower resolves them; even an
// externally generated copy cannot issue orders, be upgraded or loop on play.
public abstract class SoulOrder() : ExtensionGuCardBase(0, CardType.Skill, CardRarity.Token, TargetType.Self, upgrades: false)
{
    public override int Rank => 0;
    public override IEnumerable<CardTag> Tags => [ExpansionDaoTags.HunDao];
    public override bool CanBeGeneratedInCombat => false;
    public override bool CanBeGeneratedByModifiers => false;
    public override bool IsAllowedInBlitz => false;
    protected override bool IsPlayable => false;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("Guard", 0)];
    protected override IEnumerable<IHoverTip> AdditionalHoverTips => base.AdditionalHoverTips.Append(CanonTips.Tip("YAMA"));
    protected override void OnUpgrade() { }
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class YanLuoChuZheng : SoulOrder
{
    protected override IEnumerable<DynamicVar> CanonicalVars => base.CanonicalVars.Append(new DynamicVar("Strike", 5));
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class YanLuoGuiPao : SoulOrder
{
    protected override IEnumerable<DynamicVar> CanonicalVars => base.CanonicalVars.Append(new DynamicVar("Wounded", 0));
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class YanLuoHunBao : SoulOrder
{
    protected override IEnumerable<DynamicVar> CanonicalVars => base.CanonicalVars.Append(new DynamicVar("Blast", 14));
}
