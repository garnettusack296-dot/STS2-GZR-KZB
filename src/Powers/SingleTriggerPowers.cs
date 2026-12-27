using GZR_KZB.Assets;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Commands.Builders;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Content;

namespace GZR_KZB.Powers;

// A mutation is on the attacker, not the victim. Even a multi-hit attack bites only once.
[RegisterPower]
public sealed class MutationBitePower : ModPowerTemplate
{
    public override PowerType Type => PowerType.Debuff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override PowerAssetProfile AssetProfile => new(
        ModAssetPaths.PowerIcon(nameof(MutationBitePower)), ModAssetPaths.PowerIcon("MutationBitePower_p"));

    public override async Task AfterAttack(PlayerChoiceContext context, AttackCommand command)
    {
        var attacker = Owner;
        if (command.Attacker != attacker || !attacker.IsAlive || Amount <= 0) return;
        var damage = Amount;
        Flash();
        await PowerCmd.Remove(this);
        await CreatureCmd.Damage(context, attacker, damage, ValueProp.Unpowered, attacker);
    }
}

// The first hostile impact detonates all planted potatoes, even if Block held.
[RegisterPower]
public sealed class ThunderMinePower : ModPowerTemplate
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override PowerAssetProfile AssetProfile => new(
        ModAssetPaths.PowerIcon(nameof(ThunderMinePower)), ModAssetPaths.PowerIcon("ThunderMinePower_p"));

    // One combined charge ripens once per play, not once per hit.
    public override Task BeforeCardPlayed(CardPlay play)
    {
        if (play.Player.Creature == Owner && Amount > 0) SetAmount(Amount + 1);
        return Task.CompletedTask;
    }

    public override async Task AfterDamageReceived(PlayerChoiceContext context, Creature target, DamageResult result,
        ValueProp props, Creature? dealer, CardModel? cardSource)
    {
        if (target != Owner || dealer is not { IsEnemy: true, IsAlive: true } || !props.IsPoweredAttack() || Amount <= 0) return;
        var damage = Amount;
        Flash();
        await PowerCmd.Remove(this);
        await CreatureCmd.Damage(context, dealer, damage, ValueProp.Unpowered, target);
    }
}
