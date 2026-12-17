using GZR_KZB.Relics;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Rooms;

namespace GZR_KZB.Cards;

internal enum Harvest { Strength, Dexterity, Both }

internal static class Nourishment
{
    internal static int Meals(Player player) => player.GetRelic<ShiDaoDiYun>()?.Meals ?? 0;

    internal static async Task Strike(PlayerChoiceContext context, CardPlay play, Harvest reward, int hits = 1)
    {
        var card = play.Card;
        var owner = card.Owner;
        var combat = owner.Creature.CombatState!;
        var elite = combat.Encounter?.RoomType is RoomType.Elite or RoomType.Boss;
        // Feed checks Fatal before attacking: death can remove the power that disallows it.
        // Only this command's own damage to an intended primary target can pay out.
        var area = card.TargetType == TargetType.AllEnemies;
        var eligible = combat.HittableEnemies.Where(enemy => (area || enemy == play.Target)
            && enemy.IsPrimaryEnemy && enemy.Powers.All(p => p.ShouldOwnerDeathTriggerFatal())).ToHashSet();
        var attack = DamageCmd.Attack(card.DynamicVars.Damage.BaseValue).FromCard(card, play).WithHitCount(hits);
        if (area) attack.TargetingAllOpponents(combat);
        else attack.Targeting(play.Target!);
        await attack.WithHitFx("vfx/vfx_bite").Execute(context);
        if (!owner.Creature.IsAlive || !attack.Results.SelectMany(hit => hit)
                .Any(r => r.WasTargetKilled && eligible.Contains(r.Receiver))) return;

        var ledger = owner.GetRelic<ShiDaoDiYun>() ?? await RelicCmd.Obtain<ShiDaoDiYun>(owner);
        await ledger.Nourish(card.DynamicVars.MaxHp.IntValue,
            elite && reward is (Harvest.Strength or Harvest.Both),
            elite && reward is (Harvest.Dexterity or Harvest.Both));
    }
}
