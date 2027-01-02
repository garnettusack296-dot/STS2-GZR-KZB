using GZR_KZB.Cards;
using GZR_KZB.Powers;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Combat.History.Entries;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Commands.Builders;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using STS2RitsuLib.Interop.AutoRegistration;

namespace GZR_KZB.Relics;

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class NineLeafRoot : FieldRelic
{
    protected override string IconFileName => "Wonder19";
    public override RelicRarity Rarity => RelicRarity.Common;
    public override Task AfterObtained() => !IsMelted && Owner.Creature.IsAlive
        ? CreatureCmd.Heal(Owner.Creature, 12) : Task.CompletedTask;
}

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class DeadwoodSprig : FieldRelic
{
    protected override string IconFileName => "Wonder20";
    public override RelicRarity Rarity => RelicRarity.Uncommon;

    // Hui Chun spends a charge through PowerCmd.Decrement, even on the final tick.
    public override Task AfterPowerAmountChanged(PlayerChoiceContext context, PowerModel power, decimal amount,
        Creature? applier, CardModel? cardSource) => power is HuiChunPower && power.Owner == Owner.Creature &&
        amount == -1 && applier == null && cardSource == null && MyTurn && FirstInFight()
            ? CreatureCmd.Heal(Owner.Creature, 3) : Task.CompletedTask;
}

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class AncientTreeRings : FieldRelic
{
    protected override string IconFileName => "Wonder21";
    public override RelicRarity Rarity => RelicRarity.Rare;

    public override void ModifyShuffleOrder(Player player, List<CardModel> cards, bool isInitialShuffle)
    {
        // The engine has computed the permutation but not moved the cards yet.
        // Do not touch the order, cards already in Draw, or the initial shuffle.
        if (player != Owner || isInitialShuffle || !Active) return;
        var grew = false;
        foreach (var card in cards)
        {
            if (card.Owner != Owner || card.Pile?.Type != PileType.Discard || !WoodGrowth.IsRooted(card) ||
                !WoodGrowth.CanGrow(card)) continue;
            WoodGrowth.GrowRings(card);
            grew = true;
        }
        if (grew) Flash();
    }
}

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class HandfulOfLoess : FieldRelic
{
    protected override string IconFileName => "Wonder22";
    public override RelicRarity Rarity => RelicRarity.Common;
    public override Task BeforeCombatStartLate() => FirstInFight()
        ? Grant<JiTuPower>(new BlockingPlayerChoiceContext(), 3) : Task.CompletedTask;
}

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class RockmanArm : FieldRelic
{
    protected override string IconFileName => "Wonder23";
    public override RelicRarity Rarity => RelicRarity.Uncommon;
    private int _kept = -1;
    protected override void ResetFight() => _kept = -1;

    public override Task AfterBlockCleared(Creature creature)
    {
        if (creature == Owner.Creature && Active && Turn > 1 && EarthGuard.KeptBlock(creature)) _kept = Turn;
        return Task.CompletedTask;
    }

    // Pay after every retention observer has read the old Block, including Earth Guard.
    public override Task AfterPlayerTurnStart(PlayerChoiceContext context, Player player) =>
        player == Owner && _kept != Turn && FirstInTurn() ? Block(3) : Task.CompletedTask;
}

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class FiveRegionVeins : FieldRelic
{
    protected override string IconFileName => "Wonder24";
    public override RelicRarity Rarity => RelicRarity.Rare;

    public override Task AfterBlockCleared(Creature creature)
    {
        if (creature != Owner.Creature || !Active || Turn <= 1 || creature.Block < 15 ||
            creature.CombatState is not { } combat) return Task.CompletedTask;
        var fresh = CombatManager.Instance.History.Entries.OfType<BlockGainedEntry>()
            .Where(e => e.Receiver == creature && e.HappenedThisTurn(combat)).Sum(e => e.Amount);
        return creature.Block - fresh >= 15 && FirstInFight()
            ? Grant<DexterityPower>(new BlockingPlayerChoiceContext(), 2) : Task.CompletedTask;
    }
}

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class BeastBoneStrand : FieldRelic
{
    protected override string IconFileName => "Wonder25";
    public override RelicRarity Rarity => RelicRarity.Common;
    public override Task AfterPlayerTurnStart(PlayerChoiceContext context, Player player) =>
        player == Owner && Turn is 1 or 2 && FirstInTurn() ? Grant<BeastStrandPower>(context, 1) : Task.CompletedTask;
}

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class GreyBoneRib : FieldRelic
{
    protected override string IconFileName => "Wonder26";
    public override RelicRarity Rarity => RelicRarity.Uncommon;

    public override Task AfterPowerAmountChanged(PlayerChoiceContext context, PowerModel power, decimal amount,
        Creature? applier, CardModel? cardSource)
    {
        if (power is BoneShellPower shell && power.Owner == Owner.Creature && amount > 0 && FirstInFight()) shell.Collect(2);
        return Task.CompletedTask;
    }
}

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class WarBoneWheel : FieldRelic
{
    protected override string IconFileName => "Wonder27";
    public override RelicRarity Rarity => RelicRarity.Shop;

    public override int ModifyAttackHitCount(AttackCommand attack, int hitCount) =>
        hitCount >= 3 && attack.ModelSource is BoneVolley volley && volley.Owner == Owner &&
        attack.Attacker == Owner.Creature && Active ? hitCount + 1 : hitCount;
}
