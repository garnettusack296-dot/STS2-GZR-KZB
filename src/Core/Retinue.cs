#if !MY_GUZHENREN
using GZR_KZB.Cards;
using GZR_KZB.Powers;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Monsters;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.ValueProps;

namespace GZR_KZB.Core;

// No shared run ledger. Only the permanent Vital Gu owns a roster. In combat
// the source of truth is the live ally list, ordered by recruitment.
internal static class Retinue
{
    internal static YuLangGu? Book(Player owner) => owner.Deck.Cards.OfType<YuLangGu>().FirstOrDefault();

    // A self-contained monster has its own visuals and doesn't require the
    // original encounter's slots, callbacks or multipart encounter controller.
    internal static bool Allowed(MonsterModel model) =>
        (model.GetType().Assembly == typeof(MonsterModel).Assembly || ThingsMonsters.CanDeploy(model)) &&
        model is not (Osty or Wuppy or DecimillipedeSegment) && model.IsInteractable &&
        (model.ShouldFadeAfterDeath || model is CeremonialBeast);

    internal static bool CanBind(Creature enemy) => enemy is { IsAlive: true, IsPrimaryEnemy: true,
        IsPet: false, CombatState: not null, Monster: { } model } && enemy.IsHittable && Allowed(model) && !model.ShouldStopCombatFromEnding() &&
        enemy.Powers.All(p => p.ShouldOwnerDeathTriggerFatal() && !p.ShouldStopCombatFromEnding());

    internal static IEnumerable<Creature> Team(Player player) => player.Creature.CombatState?.Allies
        .Where(c => c.PetOwner == player && c.IsAlive && c.HasPower<RetainerPower>()) ?? [];

    internal static IReadOnlyList<RetainerRecord> LiveRecords(Player player) => Team(player).Select(c =>
        new RetainerRecord(c.Monster!.Id, c.CurrentHp, c.MaxHp, c.GetPower<RetainerPower>()!.Amount)).ToArray();

    internal static bool Ready(Creature target) => target.Powers.OfType<BindMarkPower>()
        .Any(mark => mark.Amount >= target.CurrentHp && mark.Applier?.Player is { } p &&
            p.Creature.IsAlive && Book(p) != null) && CanBind(target);

    internal static async Task Reinforce(PlayerChoiceContext ctx, CardModel card)
    {
        if (Book(card.Owner) == null || card.Owner.Creature.CombatState is not { } combat) return;
        foreach (var foe in combat.HittableEnemies.ToArray())
            if (foe.Powers.OfType<BindMarkPower>().FirstOrDefault(p => p.Applier == card.Owner.Creature) is { Amount: > 0 } mark)
                await PowerCmd.ModifyAmount(ctx, mark, 4, card.Owner.Creature, card);
    }

    // Snapshot the enemy's offensive intent at capture, not local UI damage
    // (which depends on the viewing player's debuffs). Defensive turns still
    // recruit a fighter. Never execute a captured enemy's encounter scripts.
    private static int StrikeValue(Creature enemy)
    {
        var basic = Math.Clamp(8 + enemy.MaxHp / 20, 9, 21);
        var intent = enemy.Monster!.NextMove.Intents.OfType<AttackIntent>()
            .Sum(a => Math.Clamp(a.DamageCalc?.Invoke() ?? 0m, 0m, 25m) * Math.Max(1, a.Repeats));
        return (int)Math.Clamp(intent, basic, Math.Min(25, basic + 5));
    }

    internal static async Task Capture(Creature target, Player player)
    {
        if (!CanBind(target) || target.CombatState is not { } combat || player.Creature.CombatState != combat ||
            !player.Creature.IsAlive || Book(player) is not { } book || CombatManager.Instance.IsOverOrEnding) return;
        var team = Team(player).ToArray();
        var retiring = Dominion.EvictCount(player, team, target.Monster!);
        // A single transfer, even when a boss occupies several slots.
        var hp = (int)Math.Min(target.MaxHp, (long)target.CurrentHp + (retiring == 0 ? 0 : team[0].CurrentHp));
        var record = new RetainerRecord(target.Monster!.Id, hp, target.MaxHp, StrikeValue(target));
        // Spawn before escape: after removing the last primary enemy, commands
        // may be skipped by the engine. A captured enemy is never a Fatal kill.
        if (!await Deploy(player, combat, record)) return;
        if (player.GetRelic<Relics.WolfKingOrder>() is { } order && Team(player).FirstOrDefault(c => !team.Contains(c)) is { } recruit)
            await order.Recruit(recruit);
        for (var i = 0; i < retiring; i++) await CreatureCmd.Escape(team[i]);
        await DominionBurden.Sync(player, Team(player));
        await CreatureCmd.Escape(target);
        book.SaveRoster(LiveRecords(player));
        Arrange(player);
    }

    internal static async Task Muster(YuLangGu card, bool late = false)
    {
        if (Book(card.Owner) != card || card.Owner.Creature.CombatState is not { } combat || Team(card.Owner).Any()) return;
        // The game visits deck cards before collecting combat listeners. A restored
        // Jaxtree would otherwise cast its enemy opener on every player. Delay the
        // entire mixed formation together, preserving FIFO and ordinary rosters.
        var defer = card.Roster.Any(r => ModelDb.GetByIdOrNull<AbstractModel>(r.Id) is MonsterModel model &&
            ThingsMonsters.CanDeploy(model));
        if (late != defer) return;
        foreach (var record in card.Roster) await Deploy(card.Owner, combat, record);
        await DominionBurden.Sync(card.Owner, Team(card.Owner));
        Arrange(card.Owner);
    }

    private static async Task<bool> Deploy(Player player, ICombatState combat, RetainerRecord record)
    {
        if (ModelDb.GetByIdOrNull<AbstractModel>(record.Id) is not MonsterModel model || !Allowed(model)) return false;
        var ally = combat.CreateCreature(model.ToMutable(), CombatSide.Player, null);
        // Setting the owner before Add makes the game put this ally beside its
        // owner. Do not edit the vanilla Pet list: replacement is not a death.
        ally.PetOwner = player;
        ally.SetMaxHpInternal(record.MaxHp);
        ally.SetCurrentHpInternal(record.Hp);
        await CreatureCmd.Add(ally);
        await PowerCmd.Apply<RetainerPower>(new ThrowingPlayerChoiceContext(), ally, record.Attack, player.Creature, null);
        if (ally.IsAlive && ally.HasPower<RetainerPower>()) return true;
        if (ally.IsAlive) await CreatureCmd.Escape(ally);
        return false;
    }

    private static void Arrange(Player owner)
    {
        if (NCombatRoom.Instance is not { } room || room.GetCreatureNode(owner.Creature) is not { } master) return;
        var slot = 0;
        foreach (var member in Team(owner))
        {
            if (room.GetCreatureNode(member) is not { } node) continue;
            var size = node.Visuals.Bounds.Size;
            // A small two-row formation, in local ally-container space. Do not
            // move the Gu Master, other players or their pets.
            node.Scale = Godot.Vector2.One * Math.Min(.68f, 134f / Math.Max(1f, Math.Max(size.X, size.Y)));
            node.Position = master.Position + new Godot.Vector2(175f - slot % 3 * 153f, slot < 3 ? -198f : -372f);
            slot++;
        }
    }

    internal static async Task Attack(PlayerChoiceContext context, Creature fighter, int amount)
    {
        if (fighter.CombatState is not { } combat || !fighter.IsAlive || CombatManager.Instance.IsOverOrEnding) return;
        // Stable target order. A tagged, already subdued opponent is a recruit,
        // not a free last hit. The player can still finish it with a normal card.
        var target = combat.HittableEnemies.Where(e => !Ready(e)).MinBy(e => e.CurrentHp);
        if (target == null) return;
        await CreatureCmd.Damage(context, target, amount, ValueProp.Move, fighter);
    }
}
#endif
