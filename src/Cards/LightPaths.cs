using GZR_KZB.Powers;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Interop.AutoRegistration;

namespace GZR_KZB.Cards;

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class DaoGuangGu() : ExtensionGuCardBase(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy)
{
    public override int Rank => 3;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.GuangDao];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(6, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        var previous = CombatManager.Instance.History.CardPlaysStarted.TakeWhile(e => e.CardPlay != play)
            .LastOrDefault(e => e.Actor == Owner.Creature && e.HappenedThisTurn(CombatState) &&
                e.CardPlay.IsFirstInSeries && !e.CardPlay.IsAutoPlay && !e.CardPlay.Card.IsDupe && !e.CardPlay.Card.IsClone);
        var draw = !play.IsAutoPlay && play.IsFirstInSeries && !IsDupe && !IsClone &&
            previous?.CardPlay.Card.Type == CardType.Skill;
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, play).Targeting(play.Target!)
            .WithHitCount(2).WithHitFx("vfx/vfx_attack_slash").Execute(context);
        if (draw && WindFlow.Live(this)) await CardPileCmd.Draw(context, 1, Owner);
    }

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(2);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class FenGuang() : ExtensionGuCardBase(0, CardType.Skill, CardRarity.Common, TargetType.Self)
{
    public override int Rank => 0;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.GuangDao];
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar(1)];
    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        await PowerCmd.Apply<RefractionPower>(context, Owner.Creature, 1, Owner.Creature, this);
        await CardPileCmd.Draw(context, DynamicVars.Cards.BaseValue, Owner);
    }
    protected override void OnUpgrade() => DynamicVars.Cards.UpgradeValueBy(1);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class HuiGuang() : ExtensionGuCardBase(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    public override int Rank => 0;
    public override bool GainsBlock => true;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.GuangDao];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(8, ValueProp.Move)];
    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, play);
        await ShanYaoPower.Apply(context, Owner.Creature, 1, Owner.Creature, this);
        if (PileType.Hand.GetPile(Owner).Cards.Count >= CardPile.MaxCardsInHand) return;
        if (PileType.Discard.GetPile(Owner).Cards.LastOrDefault(c => c.Type == CardType.Attack) is { } attack)
            await CardPileCmd.Add(attack, PileType.Hand);
    }
    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(3);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class HongDun() : ExtensionGuCardBase(0, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    public override int Rank => 0;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.GuangDao];
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar(0)];
    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        await PowerCmd.Apply<RefractionPower>(context, Owner.Creature, 1, Owner.Creature, this);
        await PowerCmd.Apply<RainbowStepPower>(context, Owner.Creature, 1, Owner.Creature, this);
        if (DynamicVars.Cards.BaseValue > 0) await CardPileCmd.Draw(context, DynamicVars.Cards.BaseValue, Owner);
    }
    protected override void OnUpgrade() => DynamicVars.Cards.UpgradeValueBy(1);
}
