using GZR_KZB.Powers;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using STS2RitsuLib.Interop.AutoRegistration;

namespace GZR_KZB.Relics;

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class FireflyJar : FieldRelic
{
    protected override string IconFileName => "Wonder28";
    public override RelicRarity Rarity => RelicRarity.Common;
    public override Task AfterPlayerTurnStart(PlayerChoiceContext context, Player player) =>
        player == Owner && Turn == 2 && FirstInFight()
            ? ShanYaoPower.Apply(context, Owner.Creature, 1, Owner.Creature, null) : Task.CompletedTask;
}

// Both parents and Prismatic remove the actual Shine instance in AfterCardPlayed.
// Remove does not emit a negative amount change. Compare identities in the late phase:
// Sun protects the same instance; a refund creates a new one, in either relic order.
public abstract class SpentShineRelic : FieldRelic
{
    private sealed class Watch(CardPlay play, ShanYaoPower? initial)
    {
        internal readonly CardPlay Play = play;
        internal ShanYaoPower? Shine = initial;
    }

    private List<Watch>? _watches;
    protected override void ResetFight() => _watches = null;

    public sealed override Task BeforeCardPlayed(CardPlay play)
    {
        if (play.Player == Owner && play.Card.Type == CardType.Attack && Active &&
            (Owner.Creature.HasPower<PrismaticPower>() || GuZhenRenTagRules.HasEffectiveTag(play.Card, GuZhenRenTags.GuangDao)))
            (_watches ??= []).Add(new Watch(play, Owner.Creature.GetPower<ShanYaoPower>()));
        return Task.CompletedTask;
    }

    public sealed override Task AfterPowerAmountChanged(PlayerChoiceContext context, PowerModel power, decimal amount,
        Creature? applier, CardModel? cardSource)
    {
        if (power is ShanYaoPower shine && power.Owner == Owner.Creature && amount > 0 && _watches is { Count: > 0 })
            _watches[^1].Shine ??= shine;
        return Task.CompletedTask;
    }

    public sealed override Task AfterCardPlayedLate(PlayerChoiceContext context, CardPlay play)
    {
        if (_watches is not { Count: > 0 } || _watches[^1].Play != play) return Task.CompletedTask;
        var used = _watches[^1].Shine;
        _watches.RemoveAt(_watches.Count - 1);
        if (used == null || !Active || Owner.Creature.GetPower<ShanYaoPower>() == used) return Task.CompletedTask;
        // A nested play may have already spent its parent's Shine.
        _watches.RemoveAll(w => w.Shine == used);
        return OnSpent(context, used.Amount);
    }

    protected abstract Task OnSpent(PlayerChoiceContext context, int amount);
}

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class RefractingPrism : SpentShineRelic
{
    protected override string IconFileName => "Wonder29";
    public override RelicRarity Rarity => RelicRarity.Uncommon;
    protected override Task OnSpent(PlayerChoiceContext context, int amount) =>
        amount > 0 && FirstInFight() ? Grant<RefractionPower>(context, 1) : Task.CompletedTask;
}

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class WhiteHeavenSunset : SpentShineRelic
{
    protected override string IconFileName => "Wonder30";
    public override RelicRarity Rarity => RelicRarity.Rare;

    // Retained light is not newly generated light. Do not increment the parent's
    // cumulative ShanYaoHistoryPower again, or half a stack can fuel other rewards.
    protected override Task OnSpent(PlayerChoiceContext context, int amount) =>
        amount >= 2 && FirstInTurn() ? Grant<ShanYaoPower>(context, amount / 2) : Task.CompletedTask;
}
