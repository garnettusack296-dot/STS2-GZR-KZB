using GZR_KZB.Cards;
using GZR_KZB.Powers;
using GZR_KZB.Shazhao;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;

namespace GZR_KZB.Core;

// Append only: existing values are part of the recorded direct-aim action.
internal enum UnravelKind { Self, Enemy, Intent, Purge, Upgrade, Draw, Discard, Exhaust, QiHeal, QiStrike }

// Identities are resolved per peer. The quoted price is only a ceiling, not an override.
internal sealed record UnravelTarget(UnravelKind Kind, Creature? Unit = null, CardModel? Item = null)
{
    internal int Tier => Kind switch
    {
        UnravelKind.Purge or UnravelKind.Upgrade or UnravelKind.Discard => 1,
        UnravelKind.Draw or UnravelKind.Self => 2,
        UnravelKind.QiHeal => 4,
        UnravelKind.QiStrike => 0,
        _ => 3
    };

    internal PileType? From => Kind switch
    {
        UnravelKind.Draw => PileType.Draw,
        UnravelKind.Discard => PileType.Discard,
        UnravelKind.Exhaust => PileType.Exhaust,
        _ => null
    };
}

internal static class UnravelRules
{
    internal const int Strike = 24;
    internal static bool Spell(CardModel? card) => card is JieXianGu or QianJie or SanQiGuiLai or ThreeQiForm;
    internal static bool Harmful(CardModel card) => card.Type is CardType.Status or CardType.Curse;
    internal static bool Trainable(CardModel card) => card.IsUpgradable && card is not AbstractBenMingGuCard && !Harmful(card);
    internal static bool Recoverable(CardModel card) => card is not QianJie;

    // Positive and negative Strength use the same class. Respect the current sign.
    // A monster's phase controller, identity, trial and delayed accounting are not dispellable buffs.
    private static readonly System.Reflection.PropertyInfo? Visibility = HarmonyLib.AccessTools.Property(typeof(PowerModel), "IsVisibleInternal");
    private static bool VisibleForTarget(PowerModel power) => power.Target is { IsEnemy: false }
        ? Visibility?.GetValue(power) is true : power.IsVisible;

    internal static bool CanDispel(PowerModel power, bool self)
    {
        // IsVisible varies by client for player-targeted effects. Always evaluate visibility
        // for the same target on every peer; no local-player decisions in the candidate list.
        if (!VisibleForTarget(power) || power.ShouldStopCombatFromEnding() || !power.ShouldOwnerDeathTriggerFatal() ||
            power.TypeForCurrentAmount != (self ? PowerType.Debuff : PowerType.Buff) ||
            power is PlayerTribulationPower or CourtWardPower or FateClockPower or QianJieSealPower) return false;
        var name = power.GetType().Name;
        if (name is "JiuLongWenHuShenPower" or "LongYuShangBinPower" or "SanQiGuiLaiPower" or "YouLongPower"
            or "YongShengPower" or "XianQiaoBengKuiPower" or "TemporaryStrengthPower" or "TemporaryDexterityPower"
            or "TemporaryFocusPower" or "TemporaryThornsPower" or "FlexPotionPower" or "SpeedPotionPower"
            or "MinionPower" or "SurroundedPower" or "BackAttackLeftPower" or "BackAttackRightPower"
            or "ShacklingPotionPower" or "DarkShacklesPower" or "PiercingWailPower") return false;
        if (TribulationBalance.IsTrialEffect(power)) return false;
        if (self) return true;
        // Opt ordinary bonuses in; an unfamiliar boss power may drive a phase or a revive.
        return name is "StrengthPower" or "DexterityPower" or "ThornsPower" or "RegenPower" or "RitualPower"
            or "ArtifactPower" or "VigorPower" or "IntangiblePower" or "PlatingPower" or "BarricadePower"
            or "BufferPower" or "DoubleDamagePower" or "BlockNextTurnPower" or "BlurPower" or "EnragePower"
            or "CurlUpPower" or "MetallicizePower" or "FuryPower" or "SharpHidePower" or "RegenerationPower"
            or "HardenedShellPower" or "FlameBarrierPower" or "RagePower" or "DemonFormPower" or "FocusPower";
    }

    internal static bool Live(CardModel source) => Spell(source) && source.IsMutable && source.Owner.Creature.IsAlive &&
        source.Owner.PlayerCombatState != null && source.Owner.Creature.CombatState is { CurrentSide: CombatSide.Player } &&
        CombatManager.Instance.IsInProgress && !CombatManager.Instance.IsOverOrEnding;

    internal static IEnumerable<UnravelTarget> Options(CardModel source)
    {
        if (!Live(source)) yield break;
        var owner = source.Owner;
        var me = owner.Creature;
        if (source is SanQiGuiLai or ThreeQiForm)
        {
            bool main = source is SanQiGuiLai;
            if (main && ThreeQiEffects.IsSealed(owner)) yield break;
            foreach (var target in QiAction.Targets(owner))
                yield return new(main ? UnravelKind.Enemy : UnravelKind.QiStrike, target);
            if (main) yield return new(UnravelKind.QiHeal, me);
            else foreach (var ally in me.CombatState!.PlayerCreatures)
                if (ally.IsHittable && ally.CombatId != null) yield return new(UnravelKind.QiStrike, ally);
            yield break;
        }
        var hand = owner.PlayerCombatState!.Hand;
        bool full = source is QianJie;
        if (me.Powers.Any(p => CanDispel(p, true)) || full && hand.Cards.Any(Harmful))
            yield return new(UnravelKind.Self, me);
        foreach (var enemy in me.CombatState!.HittableEnemies)
        {
            if (!enemy.IsAlive || !enemy.IsEnemy || enemy.CombatId == null) continue;
            if (full || enemy.Powers.Any(p => CanDispel(p, false))) yield return new(UnravelKind.Enemy, enemy);
            if (full && QianJieSealPower.Read(enemy) != CounterIntent.None) yield return new(UnravelKind.Intent, enemy);
        }
        if (!full) yield break;
        foreach (var card in hand.Cards)
        {
            if (card == source || card.Owner != owner) continue;
            if (Harmful(card)) yield return new(UnravelKind.Purge, Item: card);
            else if (Trainable(card)) yield return new(UnravelKind.Upgrade, Item: card);
        }
        // The cast itself frees one space before resolving, including at a full hand.
        if (hand.Cards.Count - (source.Pile == hand ? 1 : 0) >= CardPile.MaxCardsInHand) yield break;
        foreach (var kind in new[] { UnravelKind.Draw, UnravelKind.Discard, UnravelKind.Exhaust })
        {
            var target = new UnravelTarget(kind);
            if (target.From!.Value.GetPile(owner).Cards.Any(Recoverable)) yield return target;
        }
    }

    internal static async Task<UnravelTarget?> PickCard(PlayerChoiceContext context, Player player, UnravelTarget aim)
    {
        if (aim.From is not { } from) return aim;
        var pile = from.GetPile(player);
        var prefs = new CardSelectorPrefs(new LocString("card_selection", "GZR_KZB_UNRAVEL_PICK"), 0, 1)
            { RequireManualConfirmation = true, Cancelable = true };
        var card = (await CardSelectCmd.FromCombatPile(context, pile, player, prefs, Recoverable)).FirstOrDefault();
        return card != null && card.Owner == player && card.Pile == pile && Recoverable(card) ? aim with { Item = card } : null;
    }

    internal static bool Valid(CardModel source, UnravelTarget aim)
    {
        var key = aim.From == null ? aim : aim with { Item = null };
        return Options(source).Contains(key) && (aim.From is not { } from ||
            aim.Item != null && aim.Item.Owner == source.Owner && aim.Item.Pile == from.GetPile(source.Owner) && Recoverable(aim.Item));
    }

    internal static async Task Apply(PlayerChoiceContext context, CardPlay play, UnravelTarget aim)
    {
        var source = play.Card;
        if (!Valid(source, aim)) return;
        var me = play.Player.Creature;
        switch (aim.Kind)
        {
            case UnravelKind.Self:
            case UnravelKind.Enemy:
                var unit = aim.Unit!;
                foreach (var p in unit.Powers.Where(p => CanDispel(p, unit == me)).ToArray())
                    if (unit.IsAlive && unit.Powers.Contains(p) && CanDispel(p, unit == me)) await PowerCmd.Remove(p);
                if (source is not QianJie || !unit.IsAlive || !me.IsAlive) break;
                if (unit == me)
                {
                    var bad = PileType.Hand.GetPile(play.Player).Cards.Where(Harmful).ToArray();
                    if (bad.Length > 0) await CardPileCmd.RemoveFromCombat(bad);
                    break;
                }
                if (unit.Block > 0) await CreatureCmd.LoseBlock(context, unit, unit.Block, me);
                if (unit.IsHittable && unit.IsAlive && me.IsAlive && !CombatManager.Instance.IsOverOrEnding)
                    await DamageCmd.Attack(Strike).FromCard(source, play).Targeting(unit).Execute(context);
                break;
            case UnravelKind.Intent:
                await QianJieSealPower.Counter(context, play, aim.Unit!);
                break;
            case UnravelKind.Purge:
                await CardPileCmd.RemoveFromCombat(aim.Item!);
                break;
            case UnravelKind.Upgrade:
                CardCmd.Upgrade(aim.Item!);
                break;
            default:
                await CardPileCmd.Add(aim.Item!, PileType.Hand);
                break;
        }
    }
}
