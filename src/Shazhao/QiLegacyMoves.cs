using System.Runtime.CompilerServices;
using GZR_KZB.Cards;
using GZR_KZB.Powers;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Interop.AutoRegistration;

namespace GZR_KZB.Shazhao;

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class GuiHaiQiZong() : ExtensionShaZhaoCardBase(2, CardType.Attack, TargetType.AllEnemies)
{
    // An exhausted card can return or be copied. Claim the cast for the player's
    // combat, independently of Hu Ang, before payment can trigger another effect.
    private static readonly ConditionalWeakTable<PlayerCombatState, object> Casts = new();
    private const int CostHp = 5;

    public override IEnumerable<CardTag> Tags => [ExpansionDaoTags.QiDao];
    public override bool IsAllowedInBlitz => false;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
        [.. base.AdditionalHoverTips, CanonTips.Tip("QI_SEA"), CanonTips.Tip("QI_DUKE")];
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new DamageVar(25, ValueProp.Move), new DynamicVar("Price", CostHp), PowerVarWithTip<QiDaoDaoHenPower>(3)];

    protected override bool IsPlayable => IsInCombat && Owner.Creature.CurrentHp > CostHp &&
        Owner.PlayerCombatState is { } state && !Casts.TryGetValue(state, out _);
    public override bool ShouldPlay(CardModel card, AutoPlayType autoPlayType) =>
        card != this || autoPlayType == AutoPlayType.None || IsPlayable;

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        if (!IsPlayable || !MetalForge.Live(play) || CombatState is not { } combat ||
            Owner.PlayerCombatState is not { } state || !combat.HittableEnemies.Any()) return;
        Casts.Add(state, new object());
        var body = Owner.Creature;
        await CreatureCmd.Damage(context, new[] { body }, CostHp, ValueProp.Unblockable | ValueProp.Unpowered,
            body, this, play, ModifyDamageHookType.Cap);
        if (!MetalForge.Live(play) || body.CombatState != combat) return;

        // Death can remove Minion or Fatal-prevention powers. Snapshot eligibility
        // up front, then verify actual removal AFTER death and phase-change hooks.
        var targets = combat.HittableEnemies.ToArray();
        if (targets.Length == 0) return;
        var eligible = targets.Where(e => e.IsPrimaryEnemy && e.Powers.All(p => p.ShouldOwnerDeathTriggerFatal())).ToHashSet();
        var finished = new HashSet<Creature>();
        bool FinalBlow(DamageResult hit) => hit.WasTargetKilled && hit.OriginalTarget == hit.Receiver &&
            hit.Receiver.IsDead && !combat.Enemies.Contains(hit.Receiver);

        var attack = await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, play)
            .TargetingAllOpponents(combat).Execute(context);
        var hits = attack.Results.SelectMany(batch => batch).ToArray();
        int excess = 0;
        foreach (var hit in hits)
            if (targets.Contains(hit.Receiver) && FinalBlow(hit) && finished.Add(hit.Receiver))
                excess += hit.OverkillDamage;

        // Stable combat order breaks ties. A revived enemy is not a survivor of
        // the initial blow, even when the next phase is already hittable again.
        if (excess > 0 && MetalForge.Live(play))
        {
            var next = targets.Where(e => e.CombatState == combat && e.IsHittable &&
                !hits.Any(hit => hit.Receiver == e && hit.WasTargetKilled)).MaxBy(e => e.CurrentHp);
            if (next != null)
            {
                var transferred = await CreatureCmd.Damage(context, next, excess, ValueProp.Unpowered, this, play);
                if (transferred.Any(hit => hit.Receiver == next && FinalBlow(hit))) finished.Add(next);
            }
        }
        int kills = finished.Count(eligible.Contains);
        if (kills > 0 && MetalForge.Live(play))
            await PowerCmd.Apply<QiDaoDaoHenPower>(context, body,
                kills * DynamicVars[nameof(QiDaoDaoHenPower)].BaseValue, body, this);
    }

    protected override void OnUpgrade() { }
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class ShangQiBuJieXiaQi() : ExtensionShaZhaoCardBase(1, CardType.Attack, TargetType.AnyEnemy)
{
    public override IEnumerable<CardTag> Tags => [ExpansionDaoTags.QiDao];
    public override bool IsAllowedInBlitz => false;
    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
        [.. base.AdditionalHoverTips, HoverTipFactory.FromPower<BreathlessPower>(), CanonTips.Tip("QI_SEA")];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(10, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        if (!MetalForge.CanStrike(play) || play.Target is not { IsEnemy: true, IsHittable: true } target) return;
        var attack = await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, play)
            .Targeting(target).Execute(context);
        // Fully blocked attacks still have a DamageResult. Misses, redirects and
        // hits on the outgoing phase do not debuff the selected target.
        if (!MetalForge.CanStrike(play) || !target.IsHittable || target.HasPower<BreathlessPower>() ||
            !attack.Results.SelectMany(batch => batch).Any(r => r.Receiver == target && !r.WasTargetKilled)) return;
        await PowerCmd.Apply<BreathlessPower>(context, target, 1, Owner.Creature, this);
    }

    protected override void OnUpgrade() { }
}
