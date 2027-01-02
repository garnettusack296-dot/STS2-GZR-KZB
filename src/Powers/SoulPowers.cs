using GZR_KZB.Assets;
using GZR_KZB.Cards;
using GZR_KZB.Relics;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Content;

namespace GZR_KZB.Powers;

public abstract class SoulBuff : ModPowerTemplate
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override PowerAssetProfile AssetProfile => new(
        ModAssetPaths.PowerIcon(GetType().Name), ModAssetPaths.PowerIcon(GetType().Name + "_p"));
}

// The meter stays live on the refinement seal when spending the last free Soul
// removes SoulPower. Only one of the two may multiply a hit or its preview.
public abstract class SoulMeterPower : SoulBuff
{
    protected override IEnumerable<DynamicVar> CanonicalVars => [new SoulMeter()];

    private sealed class SoulMeter() : DynamicVar("Meter", 0)
    {
        public override string ToString() => _owner is SoulMeterPower { IsMutable: true, Owner: { CombatState: not null } body }
            ? CanonTips.Meter(body) : "—";
    }

    public override decimal ModifyDamageMultiplicative(Creature? target, decimal amount, ValueProp props,
        Creature? dealer, CardModel? cardSource, CardPlay? cardPlay)
    {
        if (dealer != Owner || !props.IsPoweredAttack() || cardSource is not { IsMutable: true, Type: CardType.Attack } ||
            (this is SoulRefinePower && Owner.HasPower<SoulPower>()) ||
            (cardPlay == null ? cardSource.Owner?.Creature != Owner || cardSource.Pile?.Type != PileType.Hand
                              : cardPlay.Player.Creature != Owner || cardPlay.Card != cardSource) ||
            !GuZhenRenTagRules.HasEffectiveTag(cardSource, ExpansionDaoTags.HunDao)) return 1m;

        return 1m + SoulPower.CrushPercent(Owner, cardPlay == null ? cardSource : null) / 100m;
    }
}

[RegisterPower]
public sealed class SoulPower : SoulMeterPower
{
    internal static int Capacity(Creature owner) => 6 + Math.Clamp(owner.GetPower<SoulMarkPower>()?.Amount ?? 0, 0, 6);
    internal static int Current(Creature owner) => Math.Min(Capacity(owner), owner.GetPower<SoulPower>()?.Amount ?? 0);
    internal static int Threshold(Creature owner) => owner.CombatState?.Encounter?.RoomType switch
    {
        RoomType.Elite => 5,
        RoomType.Boss => 7,
        _ => 3
    };
    // Human Soul may count sealed Soul toward pressure, but it cannot pay
    // costs, increase raw-Soul Block or fuel an extra summon until returned.
    internal static int Reserved(Creature owner) => owner.HasPower<HumanSoulPower>() && owner.HasPower<SoulRefinePower>() ? 3 : 0;
    internal static int Weight(Creature owner) => Current(owner) + Reserved(owner);
    internal static bool Pressure(Creature owner, int bonus = 0) => Weight(owner) + bonus >= Threshold(owner) ||
        owner.Player?.GetRelic<MyriadSoulLamp>()?.Lit == true;

    // Temporary army weight can unlock a card's Pressure effect, never Soul Crush.
    // Actual attacks read live Soul. Only previews project deterministic changes
    // that happen before the hit; never break a seal on the player's behalf.
    internal static int CrushPercent(Creature owner, CardModel? preview = null)
    {
        var weight = Weight(owner);
        var threshold = Threshold(owner);
        if (preview != null)
        {
            int free = Current(owner);
            int Gain(int souls) => Math.Min(Capacity(owner) - free, souls);
            weight += preview switch
            {
                GuiHuoGu => Gain(preview.DynamicVars["Souls"].IntValue),
                SheHunGu => Gain(3),
                LongHunGu => Gain(2),
                LingChiGu => Gain(preview.DynamicVars["Souls"].IntValue) -
                    (owner.HasPower<SoulRefinePower>() || owner.HasPower<HumanSoulPower>() ? 0 : 3),
                HunXiaoGu when free >= 3 => -3,
                StartRend when free > threshold => -1,
                _ => 0
            };
        }
        return Math.Clamp(weight - threshold, 0, 5) * 20;
    }

    internal static async Task Gain(PlayerChoiceContext context, Creature owner, int amount, CardModel? card)
    {
        int gain = Math.Min(amount, Capacity(owner) - Current(owner));
        if (gain > 0 && owner.IsAlive)
            await PowerCmd.Apply<SoulPower>(context, owner, gain, owner, card);
    }

    internal static Task<bool> SpendThree(PlayerChoiceContext context, CardModel card) => Spend(context, card.Owner.Creature, 3, card);

    // Only irrevocable, paid costs count. Deferring 3 Soul for cultivation and
    // checking an affordability preview must never notify Desolate Soul.
    internal static async Task<bool> Burn(PlayerChoiceContext context, CardPlay play, int amount)
    {
        if (!await Spend(context, play.Card, amount)) return false;
        if (amount >= 2) play.Player.Creature.GetPower<DesolateSoulPower>()?.RecordBurn(play);
        return true;
    }

    // Active card costs only: a cultivation deposit or automatic burst is not a burn.
    internal static async Task<bool> Spend(PlayerChoiceContext context, CardModel card, int amount)
    {
        var body = card.Owner.Creature;
        int before = Weight(body);
        if (!await Spend(context, body, amount, card)) return false;
        card.Owner.GetRelic<MyriadSoulLamp>()?.Paid(before);
        return true;
    }

    internal static async Task<bool> Spend(PlayerChoiceContext context, Creature owner, int amount, CardModel? card = null)
    {
        if (amount <= 0 || !owner.IsAlive || CombatManager.Instance.IsOverOrEnding ||
            Current(owner) < amount || owner.GetPower<SoulPower>() is not { } soul) return false;
        var before = soul.Amount;
        var remaining = await PowerCmd.ModifyAmount(context, soul, -amount, owner, card);
        return before - remaining >= amount;
    }
}

[RegisterPower]
public sealed class SoulMarkPower : SoulBuff
{
    internal static async Task Gain(PlayerChoiceContext context, Creature owner, int amount, CardModel? card)
    {
        var gain = Math.Min(amount, 12 - SoulPower.Capacity(owner));
        if (gain > 0) await PowerCmd.Apply<SoulMarkPower>(context, owner, gain, owner, card);
    }
}

[RegisterPower]
public sealed class SoulRefinePower : SoulMeterPower
{
    public override PowerStackType StackType => PowerStackType.Single;

    internal static async Task<bool> Begin(PlayerChoiceContext context, CardModel card)
    {
        var player = card.Owner;
        if (player.Creature.HasPower<SoulRefinePower>() || !await SoulPower.SpendThree(context, card)) return false;
        var ledger = player.GetRelic<SoulLedger>() ?? await RelicCmd.Obtain<SoulLedger>(player);
        ledger.Pending = true;
        await PowerCmd.Apply<SoulRefinePower>(context, player.Creature, 1, player.Creature, card);
        return true;
    }

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext context, Player player)
    {
        if (Owner != player.Creature || !Owner.IsAlive) return;
        var body = Owner;
        Flash();
        await PowerCmd.Remove(this);
        var ledger = player.GetRelic<SoulLedger>();
        var first = ledger?.Settle() == true;
        await SoulMarkPower.Gain(context, body, 1, null);
        // Refinement ties up Soul for a turn; only burning permanently spends it.
        await SoulPower.Gain(context, body, 3, null);
        if (first) await ledger!.Teach(context);
        await CardPileCmd.Draw(context, 1, player);
    }
}

[RegisterPower]
public sealed class SplitSoulPower : SoulBuff
{
    private bool _acted;
    public override Task AfterPlayerTurnStart(PlayerChoiceContext context, Player player)
    {
        if (Owner == player.Creature) _acted = false;
        return Task.CompletedTask;
    }

    // No replay of the triggering card: no recursive echoes or extra energy costs.
    public override async Task AfterCardPlayed(PlayerChoiceContext context, CardPlay play)
    {
        if (_acted || play.Card.Owner.Creature != Owner || play.Card.Type != CardType.Attack || !Owner.IsAlive) return;
        _acted = true;
        Flash();
        await SoulPower.Gain(context, Owner, 1, play.Card);
        if (Amount < 7 || Owner.CombatState == null) return;
        var targets = Owner.CombatState.HittableEnemies.ToArray();
        if (targets.Length == 0) return;
        if (Amount >= 9)
            await CreatureCmd.Damage(context, targets, 5, ValueProp.Unpowered, Owner);
        else
            await CreatureCmd.Damage(context, targets.MinBy(c => c.CurrentHp)!, 4, ValueProp.Unpowered, Owner);
    }
}
