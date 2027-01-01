using GZR_KZB.Cards;
using GZR_KZB.Core;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves.Runs;
using STS2RitsuLib.Interop.AutoRegistration;

namespace GZR_KZB.Relics;

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class AscensionSeal : ExtensionRelicBase
{
    public override RelicRarity Rarity => RelicRarity.Event;
    public override bool IsAllowedInShops => false;
    protected override bool IsAllowedInternal(IRunState runState) => false;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new PathVar()];

    [SavedProperty] public bool InquiryPending { get; set; }
    [SavedProperty] public bool QiLandPending { get; set; }
    [SavedProperty] public string SecondaryPath { get; set; } = "";

    private sealed class PathVar() : DynamicVar("ChosenPath", 0)
    {
        public override string ToString()
        {
            if (_owner is not AscensionSeal { IsMutable: true, SecondaryPath.Length: > 0 } seal) return "";
            var name = Pilgrimage.PathName(seal.SecondaryPath);
            return name.Length == 0 ? "" : $"\n[gold]{ModelDb.Card<InquiryBranch>().Title} · {name}[/gold]";
        }
    }

    private int _creditedTurn;
    private bool _asked;

    private bool Active => !IsMelted && Owner.GetRelic<AscensionSeal>() == this && Pilgrimage.Solo(Owner) &&
        Pilgrimage.Rank(Owner) >= 6 && Owner.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding &&
        Owner.Creature.CombatState?.CurrentSide == CombatSide.Player;

    public override Task BeforeCombatStart()
    {
        _creditedTurn = 0;
        _asked = false;
        return Task.CompletedTask;
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext context, CardPlay play)
    {
        var card = play.Card;
        if (play.Player != Owner || card.Owner != Owner || play.IsAutoPlay || !play.IsFirstInSeries ||
            card.IsClone || card.IsDupe || card.DeckVersion is not { } original || original.Id != card.Id ||
            original.Pile != Owner.Deck || card is not (AbstractBenMingGuCard or AbstractShaZhaoCard or
                GuZhenRenCardTemplate { Rank: >= 6, Rarity: not CardRarity.Token } and not AbstractGuWuCard and not AbstractXuYingCard) ||
            Owner.PlayerCombatState is not { } state || state.TurnNumber == _creditedTurn || !Active) return;
        _creditedTurn = state.TurnNumber;
        Flash();
        if (play.Resources.EnergySpent >= 1) await PlayerCmd.GainEnergy(1, Owner);
        else await CardPileCmd.Draw(context, 1, Owner);
    }

    internal bool CanInquire => InquiryPending && Owner.PlayerCombatState?.TurnNumber == 1 && Active;
    internal bool CanClaimQiLand => QiLandPending && !InquiryPending && Owner.PlayerCombatState?.TurnNumber == 1 &&
        Active && QiInheritance.HasVital(Owner);

    public override async Task AfterPlayerTurnStartLate(PlayerChoiceContext context, Player player)
    {
        // Victory has no interactive context. Wait for the synchronized opening;
        // cancelling at ANY depth leaves the choice pending for the next fight.
        if (player != Owner || _asked || !(CanInquire || CanClaimQiLand)) return;
        _asked = true;
        if (CanInquire) await Ascension.Inquire(context, this);
        // The two claims persist independently: closing this second picker must
        // not repeat a completed Inquiry or forfeit the chosen secondary path.
        if (CanClaimQiLand) await QiInheritance.Choose(context, this);
    }

    internal void CompleteInquiry(string path)
    {
        InquiryPending = false;
        SecondaryPath = path;
        InvokeDisplayAmountChanged();
        Flash();
    }
}
