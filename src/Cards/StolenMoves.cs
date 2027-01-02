using GZR_KZB.Powers;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Interop.AutoRegistration;

namespace GZR_KZB.Cards;

internal static class Theft
{
    internal static bool Holding(CardModel source) => PileType.Hand.GetPile(source.Owner).Cards.Any(c => c is StolenMove);

    internal static async Task<int> TakeBlock(PlayerChoiceContext context, CardPlay play, int limit)
    {
        var target = play.Target!;
        var owner = play.Player.Creature;
        var before = target.Block;
        var cap = Math.Min(before, limit);
        if (cap <= 0)
        {
            // Shared by Refinement and other paths: only Theft gets the empty-guard hit.
            // Return zero Block so Purse and Empty Pouch retain their original bonuses.
            if (before == 0 && limit > 0 && owner.IsAlive && target is { IsEnemy: true, IsAlive: true, IsHittable: true } &&
                GuZhenRenTagRules.HasEffectiveTag(play.Card, GuZhenRenTags.TouDao))
                await CreatureCmd.Damage(context, target, limit, ValueProp.Unpowered, play.Card, play);
            return 0;
        }
        await CreatureCmd.LoseBlock(context, target, cap, owner);
        var taken = Math.Clamp(before - target.Block, 0, cap);
        if (taken > 0 && owner.IsAlive) await CreatureCmd.GainBlock(owner, taken, ValueProp.Unpowered, play);
        if (taken > 0 && play.Player.GetRelic<Relics.CutpurseGlove>() is { } glove) await glove.AfterTheft();
        return taken;
    }

    // Zero Strength isn't an immunity. Let the game's Artifact and prevention hooks decide what actually moved.
    internal static async Task TakeStrength(PlayerChoiceContext context, CardPlay play, int amount, bool temporary = false)
    {
        if (play.Target is not { IsEnemy: true, IsAlive: true } target || amount <= 0) return;
        var owner = play.Player.Creature;
        var before = target.GetPowerAmount<StrengthPower>();
        if (temporary) await PowerCmd.Apply<LuDaoStrengthDownPower>(context, target, amount, owner, play.Card);
        else await PowerCmd.Apply<StrengthPower>(context, target, -amount, owner, play.Card);
        var gain = Math.Clamp(before - target.GetPowerAmount<StrengthPower>(), 0, amount);
        if (gain == 0 || !owner.IsAlive) return;
        if (temporary) await PowerCmd.Apply<FlexPotionPower>(context, owner, gain, owner, play.Card);
        else await PowerCmd.Apply<StrengthPower>(context, owner, gain, owner, play.Card);
    }

    internal static async Task Snatch(PlayerChoiceContext context, CardPlay play)
    {
        var player = play.Player;
        var body = player.Creature;
        if (play.IsAutoPlay || !play.IsFirstInSeries || play.Card.IsDupe || play.Card.IsClone ||
            play.Target is not { IsAlive: true, IsEnemy: true, Monster: { } foe } target ||
            body.CombatState is not { } combat || target.CombatState != combat || !body.IsAlive ||
            CombatManager.Instance.IsOverOrEnding) return;

        // Pick the first visible ordinary attack. Never call the monster's move, change its state machine,
        // inspect hidden actions, or use LocalContext.GetMe to choose a multiplayer damage recipient.
        var intents = foe.NextMove.Intents;
        StolenMove item;
        var attack = intents.OfType<AttackIntent>().FirstOrDefault(i => i.IntentType == IntentType.Attack);
        var repeats = attack == null ? 0 : SnatchedHitPower.Remaining(target, attack.Repeats);
        if (repeats > 0 && attack?.DamageCalc is { } damage)
        {
            var incoming = Core.RuleIntent.ForAttacker(target, () => Hook.ModifyDamage(player.RunState, combat,
                body, target, damage(), ValueProp.Move, null, null, ModifyDamageHookType.All, CardPreviewMode.None, out _));
            if (target.HasPower<RuleLimitPower>()) incoming = Math.Min(incoming, RuleLimitPower.Cap);
            var counter = combat.CreateCard<StolenStrike>(player);
            counter.DynamicVars.Damage.BaseValue = Math.Clamp(decimal.Truncate(incoming), 4m, 12m);
            item = counter;
            if (repeats > 1)
                await PowerCmd.Apply<SnatchedHitPower>(context, target, 1, body, play.Card);
            else
                await PowerCmd.Apply<LuDaoStrengthDownPower>(context, target, 2, body, play.Card);
        }
        else if (intents.Any(i => i.IntentType == IntentType.Defend)) item = combat.CreateCard<StolenGuard>(player);
        else item = combat.CreateCard<StolenEdge>(player);

        if (body.IsAlive && !CombatManager.Instance.IsOverOrEnding)
            await CardPileCmd.AddGeneratedCardToCombat(item, PileType.Hand, player);
    }
}

public abstract class StolenMove(CardType type, TargetType target)
    : ExtensionGuCardBase(0, type, CardRarity.Token, target, upgrades: false)
{
    public sealed override IEnumerable<CardTag> Tags => [GuZhenRenTags.TouDao];
    public sealed override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust, CardKeyword.Ethereal];
    public sealed override bool CanBeGeneratedInCombat => false;
    public sealed override bool CanBeGeneratedByModifiers => false;
    public sealed override bool IsAllowedInBlitz => false;
    protected sealed override void OnUpgrade() { }
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class StolenStrike() : StolenMove(CardType.Attack, TargetType.AnyEnemy)
{
    public override int Rank => 0;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(4, ValueProp.Move)];
    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play) =>
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, play).Targeting(play.Target!)
            .WithHitFx("vfx/vfx_attack_slash").Execute(context);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class StolenGuard() : StolenMove(CardType.Skill, TargetType.AnyEnemy)
{
    public override int Rank => 0;
    public override bool GainsBlock => true;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(7, ValueProp.Move), new DynamicVar("Steal", 5)];
    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        await StealBlock(context, play);
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, play);
    }
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class StolenEdge() : StolenMove(CardType.Skill, TargetType.Self)
{
    public override int Rank => 0;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("TempStr", 2)];
    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        await PowerCmd.Apply<FlexPotionPower>(context, Owner.Creature, DynamicVars["TempStr"].BaseValue, Owner.Creature, this);
        await CardPileCmd.Draw(context, 1, Owner);
    }
}
