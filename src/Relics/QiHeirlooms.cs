using GZR_KZB.Cards;
using GZR_KZB.Core;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Saves.Runs;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Utils;

namespace GZR_KZB.Relics;

// Use the regular path drop filter, but listen to actual Qi Sea movements,
// never to playing/exhausting a card with a matching tag.
public abstract class QiHeirloom : PathHeirloom
{
    public sealed override CardTag PathTag => ExpansionDaoTags.QiDao;
    protected sealed override int CombatLimit => 0;
    protected sealed override Task Resolve(PlayerChoiceContext context) => Task.CompletedTask;
}

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class QiIron : QiHeirloom
{
    public override RelicRarity Rarity => RelicRarity.Common;
}

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class QiOrchid : QiHeirloom
{
    public override RelicRarity Rarity => RelicRarity.Common;
}

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class QiDragon : QiHeirloom
{
    public override RelicRarity Rarity => RelicRarity.Uncommon;
}

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class QiLion : QiHeirloom
{
    public override RelicRarity Rarity => RelicRarity.Rare;
}

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class QiScale : QiHeirloom
{
    public override RelicRarity Rarity => RelicRarity.Uncommon;

    public override Task AfterCardChangedPiles(CardModel card, PileType oldPileType, AbstractModel? clonedBy)
    {
        QiHeirlooms.Moved(Owner, card);
        return Task.CompletedTask;
    }

    public override Task BeforeHandDraw(Player player, PlayerChoiceContext choiceContext, ICombatState combatState) =>
        player == Owner && !IsMelted ? QiHeirlooms.Retrieve(player) : Task.CompletedTask;

    public override Task AfterRemoved()
    {
        QiHeirlooms.ForgetHidden(Owner);
        return Task.CompletedTask;
    }
}

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class QiLegacy : QiHeirloom
{
    public override RelicRarity Rarity => RelicRarity.Rare;

    // RitsuLib discovers this field at registration and skips null values on save.
    // Mark the actual permanent card, not its name or deck index (both can collide
    // or change between rooms). No card data is copied into the relic.
    private static readonly SavedAttachedState<CardModel, string?> Origin = new("GZR_KZB_QiLegacy");
    [SavedProperty] public bool LegacyPending { get; set; }
    private CardModel[] _survivors = [];

    private static bool Original(Player player, CardModel c) => !c.IsClone && !c.IsDupe && c.Owner == player &&
        c.DeckVersion is { } source && source.Id == c.Id && source.Pile == player.Deck;

    public override Task AfterCombatEnd(CombatRoom room)
    {
        // Player.AfterCombatEnd clears all combat piles before AfterCombatVictory.
        // Capture references here but grant nothing unless victory is confirmed.
        _survivors = IsMelted ? [] : QiSea.Held(Owner).Where(c => Original(Owner, c))
            .Select(c => c.DeckVersion!).Distinct().ToArray();
        return Task.CompletedTask;
    }

    public override Task AfterCombatVictory(CombatRoom room)
    {
        if (_survivors.Length == 0) return Task.CompletedTask;
        var eligible = _survivors;
        _survivors = [];
        if (IsMelted || !Owner.Creature.IsAlive) return Task.CompletedTask;
        for (int i = 0; i < eligible.Length; i++)
        {
            var source = eligible[i];
            if (source.Pile != Owner.Deck) continue;
            Origin[source] = FormattableString.Invariant($"{Owner.NetId}:{i}");
            LegacyPending = true;
        }
        if (LegacyPending) Flash();
        return Task.CompletedTask;
    }

    public override Task AfterRemoved()
    {
        _survivors = [];
        if (LegacyPending)
            foreach (var source in Owner.Deck.Cards) Origin.Remove(source);
        LegacyPending = false;
        return Task.CompletedTask;
    }

    public override async Task BeforeHandDraw(Player player, PlayerChoiceContext choiceContext, ICombatState combatState)
    {
        if (player != Owner || !LegacyPending || player.PlayerCombatState is not { TurnNumber: 1 } state) return;
        // Consume before opening the synchronized grid. Cancel, a repeated hook or a
        // removed source must not offer another pick (or a same-name substitute).
        LegacyPending = false;
        var prefix = FormattableString.Invariant($"{player.NetId}:");
        // Two cards bearing the same saved token are ambiguous. Skip both rather
        // than silently substituting a newly duplicated permanent card.
        var marked = new List<(string Tag, CardModel Source)>();
        foreach (var source in player.Deck.Cards)
        {
            if (Origin.TryRemove(source, out var tag) && tag != null && tag.StartsWith(prefix, StringComparison.Ordinal))
                marked.Add((tag, source));
        }
        var originals = state.AllCards.Where(c => Original(player, c) &&
            c.Pile?.Type is PileType.Draw or PileType.Hand or PileType.Discard).ToLookup(c => c.DeckVersion!);
        var choices = marked.GroupBy(m => m.Tag).Where(g => g.Count() == 1)
            .Select(g => originals[g.Single().Source].FirstOrDefault()).OfType<CardModel>().ToArray();
        if (IsMelted || choices.Length == 0) return;
        var card = await QiHeirlooms.Choose(choiceContext, player, choices, "LEGACY");
        if (card == null || player.PlayerCombatState != state || player.GetRelic<QiLegacy>() != this || IsMelted ||
            !Original(player, card) || card.Pile?.Type is not (PileType.Draw or PileType.Hand or PileType.Discard)) return;
        await QiSea.Swallow(choiceContext, player, [card]);
        if (QiSea.Held(player).Contains(card)) Flash();
    }
}
