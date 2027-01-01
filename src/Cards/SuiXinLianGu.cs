using GZR_KZB.Core;
using GZR_KZB.Powers;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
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

    // Only the deterministic picker can repeatedly order these Gu on demand. Do not
    // change normal rewards, camp recipes, or the random Flame Endures pool.
    internal static bool Blacklisted(CardModel card) => card is
        Gu.ShiBaiGu or Gu.JiuYeShengJiCao or Gu.ZiLiGengShengGu or Gu.XueQiGu or Gu.ZhiXueGu
        or ChunGu or FuShangXianGu or MuYunGu;

    internal static CardModel[] Choices(MegaCrit.Sts2.Core.Entities.Players.Player player) =>
        CombatGuPool.Candidates(player).Where(c => !Blacklisted(c)).ToArray();

    // The first item is always the actual normal product. Vital Gu are tabs,
    // not possible products. Show miscellaneous Gu without a tab directly.
    internal static async Task<CardModel> Choose(PlayerChoiceContext context, CardModel source, CardModel normal)
    {
        var player = source.Owner;
        var candidates = Choices(player);
        if (candidates.Length == 0) return normal;

        var tabs = Pilgrimage.Paths().Select(p => (p.Tag, Cards: candidates
                .Where(c => GuZhenRenTagRules.HasEffectiveTag(c, p.Tag)).ToArray()))
            .Where(p => p.Cards.Length != 0).ToDictionary(p => Pilgrimage.PathCard(p.Tag), p => p.Cards);
        var menu = new[] { normal }.Concat(tabs.Keys).Concat(candidates.Except(tabs.Values.SelectMany(g => g))).ToArray();
        while (WindFlow.Live(source))
        {
            var selected = await Pilgrimage.Pick(context, player, menu, "GZR_KZB_FORGE_PATH");
            if (selected == null || selected == normal) return normal;
            if (tabs.TryGetValue(selected, out var products))
            {
                if (!WindFlow.Live(source)) return normal;
                selected = await Pilgrimage.Pick(context, player, products, "GZR_KZB_FORGE_TARGET");
                if (selected == null) continue;
            }
            // Revalidate after a synchronized selection: another trigger could
            // have created the same Immortal Gu while the grid was open.
            return Choices(player).FirstOrDefault(c => c.Id == selected.Id) ?? normal;
        }
        return normal;
    }
}
