using System.Runtime.CompilerServices;
using GZR_KZB.Core;
using GZR_KZB.Powers;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Interop.AutoRegistration;

namespace GZR_KZB.Cards;

internal static class QiEntry
{
    internal const int OrchidLimit = 3;
    private sealed class Effects
    {
        internal int Depth, DepthInUse, Healed;
        internal int DiscountTurn = -1, UsedTurn = -1;
    }

    private static readonly ConditionalWeakTable<PlayerCombatState, Effects> PerCombat = new();

    internal static int BonusDepth(Player p) =>
        p?.PlayerCombatState is { } s && PerCombat.TryGetValue(s, out var effects) ? effects.Depth : 0;

    // Only snapshot after the player confirms the choice, immediately before
    // swallowing the prefix. A new sac in that prefix belongs to the NEXT Inhale.
    internal static void BeforeTake(Player p)
    {
        if (p.PlayerCombatState is { } s && PerCombat.TryGetValue(s, out var effects)) effects.DepthInUse = effects.Depth;
    }

    internal static void AfterTake(Player p, CardModel card)
    {
        if (p.PlayerCombatState is not { } s || card.Owner != p || card.Pile != s.Hand ||
            !PerCombat.TryGetValue(s, out var effects)) return;
        effects.Depth -= effects.DepthInUse;
        effects.DepthInUse = 0;
        if (effects.DiscountTurn != s.TurnNumber || effects.UsedTurn == s.TurnNumber ||
            card.EnergyCost.CostsX || card.EnergyCost.GetResolved() <= 0) return;
        effects.UsedTurn = s.TurnNumber;
        card.EnergyCost.AddThisTurnOrUntilPlayed(-1, reduceOnly: true);
    }

    // Both the played and the submerged fragment spend the same combat allowance,
    // even when several physical copies enter together. Full HP never spends it.
    internal static async Task Heal(Player p)
    {
        var body = p.Creature;
        if (p.PlayerCombatState is not { } s || !body.IsAlive || body.CurrentHp >= body.MaxHp) return;
        var effects = PerCombat.GetOrCreateValue(s);
        if (effects.Healed >= OrchidLimit) return;
        effects.Healed++;
        var before = body.CurrentHp;
        await CreatureCmd.Heal(body, 1);
        if (body.CurrentHp <= before) effects.Healed--;
    }

    // QiSea already validated the physical arrival and deduplicated this card for
    // this turn. Entry damage is not an attack or an extra play of the source.
    internal static async Task Arrive(PlayerChoiceContext ctx, Player p, CardModel card)
    {
        var body = p.Creature;
        if (p.PlayerCombatState is not { } s || card.Owner != p || body.CombatState is not { } combat ||
            !body.IsAlive || CombatManager.Instance.IsOverOrEnding) return;
        switch (card)
        {
            case ShangQiXianGu:
                PerCombat.GetOrCreateValue(s).DiscountTurn = s.TurnNumber;
                break;
            case XiaQiXianGu:
                if (combat.HittableEnemies.OrderByDescending(e => e.CurrentHp).FirstOrDefault() is { } highest)
                    await CreatureCmd.Damage(ctx, highest, 5, ValueProp.Unpowered, body, card, null);
                break;
            case QiNangGu:
                PerCombat.GetOrCreateValue(s).Depth += 2;
                break;
            case TuQiRuLanFragment:
                await Heal(p);
                break;
            case QiQunYunBaoFragment:
                await CreatureCmd.Damage(ctx, combat.HittableEnemies.ToArray(), 3, ValueProp.Unpowered, body, card, null);
                break;
            case LongQiFragment:
                await PowerCmd.Apply<FlexPotionPower>(ctx, body, 1, body, card);
                break;
        }
    }
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class TianQiXianGu() : QiCard(1, CardType.Power, CardRarity.Rare, TargetType.Self)
{
    public override int Rank => 8;
    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
        [.. base.AdditionalHoverTips, CanonTips.Tip("QI_DUKE")];
    protected override Task OnPlay(PlayerChoiceContext context, CardPlay play) =>
        Owner.Creature.HasPower<TianQiPower>() ? Task.CompletedTask :
            PowerCmd.Apply<TianQiPower>(context, Owner.Creature, 1, Owner.Creature, this);
    protected override void OnUpgrade() => EnergyCost.UpgradeBy(-1);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class DiQiXianGu() : QiCard(1, CardType.Power, CardRarity.Rare, TargetType.Self)
{
    public override int Rank => 8;
    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
        [.. base.AdditionalHoverTips, CanonTips.Tip("QI_DUKE")];
    protected override Task OnPlay(PlayerChoiceContext context, CardPlay play) =>
        Owner.Creature.HasPower<DiQiPower>() ? Task.CompletedTask :
            PowerCmd.Apply<DiQiPower>(context, Owner.Creature, 1, Owner.Creature, this);
    protected override void OnUpgrade() => EnergyCost.UpgradeBy(-1);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class RenQiXianGu() : QiCard(1, CardType.Power, CardRarity.Rare, TargetType.Self)
{
    public override int Rank => 8;
    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
        [.. base.AdditionalHoverTips, CanonTips.Tip("QI_DUKE")];
    protected override Task OnPlay(PlayerChoiceContext context, CardPlay play) =>
        Owner.Creature.HasPower<RenQiPower>() ? Task.CompletedTask :
            PowerCmd.Apply<RenQiPower>(context, Owner.Creature, 1, Owner.Creature, this);
    protected override void OnUpgrade() => EnergyCost.UpgradeBy(-1);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class ShangQiXianGu() : QiCard(1, CardType.Skill, CardRarity.Rare, TargetType.Self)
{
    public override int Rank => 7;
    public override bool GainsBlock => true;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(8, ValueProp.Move)];
    protected override Task OnPlay(PlayerChoiceContext context, CardPlay play) =>
        CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, play);
    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(3);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class XiaQiXianGu() : QiCard(1, CardType.Attack, CardRarity.Rare, TargetType.AnyEnemy)
{
    public override int Rank => 7;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(10, ValueProp.Move)];
    protected override Task OnPlay(PlayerChoiceContext context, CardPlay play) => !MetalForge.CanStrike(play) ? Task.CompletedTask :
        DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, play).Targeting(play.Target!)
            .WithHitFx(VfxCmd.slashPath).Execute(context);
    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(4);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class QiNangGu() : QiCard(0, CardType.Skill, CardRarity.Common, TargetType.Self)
{
    public override int Rank => 3;
    public override bool GainsBlock => IsUpgraded;
    protected override IEnumerable<IHoverTip> AdditionalHoverTips => [.. base.AdditionalHoverTips, CanonTips.Tip("QI_SAC")];
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(0, ValueProp.Move)];
    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        if (IsUpgraded) await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, play);
        if (!MetalForge.Live(play) || Owner.PlayerCombatState is not { } state || state.Hand.IsEmpty) return;
        var prefs = new CardSelectorPrefs(new LocString("card_selection", "GZR_KZB_QI_SAC"), 0, 1) { Cancelable = true };
        var chosen = (await CardSelectCmd.FromHand(context, Owner, prefs, c => c != this, this)).FirstOrDefault();
        if (chosen != null && chosen != this && chosen.Owner == Owner && chosen.Pile == state.Hand &&
            Owner.PlayerCombatState == state && MetalForge.Live(play)) await QiSea.Swallow(context, Owner, [chosen]);
    }
    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(4);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class TuQiRuLanFragment() : QiCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    public override int Rank => 0;
    public override bool GainsBlock => true;
    public override bool CanBeGeneratedInCombat => false;
    public override bool CanBeGeneratedByModifiers => false;
    public override bool IsAllowedInBlitz => false;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new BlockVar(7, ValueProp.Move), new DynamicVar("Limit", QiEntry.OrchidLimit)];
    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, play);
        if (MetalForge.Live(play)) await QiEntry.Heal(Owner);
    }
    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(3);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class QiQunYunBaoFragment() : QiCard(1, CardType.Attack, CardRarity.Uncommon, TargetType.RandomEnemy)
{
    public override int Rank => 0;
    public override bool CanBeGeneratedInCombat => false;
    public override bool CanBeGeneratedByModifiers => false;
    public override bool IsAllowedInBlitz => false;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(3, ValueProp.Move), new HitCountVar(3)];
    protected override Task OnPlay(PlayerChoiceContext context, CardPlay play) =>
        DamageCmd.Attack(DynamicVars.Damage.BaseValue).WithHitCount(DynamicVars.HitCount.IntValue).FromCard(this, play)
            .TargetingRandomOpponents(CombatState!).WithHitFx(VfxCmd.slashPath).Execute(context);
    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(1);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class LongQiFragment() : QiCard(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy)
{
    public override int Rank => 0;
    public override bool CanBeGeneratedInCombat => false;
    public override bool CanBeGeneratedByModifiers => false;
    public override bool IsAllowedInBlitz => false;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(4, ValueProp.Move), new HitCountVar(2)];
    protected override Task OnPlay(PlayerChoiceContext context, CardPlay play) => !MetalForge.CanStrike(play) ? Task.CompletedTask :
        DamageCmd.Attack(DynamicVars.Damage.BaseValue).WithHitCount(DynamicVars.HitCount.IntValue).FromCard(this, play)
            .Targeting(play.Target!).WithHitFx(VfxCmd.slashPath).Execute(context);
    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(2);
}
