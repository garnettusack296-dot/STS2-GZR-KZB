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

// Preview and resolution use the same unclamped total. Reading the card never rolls.
internal sealed class LuckChance(decimal chance) : DynamicVar("Chance", chance)
{
    public override void UpdateCardPreview(CardModel card, CardPreviewMode previewMode, Creature? target, bool runGlobalHooks)
    {
        // Severing a link is certain but is not a roll; Artifact can still block the debuff.
        PreviewValue = LuckRoll.GuaranteedSever(card) ? 100m : card.IsMutable && card.Owner is { } owner
            ? LuckRoll.Effective(owner, BaseValue + LuckRoll.Bonus(card)) : BaseValue;
    }
}

internal static class LuckRoll
{
    internal static int Stock(Player player) => player.Creature.GetPowerAmount<StoredLuckPower>();

    internal static async Task Gain(PlayerChoiceContext context, CardPlay play, int amount)
    {
        var body = play.Player.Creature;
        if (amount <= 0 || !body.IsAlive || body.CombatState == null || CombatManager.Instance.IsOverOrEnding) return;
        await PowerCmd.Apply<StoredLuckPower>(context, body, amount, body, play.Card);
        RefreshHand(play.Player);
    }

    internal static async Task<bool> Spend(PlayerChoiceContext context, CardPlay play, int amount)
    {
        var body = play.Player.Creature;
        if (amount <= 0 || !body.IsAlive || body.CombatState == null || CombatManager.Instance.IsOverOrEnding ||
            body.GetPower<StoredLuckPower>() is not { } luck || luck.Amount < amount) return false;
        int before = luck.Amount;
        var remaining = await PowerCmd.ModifyAmount(context, luck, -amount, body, play.Card);
        RefreshHand(play.Player);
        return before - remaining >= amount;
    }

    // Both parents clamp GetEffectiveChance at 100. Preserve their two modifiers
    // before splitting the full hundreds from the one fractional roll.
    internal static decimal Effective(Player player, decimal baseChance) => Math.Max(0m, baseChance +
        Stock(player) * (decimal)StoredLuckPower.PointsPerStack +
        (player.Creature.GetPower<YunDaoDaoHenPower>()?.ProbabilityBonus ?? 0m) +
        (player.GetRelic<Parent.Relics.HongYunQiTianGu>() != null ? 40m : 0m));

    internal static int Count(Player player, decimal baseChance) => RollTotal(player, Effective(player, baseChance));

    internal static int RollTotal(Player player, decimal total)
    {
        // One stream step even for 0/100/200, just like a normal parent roll.
        var sample = player.RunState.Rng.CombatCardSelection.NextFloat(100f);
        return (int)(total / 100m) + (sample < (float)(total % 100m) ? 1 : 0);
    }

    internal static bool GuaranteedSever(CardModel card) => card is DuanYunGu && card.IsMutable &&
        card.CombatState != null && card.Owner.Creature.HasPower<LinkedLuckPower>();

    private static bool Eligible(CardModel card) => card is (OpeningRoll or LuckRollCard) and not ElementLuckCard &&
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
            if (card is IProbabilityCard || card.Tags.Contains(GuZhenRenTags.YunDao)) Refresh(card);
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

    internal static async Task<int> Times(PlayerChoiceContext context, CardPlay play)
    {
        var card = play.Card;
        var body = play.Player.Creature;
        if (!body.IsAlive || body.CombatState is not { } combat || CombatManager.Instance.IsOverOrEnding ||
            play.Player.PlayerCombatState is not { } state || card.TargetType == TargetType.AnyEnemy &&
            (play.Target is not { IsAlive: true } target || target.CombatState != combat)) return 0;

        bool manual = Manual(play) && combat.CurrentSide == CombatSide.Player && Eligible(card);
        // Never write this bonus into Chance. On a miss the parent modifies that
        // exact var before Roll returns, so even a temporary write would corrupt it.
        var input = card.DynamicVars["Chance"].BaseValue + (manual ? Bonus(card) : 0);
        decimal total = Effective(play.Player, input);
        // Below 100 the native roll handles ZhuanYun on the exact card. Missing
        // just the extra fraction must never count as a failure or reroute it.
        int times = total >= 100m ? RollTotal(play.Player, total) :
            ProbabilitySystem.Roll(card, input + Stock(play.Player) * StoredLuckPower.PointsPerStack) ? 1 : 0;
        await Relics.WildBHooks.Rolled(context, play.Player, times);
        if (!manual)
        {
            if (card is LianYunGu) RefreshHand(play.Player);
            return times;
        }
        var bank = body.GetPower<SpareLuckPower>();
        if (times == 0) bank ??= await Bank(context, play);
        bool turnMisfortune = bank?.Settle(times > 0, state.TurnNumber) == true;
        RefreshHand(play.Player);
        if (turnMisfortune)
        {
            if (bank!.Foreseen) await Gain(context, play, 1);
            foreach (var enemy in combat.HittableEnemies.ToArray())
                if (enemy.IsAlive && body.IsAlive && !CombatManager.Instance.IsOverOrEnding)
                    await PowerCmd.Apply<WeakPower>(context, enemy, 1, body, card);
        }
        return times;
    }
}
