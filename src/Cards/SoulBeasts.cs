using GZR_KZB.Powers;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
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
        if (present + amount < SoulBeastPower.Limit && await SoulPower.Burn(context, play, 2)) amount++;
        await SoulBeastPower.Rally(context, this, amount);
    }

    protected override void OnUpgrade() => DynamicVars["Beasts"].UpgradeValueBy(1);
}

// A one-turn invitation, not an order. Copying it never copies the robe's permission.
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class YanDiHaoLing() : ExtensionGuCardBase(0, CardType.Skill, CardRarity.Token, TargetType.Self, upgrades: false)
{
    public override int Rank => 0;
    public override IEnumerable<CardTag> Tags => [ExpansionDaoTags.HunDao];
    public override bool CanBeGeneratedInCombat => false;
    public override bool CanBeGeneratedByModifiers => false;
    public override bool IsAllowedInBlitz => false;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [];
    protected override IEnumerable<DynamicVar> CanonicalVars => [];
    protected override IEnumerable<IHoverTip> AdditionalHoverTips => base.AdditionalHoverTips.Append(CanonTips.Tip("YAMA"));

    protected override bool IsPlayable => IsInCombat && Pile?.Type == PileType.Hand &&
        Owner.Creature.GetPower<YamaPower>()?.CanCommand(this) == true;
    public override bool ShouldPlay(CardModel card, AutoPlayType autoPlayType) =>
        card != this || autoPlayType == AutoPlayType.None;
    protected override Task OnPlay(PlayerChoiceContext context, CardPlay play) =>
        Owner.Creature.GetPower<YamaPower>()?.Command(context, play) ?? Task.CompletedTask;
    protected override void OnUpgrade() { }

    protected override CardLocation GetResultLocationForCardPlay() =>
        new(Owner, PileType.None, CardPilePosition.Bottom);

    // Also cover forced discards and blocked auto-plays. Do not let a temporary
    // invitation come back through a shuffle, or leave copies when the robe ends.
    public override Task AfterCardChangedPilesLate(CardModel card, PileType oldPileType, AbstractModel? clonedBy) =>
        card == this && Pile?.Type is PileType.Discard or PileType.Draw
            ? CardPileCmd.RemoveFromCombat(this) : Task.CompletedTask;

    public override Task BeforeSideTurnEnd(PlayerChoiceContext context, CombatSide side, IEnumerable<Creature> participants) =>
        side == CombatSide.Player && IsInCombat && participants.Contains(Owner.Creature)
            ? CardPileCmd.RemoveFromCombat(this) : Task.CompletedTask;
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
    protected override IEnumerable<DynamicVar> CanonicalVars => base.CanonicalVars.Append(new DynamicVar("Strike", YamaPower.Strike));
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class YanLuoGuiPao : SoulOrder
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [..base.CanonicalVars, new DynamicVar("Wounded", 0), new DynamicVar("RepairBlock", YamaPower.RepairBlock)];
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class YanLuoHunBao : SoulOrder
{
    protected override IEnumerable<DynamicVar> CanonicalVars => base.CanonicalVars.Append(new DynamicVar("Blast", YamaPower.Blast));
}
