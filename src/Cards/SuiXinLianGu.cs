using GZR_KZB.Core;
using GZR_KZB.Powers;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using STS2RitsuLib.Interop.AutoRegistration;

namespace GZR_KZB.Cards;

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class SuiXinLianGu() : RefiningCard(3, CardType.Power, CardRarity.Rare, TargetType.Self)
{
    public override int Rank => 0;

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        if (!Owner.Creature.HasPower<SuiXinLianGuPower>())
            await PowerCmd.Apply<SuiXinLianGuPower>(context, Owner.Creature, 1, Owner.Creature, this);
    }

    protected override void OnUpgrade() => EnergyCost.UpgradeBy(-1);

    // These restrictions apply only to deliberate orders, not to normal rewards,
    // camp recipes, or the random Flame Endures pool.
    internal static bool Blacklisted(CardModel card) => card is
        Gu.ShiBaiGu or Gu.JiuYeShengJiCao or Gu.ZiLiGengShengGu or Gu.XueQiGu or Gu.ZhiXueGu
        or ChunGu or FuShangXianGu or MuYunGu;

    internal static CardModel[] Choices(Player player)
    {
        var power = player.Creature.GetPower<SuiXinLianGuPower>();
        if (power is not { DisplayAmount: > 0 }) return [];
        return CombatGuPool.Candidates(player).Where(c => !Blacklisted(c) && !power.HasOrdered(c.Id)).ToArray();
    }

    // The first item is always the actual normal product. Vital Gu are tabs,
    // not possible products. Show miscellaneous Gu without a tab directly.
    internal static async Task<CardModel> Choose(PlayerChoiceContext context, CardModel source, CardModel normal,
        SuiXinLianGuPower power)
    {
        var player = source.Owner;
        var available = Choices(player);
        if (available.Length == 0 || player.PlayerCombatState is not { } state) return normal;
        int turn = state.TurnNumber;

        // Used names remain visible but dimmed, including Immortals which are
        // no longer in the live pool. They are never valid at confirmation.
        var candidates = available.Concat(power.Previous).OrderBy(c => c.Id.Entry, StringComparer.Ordinal).ToArray();
        var tabs = Pilgrimage.Paths().Select(p => (p.Tag, Cards: candidates
                .Where(c => GuZhenRenTagRules.HasEffectiveTag(c, p.Tag)).ToArray()))
            .Where(p => p.Cards.Length != 0).ToDictionary(p => Pilgrimage.PathCard(p.Tag), p => p.Cards);
        var menu = new[] { normal }.Concat(tabs.Keys).Concat(candidates.Except(tabs.Values.SelectMany(g => g))).ToArray();

        bool CanSelect(CardModel card) => tabs.TryGetValue(card, out var group)
            ? group.Any(c => !power.HasOrdered(c.Id)) : !power.HasOrdered(card.Id);

        Task<CardModel?> Pick(IEnumerable<CardModel> cards, string key)
        {
            var prompt = new LocString("card_selection", key);
            prompt.Add("Left", power.DisplayAmount);
            return Pilgrimage.Pick(context, player, cards, new CardSelectorPrefs(prompt, 0, 1)
                { Cancelable = true, RequireManualConfirmation = true }, canSelect: CanSelect);
        }

        while (WindFlow.Live(source))
        {
            var selected = await Pick(menu, "GZR_KZB_FORGE_PATH");
            if (selected == null || selected == normal) return normal;
            if (tabs.TryGetValue(selected, out var products))
            {
                if (!WindFlow.Live(source)) return normal;
                selected = await Pick(products, "GZR_KZB_FORGE_TARGET");
                if (selected == null) continue;
            }
            // Revalidate after a synchronized selection: another trigger could
            // have created the same Immortal Gu while the grid was open.
            if (!WindFlow.Live(source) || player.PlayerCombatState != state || state.TurnNumber != turn ||
                player.Creature.GetPower<SuiXinLianGuPower>() != power) return normal;
            return Choices(player).FirstOrDefault(c => c.Id == selected.Id) ?? normal;
        }
        return normal;
    }
}
