using GZR_KZB.Cards;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Interop.AutoRegistration;

namespace GZR_KZB.Powers;

// Choice is persisted on the run ledger. Only this turn's trigger lives here.
public abstract class SoulFormPower : SoulBuff
{
    private bool _used;
    public sealed override PowerStackType StackType => PowerStackType.Single;
    public sealed override Task AfterPlayerTurnStart(PlayerChoiceContext context, Player player)
    {
        if (player == Owner.Player) _used = false;
        return Task.CompletedTask;
    }
    public sealed override async Task AfterCardPlayed(PlayerChoiceContext context, CardPlay play)
    {
        if (_used || !Owner.IsAlive || play.Card.Owner.Creature != Owner || CombatManager.Instance.IsOverOrEnding ||
            Owner.CombatState?.CurrentSide != CombatSide.Player || !Qualifies(play)) return;
        _used = true;
        Flash();
        await Trigger(context, play);
    }
    protected abstract bool Qualifies(CardPlay play);
    protected abstract Task Trigger(PlayerChoiceContext context, CardPlay play);
}

[RegisterPower]
public sealed class HumanSoulPower : SoulFormPower
{
    protected override bool Qualifies(CardPlay play) => GuZhenRenTagRules.HasEffectiveTag(play.Card, ExpansionDaoTags.HunDao);
    protected override async Task Trigger(PlayerChoiceContext context, CardPlay play)
    {
        await CreatureCmd.GainBlock(Owner, 5, ValueProp.Unpowered, null);
        await CardPileCmd.Draw(context, 1, play.Card.Owner);
    }
}

[RegisterPower]
public sealed class DesolateSoulPower : SoulFormPower
{
    protected override bool Qualifies(CardPlay play) => play.Card.Type == CardType.Attack && SoulPower.Current(Owner) >= 2;
    protected override async Task Trigger(PlayerChoiceContext context, CardPlay play)
    {
        if (!await SoulPower.Spend(context, play.Card, 2)) return;
        var targets = Owner.CombatState?.HittableEnemies.ToArray();
        if (targets is { Length: > 0 }) await CreatureCmd.Damage(context, targets, 10, ValueProp.Unpowered, Owner);
    }
}
