using GZR_KZB.Assets;
using GZR_KZB.Cards;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Content;

namespace GZR_KZB.Powers;

[RegisterPower]
public sealed class ThiefDenPower : ModPowerTemplate
{
    private bool _spent;
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;
    public override PowerAssetProfile AssetProfile => new(
        ModAssetPaths.PowerIcon(nameof(ThiefDenPower)), ModAssetPaths.PowerIcon("ThiefDenPower_p"));

    public override Task AfterPlayerTurnStart(PlayerChoiceContext context, Player player)
    {
        if (player.Creature == Owner) _spent = false;
        return Task.CompletedTask;
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext context, CardPlay play)
    {
        if (_spent || play.Card is not StolenMove || play.Player.Creature != Owner || play.IsAutoPlay ||
            !play.IsFirstInSeries || play.Card.IsDupe || play.Card.IsClone || !Owner.IsAlive ||
            CombatManager.Instance.IsOverOrEnding || Owner.CombatState?.CurrentSide != CombatSide.Player) return;
        _spent = true;
        Flash();
        await PlayerCmd.GainEnergy(1, play.Player);
        await CardPileCmd.Draw(context, 1, play.Player);
    }
}
