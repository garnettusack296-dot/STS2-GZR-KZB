using GZR_KZB.Assets;
using GZR_KZB.Cards;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Combat.History.Entries;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Content;

namespace GZR_KZB.Powers;

public abstract class ElementLuckPower : ModPowerTemplate
{
    public sealed override PowerType Type => PowerType.Buff;
    public sealed override PowerStackType StackType => PowerStackType.Counter;
    public sealed override bool AllowNegative => false;
    public sealed override PowerAssetProfile AssetProfile => new(
        ModAssetPaths.PowerIcon(GetType().Name), ModAssetPaths.PowerIcon(GetType().Name + "_p"));

    // One badge, one independent roll per stack. Replace the array rather than mutating it:
    // a draw can cause another play while the current turn's rolls are being resolved.
    private (decimal BaseChance, int Turn)[] _rolls = [];
    private int _lastTurn = -1;

    private sealed class ChancesVar() : DynamicVar("Chances", 0)
    {
        public override string ToString()
        {
            if (_owner is not ElementLuckPower { IsMutable: true } power || power._rolls.Length == 0 ||
                power.Owner?.Player is not { PlayerCombatState: not null } player) return "—";
            return string.Join(" / ", power._rolls.Select(roll => $"{LuckRoll.Effective(player, roll.BaseChance):0.##}%"));
        }
    }

    protected override IEnumerable<DynamicVar> CanonicalVars => [new ChancesVar()];
    public override LocString Description
    {
        get
        {
            var text = base.Description;
            DynamicVars.AddTo(text);
            return text;
        }
    }

    // AfterApplied runs only once. This hook sees both the first grant and each later copy.
    public sealed override Task AfterPowerAmountChanged(PlayerChoiceContext context, PowerModel power, decimal amount,
        Creature? applier, CardModel? cardSource)
    {
        if (power != this) return Task.CompletedTask;
        if (Amount < _rolls.Length) _rolls = _rolls[..Math.Max(0, Amount)];
        else if (Amount > _rolls.Length)
        {
            var chance = cardSource is ElementLuckCard card ? card.DynamicVars["Chance"].BaseValue :
                _rolls.Length > 0 ? _rolls[^1].BaseChance : this is ShuiYunPower ? 50m : 30m;
            var turn = Owner.Player?.PlayerCombatState?.TurnNumber ?? -1;
            _rolls = [.. _rolls, .. Enumerable.Repeat((chance, turn), Amount - _rolls.Length)];
        }
        return Task.CompletedTask;
    }

    protected virtual bool CanTrigger => true;
    protected abstract Task Trigger(PlayerChoiceContext context, Player player, int count);

    public sealed override async Task AfterPlayerTurnStart(PlayerChoiceContext context, Player player)
    {
        if (!IsMutable || player.Creature != Owner || player.PlayerCombatState is not { } state ||
            state.TurnNumber == _lastTurn) return;
        _lastTurn = state.TurnNumber;
        var rolls = _rolls;
        for (int i = 0; i < rolls.Length && i < Amount; i++)
        {
            if (!Owner.IsAlive || Owner.GetPower(Id) != this || CombatManager.Instance.IsOverOrEnding || !CanTrigger) break;
            if (rolls[i].Turn == _lastTurn) continue;
            int count = LuckRoll.Count(player, rolls[i].BaseChance);
            await Relics.WildBHooks.Rolled(context, player, count);
            if (count <= 0) continue;
            Flash();
            await Trigger(context, player, count);
        }
    }
}

[RegisterPower]
public sealed class JinYunPower : ElementLuckPower
{
    protected override Task Trigger(PlayerChoiceContext context, Player player, int count) =>
        PlayerCmd.GainEnergy(count, player);
}

[RegisterPower]
public sealed class MuYunPower : ElementLuckPower
{
    internal const int Limit = 6;
    protected override IEnumerable<DynamicVar> CanonicalVars => [.. base.CanonicalVars, new DynamicVar("Remaining", Limit)];
    private int Remaining
    {
        get => DynamicVars["Remaining"].IntValue;
        set => DynamicVars["Remaining"].BaseValue = value;
    }

    public override Task AfterApplied(Creature? applier, CardModel? cardSource)
    {
        // A removed badge still belongs to this combat's history. Replaying must not reset its budget.
        if (CombatManager.Instance.History.Entries.OfType<PowerReceivedEntry>()
            .LastOrDefault(e => e.Actor == Owner && e.Power is MuYunPower && e.Power != this)?.Power is MuYunPower old)
            Remaining = old.Remaining;
        return Task.CompletedTask;
    }

    protected override bool CanTrigger => Remaining > 0 && Owner.CurrentHp < Owner.MaxHp;
    protected override async Task Trigger(PlayerChoiceContext context, Player player, int count)
    {
        int before = Owner.CurrentHp;
        int heal = Math.Min(count, Math.Min(Remaining, Owner.MaxHp - before));
        await CreatureCmd.Heal(Owner, heal);
        Remaining -= Math.Clamp(Owner.CurrentHp - before, 0, heal);
        InvokeDisplayAmountChanged();
    }
}

[RegisterPower]
public sealed class ShuiYunPower : ElementLuckPower
{
    protected override Task Trigger(PlayerChoiceContext context, Player player, int count) =>
        CardPileCmd.Draw(context, count, player);
}

[RegisterPower]
public sealed class HuoYunPower : ElementLuckPower
{
    protected override Task Trigger(PlayerChoiceContext context, Player player, int count) =>
        PowerCmd.Apply<StrengthPower>(context, Owner, count, Owner, null);
}

[RegisterPower]
public sealed class TuYunPower : ElementLuckPower
{
    protected override Task Trigger(PlayerChoiceContext context, Player player, int count) =>
        PowerCmd.Apply<DexterityPower>(context, Owner, count, Owner, null);
}
