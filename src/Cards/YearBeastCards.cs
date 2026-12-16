using GuZhenRen.CardPools;
using GuZhenRen.Tags;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Interop.AutoRegistration;

namespace GZR_KZB.Cards;

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class NianShouLinGu : ExtensionGuCardBase
{
    public NianShouLinGu() : base(1, CardType.Skill, CardRarity.Common, TargetType.Self) { }
    public override int Rank => 4;
    public override bool GainsBlock => true;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.BianHuaDao, GuZhenRenTags.ZhouDao];
    protected override IEnumerable<IHoverTip> AdditionalHoverTips => [.. base.AdditionalHoverTips, HoverTipFactory.FromCard<SuiYingToken>()];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(7m, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block.BaseValue, DynamicVars.Block.Props, cardPlay);
        await CardPileCmd.AddGeneratedCardToCombat(CombatState!.CreateCard<SuiYingToken>(Owner), PileType.Hand, Owner);
    }

    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(3m);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class NianShouTongGu : ExtensionGuCardBase
{
    public NianShouTongGu() : base(1, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy) { }
    public override int Rank => 5;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.ZhouDao, GuZhenRenTags.BianHuaDao];
    protected override IEnumerable<IHoverTip> AdditionalHoverTips => [.. base.AdditionalHoverTips, HoverTipFactory.FromCard<SuiYingToken>()];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(10m, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        // Snapshot before hit triggers can change the hand. The shadow remains playable.
        var hasShadow = PileType.Hand.GetPile(Owner).Cards.Any(c => c is SuiYingToken);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, cardPlay)
            .Targeting(cardPlay.Target).WithHitFx("vfx/vfx_attack_slash").Execute(choiceContext);
        await CardPileCmd.Draw(choiceContext, hasShadow ? 2m : 1m, Owner);
    }

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(4m);
}
