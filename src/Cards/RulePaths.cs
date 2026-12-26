using GZR_KZB.Powers;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using STS2RitsuLib.Interop.AutoRegistration;

namespace GZR_KZB.Cards;

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class YiShuGu() : RulePathCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.AnyEnemy)
{
    public override int Rank => 7;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar(1), PowerVarWithTip<RuleSinglePower>(1)];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        if (play.Target is { IsAlive: true } enemy && !enemy.HasPower<RuleSinglePower>())
            await PowerCmd.Apply<RuleSinglePower>(context, enemy, 1, Owner.Creature, this);
        await CardPileCmd.Draw(context, DynamicVars.Cards.BaseValue, Owner);
        if (RefiningHand.MostExpensive(this, toRetain: false) is { } card && card.EnergyCost.GetResolved() > 1)
            card.EnergyCost.SetThisTurnOrUntilPlayed(1, reduceOnly: true);
    }

    protected override void OnUpgrade() => DynamicVars.Cards.UpgradeValueBy(1);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class JiaFaGu() : RulePathCard(0, CardType.Skill, CardRarity.Rare, TargetType.Self)
{
    public override int Rank => 8;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    public override bool CanBeGeneratedInCombat => false;
    protected override IEnumerable<DynamicVar> CanonicalVars => [PowerVarWithTip<RuleChainPower>(2)];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        var owner = Owner.Creature;
        await PowerCmd.Apply<RuleChainPower>(context, owner, DynamicVars[nameof(RuleChainPower)].BaseValue, owner, this);
        var attack = PileType.Discard.GetPile(Owner).Cards.LastOrDefault(c => c.Type == CardType.Attack);
        if (attack != null) await CardPileCmd.Add(attack, PileType.Hand);
        else await CardPileCmd.Draw(context, 1, Owner);
    }

    protected override void OnUpgrade() => DynamicVars[nameof(RuleChainPower)].UpgradeValueBy(1);
}
