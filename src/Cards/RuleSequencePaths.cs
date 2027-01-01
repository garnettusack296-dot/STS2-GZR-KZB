using System.Runtime.CompilerServices;
using GZR_KZB.Core;
using GZR_KZB.Powers;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using STS2RitsuLib.Interop.AutoRegistration;

namespace GZR_KZB.Cards;

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class GongBeiXianGu() : RulePathCard(0, CardType.Skill, CardRarity.Rare, TargetType.Self)
{
    public override int Rank => 7;
    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
        [.. base.AdditionalHoverTips, HoverTipFactory.FromPower<RuleAmplifyPower>()];
    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        await PowerCmd.Apply<RuleAmplifyPower>(context, Owner.Creature, 1, Owner.Creature, this);
        RulePricing.Refresh(Owner);
    }

    protected override CardLocation GetResultLocationForCardPlay()
    {
        var result = base.GetResultLocationForCardPlay();
        if (IsUpgraded && result.pileType == PileType.Discard) result.pileType = PileType.Hand;
        return result;
    }
    protected override void OnUpgrade() { }
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class FangBeiXianGu() : RulePathCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    public override int Rank => 7;
    protected override IEnumerable<DynamicVar> CanonicalVars => [PowerVarWithTip<BlockNextTurnPower>(20)];
    protected override Task OnPlay(PlayerChoiceContext context, CardPlay play) =>
        PowerCmd.Apply<BlockNextTurnPower>(context, Owner.Creature, DynamicVars[nameof(BlockNextTurnPower)].BaseValue, Owner.Creature, this);
    protected override void OnUpgrade() => DynamicVars[nameof(BlockNextTurnPower)].UpgradeValueBy(6);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class DouXianGu() : RulePathCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    public override int Rank => 7;
    private const int Limit = 10;
    // A fresh physical copy, an upgrade, a replay or the removal of a buff must not
    // reset the tally. The table dies with the combat and never touches the deck.
    private static readonly ConditionalWeakTable<ICombatState, Dictionary<Player, int>> Counts = new();
    internal int Left => IsMutable && CombatState is { } combat && Counts.TryGetValue(combat, out var uses)
        ? Limit - uses.GetValueOrDefault(Owner) : Limit;
    private sealed class LeftVar() : DynamicVar("Left", Limit)
    {
        public override string ToString() => (_owner is DouXianGu card ? card.Left : Limit).ToString();
    }
    protected override IEnumerable<DynamicVar> CanonicalVars => [new LeftVar()];
    protected override bool IsPlayable => Left > 0;
    protected override CardLocation GetResultLocationForCardPlay()
    {
        var result = base.GetResultLocationForCardPlay();
        if (result.pileType == PileType.Discard) result.pileType = PileType.Hand;
        return result;
    }
    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        if (CombatState is not { } combat || Left <= 0) return;
        var counts = Counts.GetOrCreateValue(combat);
        counts[Owner] = counts.GetValueOrDefault(Owner) + 1;
        var body = Owner.Creature;
        await PowerCmd.Apply<StrengthPower>(context, body, 1, body, this);
        if (body.IsAlive) await PowerCmd.Apply<DexterityPower>(context, body, -1, body, this);
    }
    protected override void OnUpgrade() => EnergyCost.UpgradeBy(-1);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class GuanXianGu() : RulePathCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    public override int Rank => 7;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
        [.. base.AdditionalHoverTips, HoverTipFactory.FromPower<RuleGatePower>()];
    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        var body = Owner.Creature;
        if (!body.HasPower<RuleGatePower>()) await PowerCmd.Apply<RuleGatePower>(context, body, 1, body, this);
        RulePricing.Refresh(Owner);
    }
    protected override void OnUpgrade() => EnergyCost.UpgradeBy(-1);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class LianXianGu() : RulePathCard(1, CardType.Power, CardRarity.Rare, TargetType.Self)
{
    public override int Rank => 7;
    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
        [.. base.AdditionalHoverTips, HoverTipFactory.FromPower<RuleLinkPower>()];
    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        var body = Owner.Creature;
        var link = body.GetPower<RuleLinkPower>() ?? await PowerCmd.Apply<RuleLinkPower>(context, body, 1, body, this);
        if (link != null && IsUpgraded) link.AllowRefund();
        RulePricing.Refresh(Owner);
    }
    protected override void OnUpgrade() { }
}
