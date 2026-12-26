using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Combat.History.Entries;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Interop.AutoRegistration;

namespace GZR_KZB.Cards;

internal static class MetalForge
{
    internal static bool Live(CardPlay play) => play.Player.Creature is { IsAlive: true, CombatState: not null }
        && !CombatManager.Instance.IsOverOrEnding;

    internal static bool CanStrike(CardPlay play) => Live(play) && play.Target is { IsAlive: true } enemy &&
        enemy.CombatState == play.Player.Creature.CombatState;

    internal static bool Manual(CardPlay play) => !play.IsAutoPlay && play.IsFirstInSeries &&
        !play.Card.IsClone && !play.Card.IsDupe && play.Card.Owner == play.Player;

    // No extra power or global state: a recorded creation still counts after the blade
    // is used, discarded, or otherwise removed. Other players have their own allowance.
    internal static async Task Forge(PlayerChoiceContext context, CardPlay play)
    {
        var player = play.Player;
        if (!Manual(play) || !Live(play) || player.Creature.CombatState is not { CurrentSide: CombatSide.Player } combat ||
            player.PlayerCombatState is not { } state) return;
        var blade = state.Hand.Cards.OfType<ArmorBladeToken>().FirstOrDefault();
        if (blade != null)
        {
            if (blade.IsUpgradable) CardCmd.Upgrade(blade);
            return;
        }
        if (state.Hand.Cards.Count >= CardPile.MaxCardsInHand || CombatManager.Instance.History.Entries
            .OfType<CardGeneratedEntry>().Any(e => e.Creator == player && e.Card is ArmorBladeToken && e.HappenedThisTurn(combat))) return;
        await CardPileCmd.AddGeneratedCardToCombat(combat.CreateCard<ArmorBladeToken>(player), PileType.Hand, player);
    }

    // Removing Block does not deal damage, grant Block, or alter Plating. A break can
    // itself trigger effects, so callers recheck the target before starting an attack.
    internal static async Task<int> Sunder(PlayerChoiceContext context, CardPlay play, Creature enemy, int limit)
    {
        if (limit <= 0 || !Live(play) || !enemy.IsAlive || !enemy.IsEnemy ||
            enemy.CombatState != play.Player.Creature.CombatState) return 0;
        var before = enemy.Block;
        var amount = Math.Min(before, limit);
        if (amount <= 0) return 0;
        await CreatureCmd.LoseBlock(context, enemy, amount, play.Player.Creature);
        return Math.Clamp(before - enemy.Block, 0, amount);
    }
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class ArmorBladeToken() : ExtensionGuCardBase(0, CardType.Attack, CardRarity.Token, TargetType.AnyEnemy)
{
    public override int Rank => 0;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.JinDao];
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust, CardKeyword.Ethereal];
    public override bool CanBeGeneratedInCombat => false;
    public override bool CanBeGeneratedByModifiers => false;
    public override bool IsAllowedInBlitz => false;

    private static int Price(CardModel card) => card.IsMutable && card.CombatState != null && !card.IsClone && !card.IsDupe
        ? Math.Clamp(card.Owner.Creature.Block / 2, 0, 10) : 0;

    private sealed class SpendVar() : DynamicVar("Spend", 0)
    {
        public override string ToString() => (_owner is CardModel card ? Price(card) : 0).ToString();
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CalculationBaseVar(4), new ExtraDamageVar(2), new SpendVar(),
        new CalculatedDamageVar(ValueProp.Move).WithMultiplier(static (card, _) => Price(card))
    ];

    protected override void OnUpgrade() => DynamicVars.ExtraDamage.UpgradeValueBy(1);

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        if (!MetalForge.CanStrike(play)) return;
        var body = play.Player.Creature;
        int paid = 0;
        int price = MetalForge.Manual(play) ? Price(this) : 0;
        if (price > 0)
        {
            var before = body.Block;
            await CreatureCmd.LoseBlock(context, body, price, body);
            paid = Math.Clamp(before - body.Block, 0, price);
            await MetalForge.Sunder(context, play, play.Target!, paid);
            if (!MetalForge.CanStrike(play)) return;
        }
        // CalculatedDamage would now read the reduced Block. Commit the payment snapshot
        // instead; the normal attack pipeline still applies Strength and enemy modifiers once.
        var damage = DynamicVars.CalculationBase.BaseValue + paid * DynamicVars.ExtraDamage.BaseValue;
        await DamageCmd.Attack(damage).FromCard(this, play).Targeting(play.Target!)
            .WithHitFx("vfx/vfx_attack_slash").Execute(context);
    }
}
