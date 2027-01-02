using System.Runtime.CompilerServices;
using GZR_KZB.Powers;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;

namespace GZR_KZB.Cards;

// A root belongs to a physical combat card, not a ModelId or the permanent deck
// version. A copy is a different plant, even when it is made in the same fight.
internal static class WoodGrowth
{
    private sealed class Root { internal int Growth; }
    private static readonly ConditionalWeakTable<CardModel, Root> Roots = new();

    internal static bool Natural(CardModel card) => card is StartBranch or StartRoot or CaoRenGu or QingTengGu;
    internal static bool IsRooted(CardModel card) => Natural(card) || Roots.TryGetValue(card, out _);
    internal static int Bonus(CardModel? card) => card != null && Roots.TryGetValue(card, out var root) ? root.Growth : 0;

    // A card may provide Block and attack in the same play. Do not require that
    // the card use DamageVar: Sha Gu, for example, computes its hit at run time.
    internal static bool CanGrow(CardModel card) => card.Type == CardType.Attack || card.GainsBlock ||
        card.DynamicVars.Values.Any(v => v is BlockVar or CalculatedBlockVar or DamageVar or CalculatedDamageVar);

    internal static async Task Plant(PlayerChoiceContext context, CardModel source, IEnumerable<CardModel> cards)
    {
        var owner = source.Owner.Creature;
        var seeds = cards.Where(c => c != source && c.Owner == source.Owner && c.Pile?.IsCombatPile == true &&
            !IsRooted(c)).ToArray();
        if (seeds.Length == 0) return;
        var network = owner.GetPower<RootNetworkPower>() ??
            await PowerCmd.Apply<RootNetworkPower>(context, owner, 1, owner, source);
        if (network == null) return;
        foreach (var card in seeds)
        {
            Roots.GetOrCreateValue(card);
            card.InvokeKeywordsChanged();
        }
    }

    internal static void GrowRings(CardModel card)
    {
        if (IsRooted(card) && CanGrow(card)) Roots.GetOrCreateValue(card).Growth += 2;
    }

    internal static void Grow(CardModel card, CardPlay play)
    {
        if (card == play.Card || card.Owner != play.Player || !card.Owner.Creature.IsAlive) return;
        var pile = card.Pile?.Type;
        if (pile != PileType.Discard && !(pile is PileType.Hand or PileType.Draw &&
            card.Owner.Creature.HasPower<WoodSpiritPower>())) return;
        if (!CanGrow(card)) return;
        Roots.GetOrCreateValue(card).Growth++;
        if (pile == PileType.Hand) card.InvokeKeywordsChanged();
    }

    internal static int Hits(CardModel card) => !card.IsMutable || card.CombatState == null ? 2 :
        2 + PileType.Discard.GetPile(card.Owner).Cards.Count(c => c != card &&
            (c.Tags.Contains(GuZhenRenTags.MuDao) || IsRooted(c)));
}
