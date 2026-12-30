using GZR_KZB.Assets;
using GZR_KZB.Cards;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Content;

namespace GZR_KZB.Powers;

[RegisterPower]
public sealed class XinJinHuoChuanPower : ModPowerTemplate
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;
    public override PowerAssetProfile AssetProfile => new(
        ModAssetPaths.PowerIcon(nameof(XinJinHuoChuanPower)), ModAssetPaths.PowerIcon("XinJinHuoChuanPower_p"));

    public override bool TryModifyPowerAmountReceived(PowerModel power, Creature target, decimal amount,
        Creature? applier, out decimal modifiedAmount)
    {
        var duplicate = target == Owner && power is XinJinHuoChuanPower && amount > 0;
        modifiedAmount = duplicate ? 0m : amount;
        return duplicate;
    }

    // The exhaust event, not the keyword or the original pile, is authoritative.
    public override async Task AfterCardExhausted(PlayerChoiceContext context, CardModel card, bool causedByEthereal)
    {
        if (Owner.Player is not { } player || card.Owner != player || !Owner.IsAlive ||
            Owner.CombatState is not { } combat || CombatManager.Instance.IsOverOrEnding) return;

        var pool = CombatGuPool.Candidates(player);
        if (pool.Length == 0) return;
        var chosen = pool[player.RunState.Rng.CombatCardGeneration.NextInt(pool.Length)];
        Flash();
        await CardPileCmd.AddGeneratedCardToCombat(combat.CreateCard(chosen, player), PileType.Hand, player);
    }
}
