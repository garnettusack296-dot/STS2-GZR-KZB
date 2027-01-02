using GZR_KZB.Core;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Saves.Runs;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Interop.AutoRegistration;

namespace GZR_KZB.Cards;

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class TouShengXianGu() : ExtensionGuCardBase(3, CardType.Attack, CardRarity.Rare, TargetType.AllEnemies)
{
    public override int Rank => 8;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.TouDao];
    private const int Limit = 3, Drain = 25;
    private int _uses;
    [SavedProperty]
    public int Uses
    {
        get => _uses;
        set { AssertMutable(); _uses = Math.Clamp(value, 0, Limit); }
    }

    // Resolve the original by identity, never by name. Temporary generated cards
    // have their own lifetime and cannot erase a different copy in the deck.
    private TouShengXianGu Root
    {
        get
        {
            var card = this;
            while (card.CloneOf is TouShengXianGu parent && parent.Owner == card.Owner) card = parent;
            return card;
        }
    }
    internal int Remaining => IsMutable ? Limit - Root.Uses : Limit;
    private sealed class UsesLeftVar() : DynamicVar("UsesLeft", Limit)
    {
        public override string ToString() => (_owner is TouShengXianGu card ? card.Remaining : Limit).ToString();
    }
    protected override IEnumerable<DynamicVar> CanonicalVars => [new UsesLeftVar()];
    protected override bool IsPlayable => Remaining > 0;
    protected override void OnUpgrade() => AddKeyword(CardKeyword.Retain);

    protected override CardLocation GetResultLocationForCardPlay() => Remaining == 1
        ? new(Owner, PileType.None, CardPilePosition.Bottom) : base.GetResultLocationForCardPlay();

    // Result location is calculated before replay count. Usage three can be a replay.
    public override Task AfterCardChangedPilesLate(CardModel card, PileType oldPileType, AbstractModel? clonedBy) =>
        card == this && Pile?.Type is PileType.Hand or PileType.Draw or PileType.Discard or PileType.Exhaust && Remaining == 0
            ? CardPileCmd.RemoveFromCombat(this) : Task.CompletedTask;

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        var me = play.Player.Creature;
        if (me.CombatState is not { } combat || Remaining <= 0 || !me.IsAlive) return;
        var instant = false;
        if (combat.Enemies.Any(e => e.IsAlive && e.Monster is Parent.Monsters.LongGong))
        {
            if (await DukeLifeRule.Enabled(play.Player) is not bool enabled || me.CombatState != combat || !me.IsAlive) return;
            instant = enabled;
        }
        var enemies = combat.Enemies.Where(e => e.IsAlive && (e.IsHittable || instant && e.Monster is Parent.Monsters.LongGong)).ToArray();
        if (enemies.Length == 0) return;
        var source = Root;
        source.Uses++;
        Uses = source.Uses;
        if (source.DeckVersion is TouShengXianGu deck && deck.Owner == play.Player && deck.Pile == play.Player.Deck)
        {
            deck.Uses = Uses;
            if (Uses == Limit) await CardPileCmd.RemoveFromDeck(deck, showPreview: false);
        }

        await CrimsonReturn.Cast(me, enemies);
        // Once per activation, even if a lethal hit immediately ends combat.
        await CreatureCmd.GainMaxHp(me, Drain);
        var ordinary = enemies.Where(e => e.IsAlive && (!instant || e.Monster is not Parent.Monsters.LongGong)).ToArray();
        if (ordinary.Length > 0)
        {
            await CreatureCmd.Damage(context, ordinary, Drain, ValueProp.Unpowered | ValueProp.Unblockable, me, this, play);
            foreach (var enemy in ordinary)
                if (enemy.IsAlive && enemy.CombatState == combat)
                    await CreatureCmd.SetMaxHp(enemy, Math.Max(1, enemy.MaxHp - Drain));
        }
        if (!instant) return;
        foreach (var duke in enemies.Where(e => e.Monster is Parent.Monsters.LongGong && e.IsAlive))
        {
            // Never touch the phase code for ordinary attacks. Forced death bypasses
            // the first life, whose normal death handler does not dismiss the wall.
            await CreatureCmd.Kill(duke, this, force: true);
            if (combat.Encounter is not Parent.Encounters.LongGongEncounter || duke.IsAlive) continue;
            var guards = combat.Enemies.Where(e => e.IsAlive && e.Monster is
                Parent.Monsters.QiQiang or Parent.Monsters.YouLongQiQiang or Parent.Monsters.LongQi).ToArray();
            if (guards.Length > 0) await CreatureCmd.Kill(guards, this, force: true);
        }
    }
}
