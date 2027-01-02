using GZR_KZB.Assets;
using GZR_KZB.Cards;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Commands.Builders;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Content;

namespace GZR_KZB.Powers;

[RegisterPower]
public sealed class BoneShellPower : ModPowerTemplate
{
    public override PowerType Type => PowerType.Buff;
    // The HUD hides the count for Single. Keep one shell, but show its shards as a counter.
    public override PowerStackType StackType => PowerStackType.Counter;
    public override PowerAssetProfile AssetProfile => new(
        ModAssetPaths.PowerIcon(nameof(BoneShellPower)), ModAssetPaths.PowerIcon("BoneShellPower_p"));

    // Keep the shell equipped when empty. The badge and smart tip both report usable shards.
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("Shards", 0)];
    public override int DisplayAmount => DynamicVars["Shards"].IntValue;
    private int _lastDelivery = -1;

    public override bool TryModifyPowerAmountReceived(PowerModel power, Creature target, decimal amount,
        Creature? applier, out decimal modifiedAmount)
    {
        var duplicate = target == Owner && power is BoneShellPower && amount > 0;
        modifiedAmount = duplicate ? 0m : amount;
        return duplicate;
    }

    internal void Collect(int count) => Store(Math.Min(DisplayAmount + count, BoneArms.Capacity));

    private void Store(int amount)
    {
        DynamicVars["Shards"].BaseValue = amount;
        InvokeDisplayAmountChanged();
        Flash();
    }

    public override Task AfterAttack(PlayerChoiceContext context, AttackCommand command)
    {
        if (!Owner.IsAlive || command.Attacker is not { IsEnemy: true } || command.TargetSide != CombatSide.Player ||
            !command.DamageProps.IsPoweredAttack() || DisplayAmount >= BoneArms.Capacity ||
            CombatManager.Instance.IsOverOrEnding) return Task.CompletedTask;

        // Read only this command's actual hits, not its intent. Thorns, health loss and indirect damage
        // are not attack commands. One result group is one hit, even when multiple players were targeted.
        int shards = DisplayAmount;
        foreach (var group in command.Results)
        {
            var hit = group.FirstOrDefault(r => r.Receiver == Owner && r.TotalDamage > 0 && r.Props.IsPoweredAttack());
            if (hit == null) continue;
            shards += hit.TotalDamage >= 10 ? 2 : 1;
            if (shards >= BoneArms.Capacity) break;
        }
        if (shards > DisplayAmount) Collect(shards - DisplayAmount);
        return Task.CompletedTask;
    }

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext context, Player player)
    {
        if (player.Creature != Owner || !Owner.IsAlive || DisplayAmount == 0 ||
            Owner.CombatState is not { } combat || CombatManager.Instance.IsOverOrEnding ||
            player.PlayerCombatState is not { } state || _lastDelivery == state.TurnNumber) return;
        _lastDelivery = state.TurnNumber;
        if (state.Hand.Cards.Count >= CardPile.MaxCardsInHand) return;
        var volley = combat.CreateCard<BoneVolley>(player);
        volley.Forge(DisplayAmount, Owner.GetPowerAmount<ThornsPower>());
        Store(0);
        await CardPileCmd.AddGeneratedCardToCombat(volley, PileType.Hand, player);
    }
}
