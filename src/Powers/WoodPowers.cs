using GZR_KZB.Assets;
using GZR_KZB.Cards;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Content;

namespace GZR_KZB.Powers;

// The four natural plants listen for themselves. This single listener only
// handles grafts, including cards owned by either workshop parent or another mod.
[RegisterPower]
public sealed class RootNetworkPower : ModPowerTemplate
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;
    public override PowerAssetProfile AssetProfile => new(
        ModAssetPaths.PowerIcon(nameof(RootNetworkPower)), ModAssetPaths.PowerIcon("RootNetworkPower_p"));

    public override Task BeforeCardPlayed(CardPlay play)
    {
        if (play.Player.Creature == Owner && play.Player.PlayerCombatState is { } state)
            foreach (var card in state.AllCards)
                if (!WoodGrowth.Natural(card) && WoodGrowth.IsRooted(card)) WoodGrowth.Grow(card, play);
        return Task.CompletedTask;
    }

    private int Graft(CardModel? card) => card != null && !WoodGrowth.Natural(card) && card.Owner.Creature == Owner
        ? WoodGrowth.Bonus(card) : 0;

    public override decimal ModifyDamageAdditive(Creature? target, decimal amount, ValueProp props,
        Creature? dealer, CardModel? cardSource, CardPlay? cardPlay) =>
        dealer == Owner && props.IsPoweredAttack() ? Graft(cardSource) : 0;

    public override decimal ModifyBlockAdditive(Creature target, decimal block, ValueProp props,
        CardModel? cardSource, CardPlay? cardPlay) =>
        target == Owner && props.IsPoweredCardOrMonsterMoveBlock() ? Graft(cardSource) : 0;
}

[RegisterPower]
public sealed class WoodSpiritPower : ModPowerTemplate
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;
    public override PowerAssetProfile AssetProfile => new(
        ModAssetPaths.PowerIcon(nameof(WoodSpiritPower)), ModAssetPaths.PowerIcon("WoodSpiritPower_p"));

    public override decimal ModifyHandDraw(Player player, decimal count) =>
        player.Creature == Owner ? Math.Max(0m, count - 1) : count;

    public override Task AfterEnergyReset(Player player) => player.Creature == Owner && Owner.IsAlive
        ? PlayerCmd.GainEnergy(1, player) : Task.CompletedTask;
}
