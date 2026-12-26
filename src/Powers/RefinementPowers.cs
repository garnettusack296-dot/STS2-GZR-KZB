using GZR_KZB.Assets;
using GZR_KZB.Cards;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Combat.History.Entries;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Content;

namespace GZR_KZB.Powers;

public abstract class RefinementBuff : ModPowerTemplate
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override PowerAssetProfile AssetProfile => new(
        ModAssetPaths.PowerIcon(GetType().Name), ModAssetPaths.PowerIcon(GetType().Name + "_p"));
}

[RegisterPower]
public sealed class LuHuoPower : RefinementBuff { }

[RegisterPower]
public sealed class LianDaoHenPower : RefinementBuff
{
    // The engine calls these hooks for both hand previews and actual plays.
    // A mark gained after forging therefore still improves a held product.
    public override decimal ModifyDamageAdditive(Creature? target, decimal amount, ValueProp props,
        Creature? dealer, CardModel? cardSource, CardPlay? cardPlay) =>
        dealer == Owner && cardSource is ChiRenToken && props.HasFlag(ValueProp.Move) ? Refine.Marks(Owner) : 0;

    public override decimal ModifyBlockAdditive(Creature target, decimal block, ValueProp props,
        CardModel? cardSource, CardPlay? cardPlay) =>
        target == Owner && cardSource is YuYiToken && props.HasFlag(ValueProp.Move) ? Refine.Marks(Owner) : 0;
}

[RegisterPower]
public sealed class ShengLianPower : RefinementBuff
{
    // Newer Kai builds also define their own Refinement tag. Do not hard-link
    // this field: older builds and the original parent need not declare it.
    private static readonly CardTag? ParentRefinement = typeof(GuZhenRenTags).GetField("LianDao")?.GetValue(null) as CardTag?;
    private bool _used;

    public override PowerStackType StackType => PowerStackType.Single;

    public override Task AfterPlayerTurnStart(PlayerChoiceContext context, Player player)
    {
        if (player.Creature == Owner) _used = false;
        return Task.CompletedTask;
    }

    internal static bool IsRefinement(CardTag tag) => tag == ExpansionDaoTags.LianDao || tag == ParentRefinement;

    internal static bool Kindling(CardModel card)
    {
        if (card.IsDupe || card.IsClone) return false;
        // Investing a camp action in a lunar fork, or two materials in a killer
        // move, must not silently turn off the opening combo. Branches already
        // provide Heat themselves. Borrowed and created cards are screened below.
        if (card is AbstractShaZhaoCard) return true;
        if (card.Tags.Any(IsRefinement)) return false;
        if (card.Rarity == CardRarity.Basic) return true;
        if (card is RefinedGu) return true;
        if (card is not GuZhenRenCardTemplate || card is AbstractGuWuCard ||
            !Core.MainDaoResonanceSystem.IsStandardDroppableCard(card)) return false;
        var paths = GuZhenRenTagRules.GetEffectiveDaoTags(card);
        return paths.Any() && !paths.Any(IsRefinement);
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext context, CardPlay play)
    {
        if (_used || play.IsAutoPlay || !play.IsFirstInSeries || !Owner.IsAlive || play.Player.Creature != Owner ||
            play.Card.Owner != play.Player || Owner.CombatState?.CurrentSide != CombatSide.Player ||
            !Kindling(play.Card)) return;
        // Some cards generated during combat are ordinary Gu, not Token rarity.
        if (CombatManager.Instance.History.Entries.OfType<CardGeneratedEntry>().Any(e => e.Card == play.Card)) return;
        _used = true;
        Flash();
        await Refine.Add(context, play.Card, 1);
    }
}
