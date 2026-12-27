using GZR_KZB.Powers;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Nodes.Cards;

namespace GZR_KZB.Cards;

// Only the eight opt-in rolls use this var. The parent still owns all other
// modifiers, clamping, the single RNG draw, and the per-card failure callback.
internal sealed class LuckChance(decimal chance) : DynamicVar("Chance", chance)
{
    public override void UpdateCardPreview(CardModel card, CardPreviewMode previewMode, Creature? target, bool runGlobalHooks)
    {
        // Severing a link is certain but is not a roll; Artifact can still block the debuff.
        PreviewValue = LuckRoll.GuaranteedSever(card) ? 100m :
            ProbabilitySystem.GetEffectiveChance(card, BaseValue + LuckRoll.Bonus(card));
    }
}

internal static class LuckRoll
{
    internal static bool GuaranteedSever(CardModel card) => card is DuanYunGu && card.IsMutable &&
        card.CombatState != null && card.Owner.Creature.HasPower<LinkedLuckPower>();

    private static bool Eligible(CardModel card) => card is (OpeningRoll or LuckRollCard) &&
        card.IsMutable && card.CombatState != null && !card.IsClone && !card.IsDupe && !GuaranteedSever(card);

    internal static int Bonus(CardModel card) => Eligible(card)
        ? SpareLuckPower.PointsPerStack * (card.Owner.Creature.GetPower<SpareLuckPower>()?.DisplayAmount ?? 0) : 0;

    private static bool Manual(CardPlay play) => !play.IsAutoPlay && play.IsFirstInSeries &&
        !play.Card.IsClone && !play.Card.IsDupe && play.Card.Owner == play.Player;

    private static void Refresh(CardModel card) =>
        NCard.FindOnTable(card)?.UpdateVisuals(PileType.Hand, CardPreviewMode.Normal);

    internal static void RefreshHand(Player player)
    {
        if (player.PlayerCombatState is not { } state) return;
        foreach (var card in state.Hand.Cards)
            if (card is OpeningRoll or LuckRollCard) Refresh(card);
    }

    internal static void Guide(CardPlay play)
    {
        if (!Manual(play) || play.Player.PlayerCombatState is not { } state) return;
        var next = state.Hand.Cards.FirstOrDefault(c => Eligible(c) &&
            (c is not ChaYunGu || !state.DrawPile.IsEmpty || !state.DiscardPile.IsEmpty));
        if (next == null) return;
        ((IProbabilityCard)next).IncreaseBaseChance(10);
        Refresh(next);
    }

    private static async Task<SpareLuckPower?> Bank(PlayerChoiceContext context, CardPlay play)
    {
        var body = play.Player.Creature;
        if (!body.IsAlive || body.CombatState == null || CombatManager.Instance.IsOverOrEnding) return null;
        return body.GetPower<SpareLuckPower>() ?? await PowerCmd.Apply<SpareLuckPower>(context, body, 1, body, play.Card);
    }

    internal static async Task Foresee(PlayerChoiceContext context, CardPlay play)
    {
        if (await Bank(context, play) is { } bank) bank.Foreseen = true;
    }

    internal static async Task<bool> Try(PlayerChoiceContext context, CardPlay play)
    {
        var card = play.Card;
        var body = play.Player.Creature;
        if (!body.IsAlive || body.CombatState is not { } combat || CombatManager.Instance.IsOverOrEnding ||
            play.Player.PlayerCombatState is not { } state || card.TargetType == TargetType.AnyEnemy &&
            (play.Target is not { IsAlive: true } target || target.CombatState != combat)) return false;

        bool manual = Manual(play) && combat.CurrentSide == CombatSide.Player && Eligible(card);
        // Never write this bonus into Chance. On a miss the parent modifies that
        // exact var before Roll returns, so even a temporary write would corrupt it.
        var input = card.DynamicVars["Chance"].BaseValue + (manual ? Bonus(card) : 0);
        bool won = ProbabilitySystem.Roll(card, input);
        if (!manual)
        {
            if (card is LianYunGu) RefreshHand(play.Player);
            return won;
        }
        var bank = body.GetPower<SpareLuckPower>();
        if (!won) bank ??= await Bank(context, play);
        bool turnMisfortune = bank?.Settle(won, state.TurnNumber) == true;
        RefreshHand(play.Player);
        if (turnMisfortune)
            foreach (var enemy in combat.HittableEnemies.ToArray())
                if (enemy.IsAlive && body.IsAlive && !CombatManager.Instance.IsOverOrEnding)
                    await PowerCmd.Apply<WeakPower>(context, enemy, 1, body, card);
        return won;
    }
}
