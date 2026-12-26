using GZR_KZB.Powers;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Combat.History.Entries;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;

namespace GZR_KZB.Cards;

internal static class EarthGuard
{
    internal static async Task Start(PlayerChoiceContext context, CardModel source)
    {
        var body = source.Owner.Creature;
        if (!body.IsAlive || body.HasPower<EarthGuardPower>() || CombatManager.Instance.IsOverOrEnding) return;
        await PowerCmd.Apply<EarthGuardPower>(context, body, 1, body, source);
    }

    // Only call in AfterBlockCleared: JiTu has already trimmed the old Block. Other powers may
    // also have granted new Block. Never restore Block ourselves or count the retention cap.
    internal static bool KeptBlock(Creature body) => body.Block > 0 && body.CombatState is { } combat &&
        body.Block > CombatManager.Instance.History.Entries.OfType<BlockGainedEntry>()
            .Where(e => e.Receiver == body && e.HappenedThisTurn(combat)).Sum(e => e.Amount);
}
