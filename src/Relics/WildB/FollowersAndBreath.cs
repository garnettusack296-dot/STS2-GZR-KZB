using System.Globalization;
using GZR_KZB.Cards;
using GZR_KZB.Core;
using GZR_KZB.Powers;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Saves.Runs;
using STS2RitsuLib.Interop.AutoRegistration;

namespace GZR_KZB.Relics;

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class WornWhip : OpeningFind
{
    protected override string IconFileName => "Wonder58";
    public override RelicRarity Rarity => RelicRarity.Common;
    protected override bool Ready => WildBHooks.Retainers(Owner).Any();
    protected override Task Open(PlayerChoiceContext context) => Block(5);
}

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class BeastBowl : FieldRelic
{
    protected override string IconFileName => "Wonder59";
    public override RelicRarity Rarity => RelicRarity.Uncommon;
    [SavedProperty] public int LastFloor { get; set; } = -1;

    public override Task AfterRoomEntered(AbstractRoom room)
    {
        if (!IsMelted && room.RoomType == RoomType.RestSite && LastFloor != Owner.RunState.TotalFloor)
        {
            LastFloor = Owner.RunState.TotalFloor;
            if (Feed()) Flash();
        }
        return Task.CompletedTask;
    }

    // Heal the front member, even when the second member is missing more HP.
    // Kai's permanent records contain type:hp:slot and use MaxInitialHp at rest.
    internal bool Feed()
    {
#if MY_GUZHENREN
        if (ParentMod.FindType("Cards.NuLiGu") is not { } type ||
            type.GetProperty("SlaveRosterData") is not { CanRead: true, CanWrite: true } data) return false;
        foreach (var book in Owner.Deck.Cards.Where(card => card.GetType() == type))
        {
            if (data.GetValue(book) is not string roster) continue;
            var rows = roster.Split(';');
            for (var i = 0; i < rows.Length; i++)
            {
                if (rows[i].Split(':', 3) is not [var name, var raw, var slot] ||
                    !int.TryParse(raw, NumberStyles.None, CultureInfo.InvariantCulture, out int hp) || hp <= 0 ||
                    KaiDominion.RetainerModel(name) is not { } model) continue;
                if (hp >= model.MaxInitialHp) return false;
                rows[i] = FormattableString.Invariant($"{name}:{Math.Min(hp + 8, model.MaxInitialHp)}:{slot}");
                data.SetValue(book, string.Join(';', rows));
                return true;
            }
        }
        return false;
#else
        if (Retinue.Book(Owner) is not { Roster.Count: > 0 } book) return false;
        var team = book.Roster.ToArray();
        var lead = team[0];
        if (lead.Hp >= lead.MaxHp) return false;
        team[0] = lead with { Hp = Math.Min(lead.Hp + 8, lead.MaxHp) };
        book.SaveRoster(team);
        return true;
#endif
    }
}

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class WolfKingOrder : FieldRelic
{
    protected override string IconFileName => "Wonder60";
    public override RelicRarity Rarity => RelicRarity.Shop;

    internal Task Recruit(Creature recruit) =>
        recruit.IsAlive && recruit.PetOwner == Owner && recruit.CombatState == Owner.Creature.CombatState && FirstInFight()
            ? CreatureCmd.Heal(recruit, Math.Ceiling(recruit.MaxHp / 5m)) : Task.CompletedTask;
}

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class GuidingIncense : OpeningFind
{
    protected override string IconFileName => "Wonder61";
    public override RelicRarity Rarity => RelicRarity.Common;
    protected override Task Open(PlayerChoiceContext context) => SoulPower.Gain(context, Owner.Creature, 1, null);
}

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class SpectralWick : FieldRelic
{
    protected override string IconFileName => "Wonder62";
    public override RelicRarity Rarity => RelicRarity.Uncommon;

    // A Yama recruitment consumes a beast with an applier and a card source.
    // Only the unauthored decay after the pack's volley is dispersal.
    public override Task AfterPowerAmountChanged(PlayerChoiceContext context, PowerModel power, decimal amount,
        Creature? applier, CardModel? cardSource) => power is SoulBeastPower && power.Owner == Owner.Creature &&
        amount == -1 && applier == null && cardSource == null && FirstInFight()
            ? SoulPower.Gain(context, Owner.Creature, 2, null) : Task.CompletedTask;
}

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class MyriadSoulLamp : FieldRelic
{
    protected override string IconFileName => "Wonder63";
    public override RelicRarity Rarity => RelicRarity.Rare;
    private int _lights, _litTurn = -1;
    protected override void ResetFight() { _lights = 0; _litTurn = -1; }
    internal bool Lit => MyTurn && _litTurn == Turn;

    // Do not change the Soul balance, the affordable amount or Soul Crush.
    internal void Paid(int previousWeight)
    {
        var threshold = SoulPower.Threshold(Owner.Creature);
        if (!MyTurn || Lit || previousWeight < threshold || SoulPower.Weight(Owner.Creature) >= threshold ||
            _lights >= 2 || _lights == 1 && Owner.GetRelic<SoulLedger>() is not { IsMelted: false, SettledThisCombat: true }) return;
        _lights++;
        _litTurn = Turn;
        Flash();
    }
}

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class HollowGourd : FieldRelic
{
    protected override string IconFileName => "Wonder64";
    public override RelicRarity Rarity => RelicRarity.Common;
    private bool _used;
    protected override void ResetFight() => _used = false;
    internal int Depth => !_used && Active ? 1 : 0;
    internal void Take() { if (FirstInFight()) _used = true; }
}

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class AgarwoodStopper : FieldRelic
{
    protected override string IconFileName => "Wonder65";
    public override RelicRarity Rarity => RelicRarity.Uncommon;
    private int _usedTurn = -1;
    protected override void ResetFight() => _usedTurn = -1;
    internal int Damage(int count, bool commit)
    {
        if (!MyTurn || count != 1 || Turn == _usedTurn) return 0;
        if (commit) { _usedTurn = Turn; Flash(); }
        return 4;
    }
}

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class PrimordialBreath : FieldRelic
{
    protected override string IconFileName => "Wonder66";
    public override RelicRarity Rarity => RelicRarity.Rare;
    private int _first = -1, _second = -1;
    protected override void ResetFight() => _first = _second = -1;

    internal void Exhale(IReadOnlyList<CardModel> cards)
    {
        if (!MyTurn || _second != -1 || _first == Turn + 1 || cards.DistinctBy(QiSea.Flavor).Count() < 3) return;
        if (_first == -1) _first = Turn + 1;
        else _second = Turn + 1;
        Flash();
    }

    internal Task Inhaled(PlayerChoiceContext context)
    {
        if (!MyTurn || (_first != Turn && _second != Turn) || !FirstInTurn()) return Task.CompletedTask;
        return QiSea.Inhale(context, Owner);
    }
}
