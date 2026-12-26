using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Combat.History.Entries;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;

namespace GZR_KZB.Cards;

public abstract partial class OpeningCard
{
    private async Task PlayMartial(PlayerChoiceContext ctx, CardPlay play)
    {
        var body = Owner.Creature;
        var target = play.Target;
        switch (this)
        {
            case StartFlurry:
            case StartStab:
                // The workshop's JianHenPower and the game's Strength apply per powered hit.
                await Strike(ctx, play, hits: 2);
                break;
            case StartCharge:
                await Strike(ctx, play);
                break;
            case StartStoneSkin:
            case StartAsh:
                await Guard(play);
                break;
            case StartIronSkin:
                await Guard(play, body.Block > 0 ? 2 : 0);
                break;
            case StartCricket:
                await Guard(play, MartialPriorCards(play).Any() ? 0 : 2);
                break;
            case StartFist:
                await Strike(ctx, play, body.Block > 0 ? 2 : 0);
                break;
            case StartBoar:
                await GiveSelf<FlexPotionPower>(ctx, 1);
                break;
            case StartEdge:
                await Strike(ctx, play);
                await Inflict<JianHenPower>(ctx, play, 1);
                break;
            case StartParry:
                var marked = CombatState!.Enemies.Any(e => e.IsAlive && e.GetPower<JianHenPower>()?.Amount > 0);
                await Guard(play, marked ? 2 : 0);
                break;
            case StartPoint:
                await Inflict<JianHenPower>(ctx, play, 1);
                await Guard(play);
                break;
            case StartFinish:
                await Strike(ctx, play, target!.CurrentHp * 2 <= target.MaxHp ? 3 : 0);
                break;
            case StartPress:
                var gainWill = target!.CurrentHp * 2 > target.MaxHp && !HasStatus<YiPower>();
                await Strike(ctx, play);
                if (gainWill) await GiveSelf<YiPower>(ctx, 1);
                break;
            case StartFocus:
                await Guard(play, HasStatus<YiPower>() ? 2 : 0);
                break;
            case StartResolve:
                await GiveSelf<YiPower>(ctx, 1);
                await Inflict<WeakPower>(ctx, play, 1);
                break;
            case StartVendetta:
                await Strike(ctx, play, MartialLostHp() ? 2 : 0);
                break;
            case StartBind:
                await Guard(play, MartialLostHp() ? 2 : 0);
                break;
            case StartPrick:
                if (body.CurrentHp > 1)
                {
                    await CreatureCmd.Damage(ctx, body, 1, ValueProp.Unblockable | ValueProp.Unpowered, this, play);
                    if (!body.IsAlive) return;
                    await DrawOne(ctx);
                }
                await Guard(play);
                break;
            case StartIgnite:
                var burning = target!.GetPower<FenShaoPower>()?.Amount > 0;
                await Strike(ctx, play, burning ? 2 : 0);
                if (!burning) await Inflict<FenShaoPower>(ctx, play, 1);
                break;
            case StartStoke:
                var stoked = target!.GetPower<FenShaoPower>()?.Amount > 0;
                await Strike(ctx, play);
                if (stoked) await FixedBlock(play, 2);
                break;
            case StartCharcoal:
                await Inflict<FenShaoPower>(ctx, play, 1);
                if (IsUpgraded) await Guard(play);
                break;
            case StartRetort:
                var afterSkill = MartialPriorCards(play).LastOrDefault()?.Type == CardType.Skill;
                await Strike(ctx, play);
                if (afterSkill) await GiveSelf<NianPower>(ctx, 1);
                break;
            case StartThink:
                var afterAttack = MartialPriorCards(play).LastOrDefault()?.Type == CardType.Attack;
                await Guard(play);
                if (afterAttack) await GiveSelf<NianPower>(ctx, 1);
                break;
            case StartRecall:
                await GiveSelf<NianPower>(ctx, 1);
                await MartialRetrieve(ctx, PileType.Discard.GetPile(Owner).Cards.LastOrDefault(c =>
                    c.Rarity == CardRarity.Basic && c.Type == CardType.Attack && c.EnergyCost.Canonical == 1));
                break;
            case StartClaw:
                await Strike(ctx, play, MartialPriorCards(play).Any(MartialOtherPath) ? 2 : 0);
                break;
            case StartScale:
                await Guard(play, MartialPriorCards(play).Any(MartialOtherPath) ? 2 : 0);
                break;
            case StartShift:
                await Guard(play);
                await MartialRetrieve(ctx, PileType.Draw.GetPile(Owner).Cards.FirstOrDefault(c =>
                    c.Rarity == CardRarity.Basic && MartialOtherPath(c)));
                break;
            default:
                throw new InvalidOperationException($"Unknown martial opening card: {Id}");
        }
    }

    // OnPlay runs after CardPlayStarted. Stop at this play, not this card: a replay or
    // a card returned from discard can legitimately be its own predecessor.
    private IEnumerable<CardModel> MartialPriorCards(CardPlay current) => CombatManager.Instance.History.CardPlaysStarted
        .TakeWhile(e => e.CardPlay != current)
        .Where(e => e.Actor == Owner.Creature && e.HappenedThisTurn(CombatState))
        .Select(e => e.CardPlay.Card);

    private bool MartialLostHp() => CombatManager.Instance.History.Entries.OfType<DamageReceivedEntry>()
        .Any(e => e.Receiver == Owner.Creature && e.HappenedThisTurn(CombatState) && e.Result.UnblockedDamage > 0);

    private static bool MartialOtherPath(CardModel card)
    {
        var paths = GuZhenRenTagRules.GetEffectiveDaoTags(card);
        return paths.Any() && !paths.Contains(GuZhenRenTags.BianHuaDao);
    }

    private async Task MartialRetrieve(PlayerChoiceContext ctx, CardModel? card)
    {
        if (card == null) await DrawOne(ctx);
        else await CardPileCmd.Add(card, PileType.Hand);
    }

    // CardCmd.Exhaust first moves the card, then dispatches AfterCardExhausted. Only
    // the pile-change hook knows where it came from; a played opener leaves Play, not Hand.
    private bool _martialExhaustedFromHand;

    public override Task AfterCardChangedPiles(CardModel card, PileType oldPileType, AbstractModel? clonedBy)
    {
        if (card == this && this is StartAsh or StartCharcoal)
            _martialExhaustedFromHand = oldPileType == PileType.Hand && Pile?.Type == PileType.Exhaust;
        return Task.CompletedTask;
    }

    public override async Task AfterCardExhausted(PlayerChoiceContext choiceContext, CardModel card, bool causedByEthereal)
    {
        if (card != this || !_martialExhaustedFromHand) return;
        _martialExhaustedFromHand = false;

        // Hook pushes this listener on top of the source. Never infer the burner
        // from the previous play: a relic, Ethereal or a different card may exhaust us.
        if (causedByEthereal || choiceContext.ModelStack?.ElementAtOrDefault(1) is not CardModel source ||
            source == this || source.Owner != Owner || !Owner.Creature.IsAlive) return;

        if (this is StartAsh)
        {
            await CreatureCmd.GainBlock(Owner.Creature, 4, ValueProp.Unpowered, null);
        }
        else if (this is StartCharcoal && source is HuoGu)
        {
            if (source.CurrentTarget is { IsAlive: true } enemy)
                await PowerCmd.Apply<FenShaoPower>(choiceContext, enemy, 1, Owner.Creature, this);
            if (IsUpgraded) await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, null);
        }
    }
}
