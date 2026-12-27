using GZR_KZB.Cards;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Interop.AutoRegistration;

namespace GZR_KZB.Powers;

// Choice is persisted on the run ledger. Only this turn's trigger lives here.
public abstract class SoulFormPower : SoulBuff
{
    protected bool Used { get; set; }
    public sealed override PowerStackType StackType => PowerStackType.Single;
    public sealed override Task BeforeSideTurnStart(PlayerChoiceContext context, CombatSide side,
        IReadOnlyList<Creature> participants, ICombatState combat)
    {
        if (side == CombatSide.Player && participants.Contains(Owner))
        {
            Used = false;
            ResetTurn();
        }
        return Task.CompletedTask;
    }
    protected virtual void ResetTurn() { }
    public sealed override async Task AfterCardPlayed(PlayerChoiceContext context, CardPlay play)
    {
        if (Used || !Owner.IsAlive || play.Card.Owner.Creature != Owner || CombatManager.Instance.IsOverOrEnding ||
            Owner.CombatState?.CurrentSide != CombatSide.Player || !Qualifies(play)) return;
        Used = true;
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
        await CreatureCmd.GainBlock(Owner, 8, ValueProp.Unpowered, null);
        await CardPileCmd.Draw(context, 1, play.Card.Owner);
    }
}

[RegisterPower]
public sealed class DesolateSoulPower : SoulFormPower
{
    private CardPlay? _paid;
    private bool _attacked;

    protected override void ResetTurn() { _attacked = false; _paid = null; }

    private static bool Manual(CardPlay play) => play.IsFirstInSeries && !play.IsAutoPlay && !play.Card.IsDupe && !play.Card.IsClone;

    internal void RecordBurn(CardPlay play)
    {
        if (!Used && Manual(play) && play.Player.Creature == Owner && Owner.CombatState?.CurrentSide == CombatSide.Player)
            _paid ??= play;
    }

    protected override bool Qualifies(CardPlay play)
    {
        if (play.Card.Type == CardType.Attack && Manual(play)) _attacked = true;
        return ReferenceEquals(play, _paid);
    }

    protected override Task Trigger(PlayerChoiceContext context, CardPlay play) => Burst(context, 16);

    public override async Task BeforeSideTurnEnd(PlayerChoiceContext context, CombatSide side, IEnumerable<Creature> participants)
    {
        if (Used || !_attacked || side != CombatSide.Player || !participants.Contains(Owner) ||
            !Owner.IsAlive || CombatManager.Instance.IsOverOrEnding || SoulPower.Current(Owner) < 2) return;
        Used = true;
        Flash();
        if (await SoulPower.Spend(context, Owner, 2)) await Burst(context, 12);
    }

    private async Task Burst(PlayerChoiceContext context, int damage)
    {
        var targets = Owner.CombatState?.HittableEnemies.ToArray();
        if (targets is { Length: > 0 }) await CreatureCmd.Damage(context, targets, damage, ValueProp.Unpowered, Owner);
    }
}
