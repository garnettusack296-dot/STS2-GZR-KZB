using GZR_KZB.Cards;
using GZR_KZB.Relics;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using STS2RitsuLib.Interop.AutoRegistration;

namespace GZR_KZB.Cards
{
    [RegisterCard(typeof(GuZhenRenCardPool))]
    public sealed class InquiryXiDi : PilgrimageChoice
    {
        protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
            [.. base.AdditionalHoverTips, .. HoverTipFactory.FromRelic<XiDi>()];
    }

    [RegisterCard(typeof(GuZhenRenCardPool))]
    public sealed class InquiryHuDi : PilgrimageChoice
    {
        protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
            [.. base.AdditionalHoverTips, .. HoverTipFactory.FromRelic<HuDi>()];
    }
}

namespace GZR_KZB.Core
{
    internal static class QiInheritance
    {
        // The global resonance preference is not a Vital Gu, nor is a secondary path.
        internal static bool HasVital(Player p) => p.Deck.Cards.Any(c => c is XiaoJiaZiQiGu);

        // Melted relics are still owned. Never issue a duplicate to bypass melting.
        internal static IEnumerable<QiLand> Missing(Player p)
        {
            if (!p.Relics.Any(r => r is XiDi)) yield return ModelDb.Relic<XiDi>();
            if (!p.Relics.Any(r => r is HuDi)) yield return ModelDb.Relic<HuDi>();
        }

        internal static async Task<bool> Take(Player p, QiLand land)
        {
            if (!Pilgrimage.Solo(p) || !p.Creature.IsAlive || !Missing(p).Contains(land)) return false;
            await RelicCmd.Obtain(land.ToMutable(), p);
            return true;
        }

        internal static async Task<bool> Breathe(Player p)
        {
            if (!Pilgrimage.Solo(p) || !p.Creature.IsAlive || Missing(p).Any()) return false;
            await CreatureCmd.GainMaxHp(p.Creature, 4);
            return true;
        }

        internal static async Task Choose(PlayerChoiceContext context, AscensionSeal seal)
        {
            var p = seal.Owner;
            var lands = Missing(p).ToArray();
            QiLand? land = lands.FirstOrDefault();
            if (lands.Length == 2)
            {
                var choice = await Pilgrimage.Pick(context, p,
                    [ModelDb.Card<InquiryXiDi>(), ModelDb.Card<InquiryHuDi>()], "GZR_KZB_INQUIRY_QI_LAND");
                if (choice == null) return;
                land = choice is InquiryXiDi ? ModelDb.Relic<XiDi>() : ModelDb.Relic<HuDi>();
            }
            if (!seal.CanClaimQiLand) return;
            if (land == null ? await Breathe(p) : await Take(p, land)) seal.QiLandPending = false;
        }
    }
}
