using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models.Powers;
using STS2RitsuLib.Interop.AutoRegistration;

namespace GZR_KZB.Shazhao;

/// <summary>偷得光阴：结束自己的回合，获得一个额外回合。</summary>
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class TouDeGuangYin : ExtensionShaZhaoCardBase
{
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.ZhouDao];
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Ethereal, CardKeyword.Exhaust];

    public TouDeGuangYin() : base(3, CardType.Skill, TargetType.Self) { }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<ExtraTurnPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
        // Only ready the caster. The game waits for teammates and the current play to finish.
        PlayerCmd.EndTurn(Owner, canBackOut: false);
    }

    protected override void OnUpgrade() { }
}
