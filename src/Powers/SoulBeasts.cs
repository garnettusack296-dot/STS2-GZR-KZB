using GZR_KZB.Cards;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Interop.AutoRegistration;

namespace GZR_KZB.Powers;

// Local combat counters only. Never spawn a monster, capture an enemy or touch
// a native pack. One combined hit avoids a separate attack trigger per beast.
[RegisterPower]
public sealed class SoulBeastPower : SoulBuff
{
    internal const int Limit = 5;

    internal static Task Rally(PlayerChoiceContext context, CardModel card, int amount) =>
        Rally(context, card.Owner.Creature, amount, card);

    internal static Task Rally(PlayerChoiceContext context, Creature owner, int amount) =>
        Rally(context, owner, amount, null);

    private static async Task Rally(PlayerChoiceContext context, Creature owner, int amount, CardModel? card)
    {
        var gain = Math.Min(amount, Limit - (owner.GetPower<SoulBeastPower>()?.Amount ?? 0));
        if (gain > 0 && owner.IsAlive && !CombatManager.Instance.IsOverOrEnding)
            await PowerCmd.Apply<SoulBeastPower>(context, owner, gain, owner, card);
    }

    public override async Task BeforeSideTurnEnd(PlayerChoiceContext context, CombatSide side, IEnumerable<Creature> participants)
    {
        if (side != CombatSide.Player || !participants.Contains(Owner) || !Owner.IsAlive || Amount <= 0) return;
        var targets = Owner.CombatState?.HittableEnemies.Where(c => c.IsAlive).ToArray();
        if (targets is not { Length: > 0 }) return;
        Flash();
        await CreatureCmd.Damage(context, targets, 2m * Amount, ValueProp.Unpowered, Owner);
        if (!Owner.IsAlive || CombatManager.Instance.IsOverOrEnding) return;
        if (Owner.GetPower<SoulBeastPower>() == this) await PowerCmd.Decrement(this);
        if (Owner.HasPower<SoulHuntPower>())
            await SoulPower.Gain(context, Owner, 1, null);
    }
}

[RegisterPower]
public sealed class SoulHuntPower : SoulBuff
{
    public override PowerStackType StackType => PowerStackType.Single;

    // Replenish before the robe offers conversion, regardless of play order.
    public override async Task AfterPlayerTurnStartEarly(PlayerChoiceContext context, Player player)
    {
        if (Owner != player.Creature || !Owner.IsAlive) return;
        Flash();
        await SoulBeastPower.Rally(context, Owner, 1);
    }
}

[RegisterPower]
public sealed class YamaPower : SoulBuff
{
    private const int Limit = 3;
    private int _lastOrderRound = -1;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar(nameof(Wounded), 0)];
    internal int Wounded
    {
        get => DynamicVars[nameof(Wounded)].IntValue;
        private set => DynamicVars[nameof(Wounded)].BaseValue = Math.Clamp(value, 0, Amount);
    }
    private int Ready => Math.Max(0, Amount - Wounded);
    private bool Active => Owner.IsAlive && Owner.GetPower<YamaPower>() == this && Amount > 0 &&
        !CombatManager.Instance.IsOverOrEnding && Owner.CombatState?.HittableEnemies.Any(c => c.IsAlive) == true;

    internal static async Task Summon(PlayerChoiceContext context, CardModel card, int children)
    {
        var owner = card.Owner.Creature;
        if (!owner.IsAlive || CombatManager.Instance.IsOverOrEnding) return;
        var previous = owner.GetPower<YamaPower>()?.Amount ?? 0;
        var gain = Math.Min(children, Limit - previous);
        if (gain > 0) await PowerCmd.Apply<YamaPower>(context, owner, gain, owner, card);
        if (previous != 0 || owner.GetPower<YamaPower>() is not { } yama) return;
        if (SoulPower.Current(owner) == 0) await SoulPower.Gain(context, owner, 1, card);
        await yama.GiveOrder(context, card.Owner);
    }

    public override Task AfterPlayerTurnStart(PlayerChoiceContext context, Player player) =>
        Owner == player.Creature ? GiveOrder(context, player) : Task.CompletedTask;

    private async Task GiveOrder(PlayerChoiceContext context, Player player)
    {
        if (!Active || Owner.CombatState is not { } combat || _lastOrderRound == combat.RoundNumber) return;
        _lastOrderRound = combat.RoundNumber;
        Flash();
        if (SoulPower.Current(Owner) == 0)
        {
            await Guard();
            return;
        }

        // The three cards exist only while the synchronized chooser is open.
        // Even a full hand or a cancelled selection cannot send one to discard.
        var orders = new List<CardModel>(3);
        try
        {
            if (Ready > 0)
            {
                var strike = combat.CreateCard<YanLuoChuZheng>(player);
                orders.Add(strike);
                strike.DynamicVars["Strike"].BaseValue = 5 * Ready;
            }
            if (Wounded > 0 || (Amount < Limit && Owner.HasPower<SoulBeastPower>()))
            {
                var recall = combat.CreateCard<YanLuoGuiPao>(player);
                orders.Add(recall);
                recall.DynamicVars["Wounded"].BaseValue = Wounded;
            }
            orders.Add(combat.CreateCard<YanLuoHunBao>(player));
            foreach (var order in orders) order.DynamicVars["Guard"].BaseValue = 2 * Ready;
            var choice = await CardSelectCmd.FromChooseACardScreen(context, orders, player, canSkip: true);
            if (!Active) return;
            if (choice == null || !orders.Contains(choice) || !await SoulPower.Spend(context, choice, 1))
            {
                await Guard();
                return;
            }
            if (!Active) return;
            switch (choice)
            {
                case YanLuoChuZheng when Ready > 0:
                    var target = combat.HittableEnemies.Where(e => e.IsAlive).MinBy(e => e.CurrentHp);
                    if (target == null) return;
                    Wounded++;
                    await CreatureCmd.Damage(context, target, choice.DynamicVars["Strike"].BaseValue, ValueProp.Unpowered, Owner);
                    break;
                case YanLuoGuiPao:
                    Wounded = 0;
                    if (Amount < Limit && Owner.GetPower<SoulBeastPower>() is { Amount: > 0 } beasts)
                    {
                        var before = beasts.Amount;
                        if (await PowerCmd.ModifyAmount(context, beasts, -1, Owner, choice) < before && Active)
                            await PowerCmd.ModifyAmount(context, this, 1, Owner, choice);
                    }
                    break;
                case YanLuoHunBao:
                    var targets = combat.HittableEnemies.Where(e => e.IsAlive).ToArray();
                    if (targets.Length == 0) return;
                    // Sacrifice the wounded first. The last blast removes the robe
                    // but must still hit; don't test Active after paying this cost.
                    var body = Owner;
                    if (Wounded > 0) Wounded--;
                    var count = Amount;
                    if (await PowerCmd.ModifyAmount(context, this, -1, body, choice) < count && body.IsAlive)
                        await CreatureCmd.Damage(context, targets, choice.DynamicVars["Blast"].BaseValue, ValueProp.Unpowered, body);
                    break;
            }
        }
        finally
        {
            foreach (var order in orders) combat.RemoveCard(order);
        }
    }

    private async Task Guard()
    {
        if (Active && Ready > 0) await CreatureCmd.GainBlock(Owner, 2 * Ready, ValueProp.Unpowered, null);
    }
}
