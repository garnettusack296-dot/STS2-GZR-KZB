using GZR_KZB.Powers;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Interop.AutoRegistration;

namespace GZR_KZB.Cards;

internal static class BoneArms
{
    internal const int Capacity = 5;

    internal static async Task Equip(PlayerChoiceContext context, CardModel source)
    {
        var body = source.Owner.Creature;
        if (!body.IsAlive || body.HasPower<BoneShellPower>() || CombatManager.Instance.IsOverOrEnding) return;
        await PowerCmd.Apply<BoneShellPower>(context, body, 1, body, source);
    }

    private static BoneVolley? Leftmost(CardModel source) =>
        PileType.Hand.GetPile(source.Owner).Cards.OfType<BoneVolley>().FirstOrDefault();

    internal static bool Holding(CardModel source) => Leftmost(source) != null;

    internal static void Hone(CardModel source)
    {
        if (Leftmost(source) is not { } card) return;
        var hits = card.DynamicVars["Hits"];
        if (hits.IntValue < Capacity) hits.BaseValue += 1;
    }

    // Return the actual exhausted weapon (including its forged damage and any extra hit).
    // Do not create a second copy or re-evaluate Thorns when bringing it back.
    internal static async Task Return(CardPlay play, CardModel? fallback)
    {
        var player = play.Player;
        if (!player.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding ||
            player.PlayerCombatState is not { } state || state.Hand.Cards.Count >= CardPile.MaxCardsInHand) return;
        CardModel? weapon = state.ExhaustPile.Cards.OfType<BoneVolley>().LastOrDefault();
        if (weapon == null && fallback?.Pile == state.DiscardPile) weapon = fallback;
        if (weapon != null) await CardPileCmd.Add(weapon, PileType.Hand);
    }
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class BoneVolley() : ExtensionGuCardBase(0, CardType.Attack, CardRarity.Token, TargetType.AnyEnemy, upgrades: false)
{
    public override int Rank => 0;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.GuDao];
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust, CardKeyword.Ethereal];
    public override bool CanBeGeneratedInCombat => false;
    public override bool CanBeGeneratedByModifiers => false;
    public override bool IsAllowedInBlitz => false;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(5, ValueProp.Move), new DynamicVar("Hits", 1)];

    internal void Forge(int shards, int thorns)
    {
        DynamicVars["Hits"].BaseValue = Math.Clamp(shards, 1, BoneArms.Capacity);
        DynamicVars.Damage.BaseValue = 5 + Math.Clamp(thorns, 0, 5);
    }

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        if (play.Target is not { IsAlive: true } enemy || !Owner.Creature.IsAlive) return;
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, play).Targeting(enemy)
            .WithHitCount(DynamicVars["Hits"].IntValue).WithHitFx("vfx/vfx_attack_slash").Execute(context);
    }

    protected override void OnUpgrade() { }
}
