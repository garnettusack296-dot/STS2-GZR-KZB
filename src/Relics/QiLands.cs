using GZR_KZB.Shazhao;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Saves.Runs;
using STS2RitsuLib.Interop.AutoRegistration;

namespace GZR_KZB.Relics;

// Neither a random relic nor a recipe. Both the event and the ascension route
// go through RelicCmd.Obtain, so only the domain teaches its own killer move.
public abstract class QiLand : ExtensionRelicBase
{
    public sealed override RelicRarity Rarity => RelicRarity.Event;
    public sealed override bool IsAllowedInShops => false;
    protected sealed override bool IsAllowedInternal(IRunState runState) => false;
    internal abstract ExtensionShaZhaoCardBase Move { get; }
    protected sealed override IEnumerable<IHoverTip> AdditionalHoverTips
    {
        get
        {
            foreach (var tip in base.AdditionalHoverTips) yield return tip;
            if (this is HuDi) yield return Cards.CanonTips.Tip("QI_ASPECTS");
            yield return HoverTipFactory.FromCard(Move);
        }
    }

    [SavedProperty] public bool MoveGranted { get; set; }
    private bool _granting;

    public sealed override Task AfterObtained() => Teach();

    // A deck veto is not an award. Retry at a safe boundary, never on every
    // turn and never to replace a move deliberately removed after the award.
    public sealed override Task AfterCombatVictory(CombatRoom room) => MoveGranted ? Task.CompletedTask : Teach();

    private async Task Teach()
    {
        if (MoveGranted || _granting || IsMelted || !Owner.Creature.IsAlive ||
            Owner.Relics.FirstOrDefault(r => r.Id == Id) != this) return;
        if (Owner.Deck.Cards.Any(c => c.Id == Move.Id))
        {
            MoveGranted = true;
            return;
        }

        _granting = true;
        try
        {
            // Like a finished campfire formula, grant the permanent card only.
            // Ascending mid-combat must not also spawn a copy into that fight.
            var reward = Owner.RunState.CreateCard(Move, Owner);
            var result = await CardPileCmd.Add(reward, PileType.Deck, CardPilePosition.Bottom, this, false);
            if (reward.Pile == null && Owner.RunState.ContainsCard(reward)) Owner.RunState.RemoveCard(reward);
            if (!result.success || result.cardAdded.Pile != Owner.Deck || result.cardAdded.Id != Move.Id) return;
            MoveGranted = true;
            var added = result.cardAdded;
            if (LocalContext.IsMe(Owner)) SaveManager.Instance.MarkCardAsSeen(added);
            if (!Owner.DiscoveredCards.Contains(added.Id)) Owner.DiscoveredCards.Add(added.Id);
            Owner.Deck.InvokeCardAddFinished();
            CardCmd.PreviewCardPileAdd([result], 1.5f);
        }
        finally { _granting = false; }
    }
}

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class XiDi : QiLand
{
    internal override ExtensionShaZhaoCardBase Move => ModelDb.Card<XiXi>();
}

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class HuDi : QiLand
{
    internal override ExtensionShaZhaoCardBase Move => ModelDb.Card<HuAng>();
}
