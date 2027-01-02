using GZR_KZB.Cards;
using GZR_KZB.Powers;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using STS2RitsuLib.Interop.AutoRegistration;

namespace GZR_KZB.Relics;

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class ChippedSquare : FieldRelic
{
    protected override string IconFileName => "Wonder40";
    public override RelicRarity Rarity => RelicRarity.Common;
    public override Task AfterEnergySpent(CardModel card, int amount) =>
        card.Owner == Owner && amount > 0 && Owner.PlayerCombatState?.Energy == 0 && FirstInFight()
            ? Block(5) : Task.CompletedTask;
}

// Only a different manual attack breaks the sequence. Skills, passing a turn,
// clones and replays do not. Only the payout limit resets at the turn boundary.
public abstract class SequenceFind : FieldRelic
{
    private ModelId? _last;
    private int _length, _turn, _paid;
    protected abstract int Span { get; }
    protected abstract int Limit { get; }
    protected sealed override void ResetFight() { _last = null; _length = _paid = 0; }

    public sealed override Task AfterCardPlayed(PlayerChoiceContext context, CardPlay play)
    {
        if (!MyTurn || !RuleAttack.Manual(Owner.Creature, play)) return Task.CompletedTask;
        if (_turn != Turn) { _turn = Turn; _paid = 0; }
        _length = _last == play.Card.Id ? _length + 1 : 1;
        _last = play.Card.Id;
        if (_length % Span != 0 || _paid >= Limit || !CanPay(play.Target)) return Task.CompletedTask;
        _paid++;
        Flash();
        return Pay(context, play.Target);
    }

    protected virtual bool CanPay(Creature? target) => true;
    protected abstract Task Pay(PlayerChoiceContext context, Creature? target);
}

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class PairedStones : SequenceFind
{
    protected override string IconFileName => "Wonder41";
    public override RelicRarity Rarity => RelicRarity.Uncommon;
    protected override int Span => 2;
    protected override int Limit => 1;
    protected override Task Pay(PlayerChoiceContext context, Creature? target) => Block(4);
}

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class LimitlessGambit : SequenceFind
{
    protected override string IconFileName => "Wonder42";
    public override RelicRarity Rarity => RelicRarity.Rare;
    protected override int Span => 3;
    protected override int Limit => 2;
    protected override bool CanPay(Creature? target) => target is { IsEnemy: true, IsAlive: true };
    protected override async Task Pay(PlayerChoiceContext context, Creature? target)
    {
        await PowerCmd.Apply<WeakPower>(context, target!, 1, Owner.Creature, null);
        if (Active && CanPay(target)) await PowerCmd.Apply<VulnerablePower>(context, target!, 1, Owner.Creature, null);
    }
}

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class HourSand : FieldRelic
{
    protected override string IconFileName => "Wonder43";
    public override RelicRarity Rarity => RelicRarity.Common;
    public override decimal ModifyHandDraw(Player player, decimal count) =>
        player == Owner && Active && Turn == 3 ? count + 2 : count;
}

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class YearlingFang : FieldRelic
{
    protected override string IconFileName => "Wonder44";
    public override RelicRarity Rarity => RelicRarity.Uncommon;
    public override Task AfterCardPlayed(PlayerChoiceContext context, CardPlay play) =>
        play.Player == Owner && play.Card is NianGu or NianGuXuToken or SuiYingToken && FirstInFight()
            ? PlayerCmd.GainEnergy(1, Owner) : Task.CompletedTask;
}

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class RiverRipple : FieldRelic
{
    protected override string IconFileName => "Wonder45";
    public override RelicRarity Rarity => RelicRarity.Rare;

    // The engine removes powers *after* AfterDeath. Recreate each live timer
    // separately. Never run the initial delay reductions a second time.
    public override async Task AfterDeath(PlayerChoiceContext context, Creature foe, CardModel? source,
        bool wasRemovalPrevented, float deathAnimLength)
    {
        if (!Active || !Fallen(foe, wasRemovalPrevented)) return;
        var timers = foe.Powers.Where(p => p.Applier == Owner.Creature && p.Amount > 0 &&
            p is KeHenDelayPower or HouHuanEnemyDelayPower or OpeningDelayPower or LiuNianBuLiDelayPower).ToArray();
        if (timers.Length == 0 || Owner.Creature.CombatState!.HittableEnemies.FirstOrDefault(c => c != foe && c.IsAlive)
            is not { } target || !timers.Any(p => Remaining(p) > 0) || !FirstInTurn()) return;
        foreach (var timer in timers)
        {
            if (!Active || !target.IsAlive) return;
            int remaining = Remaining(timer);
            if (remaining <= 0) continue;
            switch (timer)
            {
                case KeHenDelayPower cut:
                    if (await Move<KeHenDelayPower>(remaining) is { } scar) scar.StoredDamage = cut.StoredDamage;
                    break;
                case HouHuanEnemyDelayPower debt:
                    if (await Move<HouHuanEnemyDelayPower>(remaining) is { } next) next.StoredDamage = debt.StoredDamage;
                    break;
                case OpeningDelayPower:
                    await Move<OpeningDelayPower>(remaining);
                    break;
                case LiuNianBuLiDelayPower years:
                    if (await Move<LiuNianBuLiDelayPower>(remaining) is { } fate) fate.IsUpgradedEffect = years.IsUpgradedEffect;
                    break;
            }
        }
        Task<T?> Move<T>(int turns) where T : PowerModel => PowerCmd.Apply<T>(context, target, turns, Owner.Creature, null);
        // The staged timer, unlike the single-shot timers, decrements after damaging.
        static int Remaining(PowerModel p) => p.Amount - (p is LiuNianBuLiDelayPower { ResolvingStage: true } ? 1 : 0);
    }
}
