using GZR_KZB.Assets;
using GZR_KZB.Cards;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Content;

namespace GZR_KZB.Powers;

[RegisterPower]
public sealed class LinkedLuckPower : ModPowerTemplate
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;
    public override bool AllowNegative => false;
    public override PowerAssetProfile AssetProfile => new(
        ModAssetPaths.PowerIcon(nameof(LinkedLuckPower)), ModAssetPaths.PowerIcon("LinkedLuckPower_p"));

    public override async Task AfterCardPlayed(PlayerChoiceContext context, CardPlay play)
    {
        if (play.Card is not IProbabilityCard || play.Card is LianYunGu or DuanYunGu ||
            play.Card.Owner.Creature != Owner || !Owner.IsAlive) return;
        Flash();
        await CreatureCmd.GainBlock(Owner, 2, ValueProp.Unpowered, null);
        if (Owner.CombatState is not { } combat) return;
        foreach (var enemy in combat.HittableEnemies.ToArray())
            await CreatureCmd.GainBlock(enemy, 2, ValueProp.Unpowered, null);
    }

    public override async Task AfterDamageReceived(PlayerChoiceContext context, Creature target, DamageResult result,
        ValueProp props, Creature? dealer, CardModel? cardSource)
    {
        // Shared misfortune never recurses through reflected damage or HP costs.
        if (target != Owner || dealer is not { IsEnemy: true, IsAlive: true } || !props.IsPoweredAttack() || result.UnblockedDamage <= 0) return;
        Flash();
        await CreatureCmd.Damage(context, dealer, Math.Min(result.UnblockedDamage, 6), ValueProp.Unpowered, target);
    }
}
