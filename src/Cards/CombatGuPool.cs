using GZR_KZB.Core;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.Models;

namespace GZR_KZB.Cards;

// Shared by the random Fire replacement and the deliberate Refinement choice.
// An eligible Gu need not be in the deck. Never use the reward RNG or create a
// combat card just to find out whether it could be offered.
internal static class CombatGuPool
{
    internal static CardModel[] Candidates(Player player)
    {
        if (player.PlayerCombatState is not { } state) return [];
        var owned = state.AllCards.Where(MainDaoResonanceSystem.IsUniqueImmortalGu).Select(c => c.Id).ToHashSet();
        return CardFactory.FilterForCombat(ModelDb.CardPool<GuZhenRenCardPool>().AllCards)
            .Where(c => c is GuZhenRenCardTemplate { Rank: >= 1 and <= 9 } and not AbstractGuWuCard and not AbstractXuYingCard &&
                c.Type is CardType.Attack or CardType.Skill or CardType.Power &&
                MainDaoResonanceSystem.IsStandardDroppableCard(c) && !MainDaoResonanceSystem.IsPermanentMeal(c) &&
                c.IsAllowedInRun(player.RunState) && !owned.Contains(c.Id))
            .DistinctBy(c => c.Id).OrderBy(c => c.Id.Entry, StringComparer.Ordinal).ToArray();
    }
}
