using GZR_KZB.Assets;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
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

public abstract class LightMoveBuff : ModPowerTemplate
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;
    public override PowerAssetProfile AssetProfile => new(
        ModAssetPaths.PowerIcon(GetType().Name), ModAssetPaths.PowerIcon(GetType().Name + "_p"));

    public override bool TryModifyPowerAmountReceived(PowerModel power, Creature target, decimal amount,
        Creature? applier, out decimal modifiedAmount)
    {
        var duplicate = target == Owner && power.GetType() == GetType() && amount > 0;
        modifiedAmount = duplicate ? 0m : amount;
        return duplicate;
    }
}

[RegisterPower]
public sealed class RainbowReturnPower : LightMoveBuff
{
    private CardModel? _lastAttack;

    public override Task AfterPlayerTurnStart(PlayerChoiceContext context, Player player)
    {
        if (player.Creature == Owner) _lastAttack = null;
        return Task.CompletedTask;
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext context, CardPlay play)
    {
        if (play.Player.Creature != Owner || play.IsAutoPlay || !play.IsFirstInSeries || play.Card.IsClone ||
            play.Card.IsDupe || !Owner.IsAlive || Owner.CombatState?.CurrentSide != CombatSide.Player ||
            CombatManager.Instance.IsOverOrEnding || play.Player.PlayerCombatState is not { } state) return;

        // Consume the previous link before any pile hooks run, even when the return fails.
        var previous = _lastAttack;
        _lastAttack = play.Card.Type == CardType.Attack && GuZhenRenTagRules.HasEffectiveTag(play.Card, GuZhenRenTags.GuangDao)
            ? play.Card : null;
        if (play.Card.Type != CardType.Skill || previous == null || state.Hand.Cards.Count >= CardPile.MaxCardsInHand ||
            !state.DiscardPile.Cards.Any(card => ReferenceEquals(card, previous))) return;

        Flash();
        await CardPileCmd.Add(previous, PileType.Hand);
    }
}

[RegisterPower]
public sealed class PrismaticPower : LightMoveBuff
{
    private static bool OffPathAttack(CardModel? card) => card is { Type: CardType.Attack } &&
        !GuZhenRenTagRules.HasEffectiveTag(card, GuZhenRenTags.GuangDao);

    // Hand previews have no CardPlay. Do not grant a Light tag: Shining's native
    // multiplier also includes Light Dao Marks, which must stay exclusive to Light.
    public override decimal ModifyDamageMultiplicative(Creature? target, decimal amount, ValueProp props,
        Creature? dealer, CardModel? cardSource, CardPlay? cardPlay) =>
        dealer == Owner && props.IsPoweredAttack() && OffPathAttack(cardSource)
            ? 1m + 0.5m * Owner.GetPowerAmount<Parent.Powers.ShanYaoPower>() : 1m;

    public override async Task AfterCardPlayed(PlayerChoiceContext context, CardPlay play)
    {
        if (play.Card.Owner.Creature != Owner || !OffPathAttack(play.Card) ||
            Owner.GetPower<Parent.Powers.ShanYaoPower>() is not { } shining || Owner.HasPower<Parent.Powers.TaiChuGuangPower>()) return;

        if (Owner.GetPower<Parent.Powers.RiGuangPower>() is { Amount: > 0 } sunlight)
            await PowerCmd.Decrement(sunlight);
        else
            await PowerCmd.Remove(shining);
    }
}
