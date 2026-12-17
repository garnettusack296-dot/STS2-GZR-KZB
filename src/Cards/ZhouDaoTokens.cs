using GZR_KZB.Powers;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Interop.AutoRegistration;

namespace GZR_KZB.Cards;

/// <summary>
/// 岁影（年蛊衍生 0 费攻击牌，消耗）。
/// </summary>
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class SuiYingToken : ExtensionGuCardBase
{
    public override int Rank => 0;
    public override bool CanBeGeneratedInCombat => false;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.ZhouDao];
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(8m, ValueProp.Move)
    ];

    public SuiYingToken()
        : base(0, CardType.Attack, CardRarity.Token, TargetType.AnyEnemy)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(3m);
    }
}

/// <summary>
/// 瞬息（0 费，获得格挡并推进所有延迟倒计时 1 回合，消耗）。
/// </summary>
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class ShunXiToken : ExtensionGuCardBase
{
    public override int Rank => 0;
    public override bool CanBeGeneratedInCombat => false;
    public override bool GainsBlock => true;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(5m, ValueProp.Move)];
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.ZhouDao];
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust, CardKeyword.Ethereal];

    public ShunXiToken()
        : base(0, CardType.Skill, CardRarity.Token, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        await ZhouDaoDelayHelper.AdvanceAllDelaysAsync(choiceContext, Owner.Creature, 1);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(2m);
        RemoveKeyword(CardKeyword.Ethereal);
    }
}

/// <summary>
/// 年蛊·虚：生成 1 张岁影，并借平炼之意补足本场手中或牌堆里的年蛊。
/// </summary>
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class NianGuXuToken : ExtensionGuCardBase
{
    public override int Rank => 0;
    public override bool CanBeGeneratedInCombat => false;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.ZhouDao];
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    public NianGuXuToken()
        : base(0, CardType.Skill, CardRarity.Token, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        foreach (var year in Owner.PlayerCombatState!.AllCards.OfType<NianGu>()) year.Replenish();
        var card = CombatState!.CreateCard<SuiYingToken>(Owner);
        await CardPileCmd.AddGeneratedCardToCombat(card, PileType.Hand, Owner);
    }

    protected override void OnUpgrade()
    {
        // Token card; no extra upgrade needed.
    }
}
