using GZR_KZB.Powers;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models.Powers;
using STS2RitsuLib.Interop.AutoRegistration;

namespace GZR_KZB.Cards;

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class QiangGu() : RulePathCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    public override int Rank => 5;
    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
        [.. base.AdditionalHoverTips, HoverTipFactory.FromPower<RuleStrongPower>()];
    protected override Task OnPlay(PlayerChoiceContext context, CardPlay play) => RuleStrongPower.Grant(context, this);
    protected override void OnUpgrade() => EnergyCost.UpgradeBy(-1);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class RuoGu() : RulePathCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.AllEnemies)
{
    public override int Rank => 5;
    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
        [.. base.AdditionalHoverTips, HoverTipFactory.FromPower<RuleWeakPower>()];
    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        foreach (var foe in CombatState!.HittableEnemies.ToArray())
            if (foe.IsAlive && !foe.HasPower<RuleWeakPower>())
                await PowerCmd.Apply<RuleWeakPower>(context, foe, 1, Owner.Creature, this);
    }
    protected override void OnUpgrade() => EnergyCost.UpgradeBy(-1);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class QiangRuoHuanWei() : RulePathCard(2, CardType.Skill, CardRarity.Rare, TargetType.AnyEnemy)
{
    public override int Rank => 7;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
        [.. base.AdditionalHoverTips, HoverTipFactory.FromPower<StrengthPower>()];
    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        if (play.Target is not { IsAlive: true, IsEnemy: true } foe) return;
        var me = play.Player.Creature;
        int mine = me.GetPowerAmount<StrengthPower>(), theirs = foe.GetPowerAmount<StrengthPower>();
        if (mine == theirs) return;
        var (giver, receiver) = mine > theirs ? (me, foe) : (foe, me);
        int before = Math.Max(mine, theirs);
        decimal gap = (decimal)before - Math.Min(mine, theirs);
        // Deduct first, even below zero. Only transfer what got past Artifact and prevention.
        await PowerCmd.Apply<StrengthPower>(context, giver, -gap, me, this);
        var moved = Math.Clamp((decimal)before - giver.GetPowerAmount<StrengthPower>(), 0m, gap);
        if (moved > 0 && receiver.IsAlive && giver.IsAlive)
            await PowerCmd.Apply<StrengthPower>(context, receiver, moved, me, this);
    }
    protected override void OnUpgrade() => EnergyCost.UpgradeBy(-1);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class QiangXianGu() : RulePathCard(3, CardType.Power, CardRarity.Rare, TargetType.Self)
{
    public override int Rank => 8;
    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
        [.. base.AdditionalHoverTips, HoverTipFactory.FromPower<RuleMightPower>()];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        var me = play.Player.Creature;
        if (!me.HasPower<RuleMightPower>()) await PowerCmd.Apply<RuleMightPower>(context, me, 1, me, this);
    }

    protected override void OnUpgrade() => EnergyCost.UpgradeBy(-1);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class RuoXianGu() : RulePathCard(3, CardType.Skill, CardRarity.Rare, TargetType.AllEnemies)
{
    public override int Rank => 8;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
        [.. base.AdditionalHoverTips, HoverTipFactory.FromPower<RuleDiminishPower>()];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        // A combat-wide rule, not a one-time debuff on the monsters present now.
        var me = play.Player.Creature;
        if (!me.HasPower<RuleDiminishPower>()) await PowerCmd.Apply<RuleDiminishPower>(context, me, 1, me, this);
    }

    protected override void OnUpgrade() => EnergyCost.UpgradeBy(-1);
}
