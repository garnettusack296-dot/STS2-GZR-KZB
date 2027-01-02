using GZR_KZB.Powers;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;

namespace GZR_KZB.Cards;

// All three resources (including the once-per-turn trigger) live on the combat
// creature, never on the run, the deck card, or a process-wide player table.
internal static class Refine
{
    private const int Threshold = 3;
    private const int MarkLimit = 5;

    public static int Heat(Creature body) => Math.Clamp(body.GetPower<LuHuoPower>()?.Amount ?? 0, 0, Threshold);
    public static int Marks(Creature body) => Math.Clamp(body.GetPower<LianDaoHenPower>()?.Amount ?? 0, 0, MarkLimit);

    private static Creature? Furnace(CardModel source)
    {
        if (!source.IsMutable || source is RefinementToken || CombatManager.Instance.IsOverOrEnding) return null;
        // A card can leave the play pile before an after-play hook runs. Check
        // membership in this combat rather than assuming a particular pile.
        var body = source.Owner?.Creature;
        return body is { IsAlive: true, CombatState: { } combat } && combat.ContainsCard(source) ? body : null;
    }

    public static async Task Mark(PlayerChoiceContext context, CardModel source, int amount)
    {
        if (amount <= 0 || Furnace(source) is not { } body) return;
        int gain = Math.Min(amount, MarkLimit - Marks(body));
        if (gain > 0) await PowerCmd.Apply<LianDaoHenPower>(context, body, gain, body, source);
    }

    public static async Task Add(PlayerChoiceContext context, CardModel source, int amount)
    {
        if (amount <= 0 || Furnace(source) is not { } body || body.CombatState is not { } combat) return;
        var owner = source.Owner;
        // Fill one furnace at a time: 2 + 3 pays for one product and leaves 2.
        // Spend before creating the card, so generation hooks cannot spend it again.
        while (amount > 0 && Furnace(source) == body && body.CombatState == combat)
        {
            int gain = Math.Min(amount, Threshold - Heat(body));
            if (gain <= 0) return;
            await PowerCmd.Apply<LuHuoPower>(context, body, gain, body, source);
            amount -= gain;
            if (body.GetPower<LuHuoPower>() is not { Amount: >= Threshold } fire) return;
            int before = fire.Amount;
            int left = await PowerCmd.ModifyAmount(context, fire, -Threshold, body, source);
            if (before - left < Threshold || Furnace(source) != body || body.CombatState != combat) return;
            // Credit the ember through the existing loop so overflow can complete another furnace.
            if (owner.GetRelic<Relics.HairyManBellows>()?.KeepEmber() == true) amount++;
            bool twin = owner.GetRelic<Relics.LongHairLid>()?.SecondProduct() == true;

            CardModel model = source.Type == CardType.Attack ? ModelDb.Card<ChiRenToken>() : ModelDb.Card<YuYiToken>();
            if (body.GetPower<SuiXinLianGuPower>() is { DisplayAmount: > 0 } power)
            {
                var choice = await SuiXinLianGu.Choose(context, source, model, power);
                if (Furnace(source) != body || body.CombatState != combat) return;
                // Commit before generation callbacks can open another furnace.
                if (choice != model && body.GetPower<SuiXinLianGuPower>() == power && power.TryOrder(choice))
                    model = choice;
            }
            var product = combat.CreateCard(model, owner);
            // Native generation records the creator and redirects a full hand to Discard.
            await CardPileCmd.AddGeneratedCardToCombat(product, PileType.Hand, owner);
            if (twin && Furnace(source) == body && body.CombatState == combat)
            {
                // A custom recipe keeps its selected product and receives the missing basic token(s).
                if (product is not ChiRenToken) await CardPileCmd.AddGeneratedCardToCombat(combat.CreateCard<ChiRenToken>(owner), PileType.Hand, owner);
                if (product is not YuYiToken && Furnace(source) == body) await CardPileCmd.AddGeneratedCardToCombat(combat.CreateCard<YuYiToken>(owner), PileType.Hand, owner);
            }
        }
    }
}
