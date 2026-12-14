using GuZhenRen.CardPools;
using GuZhenRen.Tags;
using GZR_KZB.Cards;
using GZR_KZB.Powers;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using STS2RitsuLib.Interop.AutoRegistration;

namespace GZR_KZB.Shazhao;

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class ShangGuNianShouBian : ExtensionShaZhaoCardBase
{
    public ShangGuNianShouBian() : base(2, CardType.Power, TargetType.Self, upgrades: true) { }
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.BianHuaDao, GuZhenRenTags.ZhouDao];
    protected override IEnumerable<IHoverTip> AdditionalHoverTips => [.. base.AdditionalHoverTips, HoverTipFactory.FromCard<SuiYingToken>()];
    protected override IEnumerable<DynamicVar> CanonicalVars => [PowerVarWithTip<NianShouFormPower>(3m)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<NianShouFormPower>(choiceContext, Owner.Creature,
            DynamicVars[nameof(NianShouFormPower)].BaseValue, Owner.Creature, this);
        await CardPileCmd.AddGeneratedCardToCombat(CombatState!.CreateCard<SuiYingToken>(Owner), PileType.Hand, Owner);
    }

    protected override void OnUpgrade() => DynamicVars[nameof(NianShouFormPower)].UpgradeValueBy(2m);
}
