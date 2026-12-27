using GZR_KZB.Powers;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Combat.History.Entries;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;

namespace GZR_KZB.Cards;

public abstract partial class OpeningCard
{
    private async Task PlayPaths(PlayerChoiceContext ctx, CardPlay play)
    {
        var body = Owner.Creature;
        var hand = PileType.Hand.GetPile(Owner).Cards;
        switch (this)
        {
            case StartBeam:
                // Shining multiplies powered Light attacks and consumes itself after play.
                await Strike(ctx, play, HasStatus<ShanYaoPower>() ? 1 : 0);
                break;
            case StartPrism:
                var shining = HasStatus<ShanYaoPower>();
                await Guard(play);
                if (shining) await DrawOne(ctx);
                break;

            case StartRivet:
                await Strike(ctx, play, body.Block >= 15 ? 4 : body.Block >= 5 ? 2 : 0);
                break;
            case StartAssay:
                var stripped = await MetalForge.Sunder(ctx, play, play.Target!, 4);
                if (MetalForge.CanStrike(play)) await Strike(ctx, play, stripped > 0 ? 2 : 0);
                break;
            case StartLining:
                await Guard(play);
                await MetalForge.Forge(ctx, play);
                break;

            case StartBranch:
                await Strike(ctx, play, OtherInHandPath(GuZhenRenTags.MuDao) ? 1 : 0);
                break;
            case StartRoot:
            case StartSprout:
                var spring = this is StartSprout && HasStatus<HuiChunPower>();
                await Guard(play);
                await GiveSelf<BlockNextTurnPower>(ctx, 2);
                if (spring) await DrawOne(ctx);
                break;
            case StartBud:
                await Guard(play);
                await GiveSelf<DrawCardsNextTurnPower>(ctx, 1);
                break;

            case StartRammer:
                var retained = _retainedTurnPath > 0 && _retainedTurnPath == Owner.PlayerCombatState?.TurnNumber;
                await Strike(ctx, play, retained ? 3 : 0);
                break;
            case StartRock:
                var fortified = HasStatus<JiTuPower>();
                await Strike(ctx, play, fortified ? 1 : 0);
                if (fortified) await GiveSelf<JiTuPower>(ctx, 2);
                break;
            case StartBank:
            case StartPit:
                await Guard(play, this is StartBank && body.Block == 0 ? 3 : 0);
                await GiveSelf<JiTuPower>(ctx, 2);
                if (this is StartPit) await EarthGuard.Start(ctx, this);
                break;

            case StartGust:
                var drew = CombatManager.Instance.History.Entries.OfType<CardDrawnEntry>()
                    .Any(e => e.Actor == body && !e.FromHandDraw && e.HappenedThisTurn(CombatState));
                await Strike(ctx, play, WindFlow.Discarded(this) ? 3 : drew ? 1 : 0);
                break;
            case StartForest:
                await Guard(play);
                await DrawOne(ctx);
                break;
            case StartTailwind:
                await WindFlow.Start(ctx, this);
                await WindFlow.Cycle(ctx, this, 1);
                if (WindFlow.Live(this)) await Guard(play);
                break;

            case StartToss:
                await Strike(ctx, play, BoneArms.Holding(this) ? 3 : OtherInHandPath(GuZhenRenTags.GuDao) ? 1 : 0);
                break;
            case StartSpike:
                await Strike(ctx, play, BoneArms.Holding(this) ? 4 : HasStatus<ThornsPower>() ? 2 : 0);
                break;
            case StartRibs:
                await BoneArms.Equip(ctx, this);
                await Guard(play);
                await GiveSelf<StartRibsPower>(ctx, 1);
                break;
            case StartBamboo:
                await RetrievePath(ctx, c => c is not BoneVolley && c.Rarity == CardRarity.Basic &&
                    GuZhenRenTagRules.HasEffectiveTag(c, GuZhenRenTags.GuDao));
                if (IsUpgraded) await Guard(play);
                BoneArms.Hone(this);
                break;

            case StartCarve:
                var bitter = hand.Any(c => c is ChiKu or ChiKui);
                await Strike(ctx, play);
                if (bitter) await FixedBlock(play, 2);
                break;
            case StartChew:
                await Guard(play, OtherInHandPath(GuZhenRenTags.ShiDao) ? 2 : 0);
                break;
            case StartBrew:
                await GiveSelf<VigorPower>(ctx, DynamicVars["Vigor"].IntValue);
                break;

            case StartPurse:
                var taken = await StealBlock(ctx, play);
                await Strike(ctx, play);
                if (taken == 0) await Theft.TakeStrength(ctx, play, 1, temporary: true);
                break;
            case StartExploit:
                await Strike(ctx, play, Theft.Holding(this) ? 4 : ExposedPath(play.Target!) ? 2 : 0);
                break;
            case StartHide:
                await Guard(play, Theft.Holding(this) ? 4 : CombatState!.Enemies.Any(ExposedPath) ? 2 : 0);
                break;
            case StartDust:
                await Theft.Snatch(ctx, play);
                await Inflict<WeakPower>(ctx, play, 1);
                if (IsUpgraded) await Guard(play);
                break;

            case StartDrawLot:
                await Strike(ctx, play);
                if (play.Target is { IsAlive: true } enemy && await LuckRoll.Try(ctx, play))
                    await CreatureCmd.Damage(ctx, enemy, 4, ValueProp.Unpowered, this, play);
                break;
            case StartTakeLot:
                await Strike(ctx, play);
                await DrawOne(ctx);
                break;
            case StartSmallBet:
                await Guard(play);
                if (await LuckRoll.Try(ctx, play)) await FixedBlock(play, 4);
                break;
            case StartFortune:
                await Guard(play);
                LuckRoll.Guide(play);
                if (!PileType.Draw.GetPile(Owner).IsEmpty && !HasStatus<StartFortunePower>())
                    await GiveSelf<StartFortunePower>(ctx, 1);
                if (body.GetPower<StartFortunePower>()?.TopCardPath is { } revealed) CardCmd.Preview(revealed);
                break;

            case StartSquare:
                await Strike(ctx, play, RulePathCard.HasCompass(this) ? 2 : 0);
                break;
            case StartCircle:
                await Guard(play, RulePathCard.HasSquare(this) ? 2 : 0);
                break;
            case StartStraighten:
                await RetrievePath(ctx, c => c is StartCircle || c.Rarity == CardRarity.Basic && c.Type == CardType.Attack);
                if (IsUpgraded) await Guard(play);
                break;

            case StartHatch:
                var spent = PileType.Exhaust.GetPile(Owner).Cards.Any(c =>
                    GuZhenRenTagRules.HasEffectiveTag(c, GuZhenRenTags.GuChongDao));
                await Strike(ctx, play, spent ? 2 : 0);
                break;
            case StartHone:
                await Strike(ctx, play);
                break;
            case StartCocoon:
                await Guard(play, hand.Any(c => c != this && c.IsUpgraded) ? 2 : 0);
                break;
            case StartRelic:
                await Guard(play);
                var attack = hand.FirstOrDefault(c => c.Rarity == CardRarity.Basic && c.Type == CardType.Attack && c.IsUpgradable);
                if (attack != null) CardCmd.Upgrade(attack);
                break;
            default:
                throw new InvalidOperationException($"Unknown path opening card: {Id}");
        }
    }

    private bool OtherInHandPath(CardTag tag) => PileType.Hand.GetPile(Owner).Cards
        .Any(c => c != this && GuZhenRenTagRules.HasEffectiveTag(c, tag));

    private static bool ExposedPath(Creature enemy) => enemy.IsAlive &&
        (enemy.GetPower<WeakPower>() is { Amount: > 0 } || enemy.GetPower<VulnerablePower>() is { Amount: > 0 });

    private async Task RetrievePath(PlayerChoiceContext ctx, Func<CardModel, bool> matches)
    {
        var card = PileType.Discard.GetPile(Owner).Cards.LastOrDefault(matches);
        if (card != null) await CardPileCmd.Add(card, PileType.Hand);
        else await DrawOne(ctx);
    }

    private int _retainedTurnPath;

    // Match Stand Firm's snapshot even if the old Block is spent before this card is played.
    public override Task AfterBlockCleared(Creature creature)
    {
        if (this is StartRammer && creature == Owner.Creature && Owner.PlayerCombatState is { TurnNumber: > 1 } turn)
            _retainedTurnPath = EarthGuard.KeptBlock(creature) ? turn.TurnNumber : 0;
        return base.AfterBlockCleared(creature);
    }
}
