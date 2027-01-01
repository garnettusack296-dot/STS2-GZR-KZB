using GZR_KZB.Cards;
using GZR_KZB.Powers;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Interop.AutoRegistration;

namespace GZR_KZB.Shazhao;

// Historical names describe the techniques. Their path tags are also the gameplay
// affinities used by the recipe selector; they are not a taxonomy of the novel.
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class QiShaHongGuang() : ExtensionShaZhaoCardBase(2, CardType.Attack, TargetType.AnyEnemy, true)
{
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.GuangDao];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(5, ValueProp.Move), new PowerVar<WeakPower>(1)];
    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        var target = play.Target!;
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, play).Targeting(target).WithHitCount(7).Execute(context);
        if (target.IsAlive) await PowerCmd.Apply<WeakPower>(context, target, DynamicVars["WeakPower"].BaseValue, Owner.Creature, this);
    }
    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(1);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class GangRouFengKui() : ExtensionShaZhaoCardBase(2, CardType.Attack, TargetType.AnyEnemy, true)
{
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.FengDao];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(9, ValueProp.Move), new CardsVar(3)];
    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        await WindFlow.Start(context, this);
        await WindFlow.Shuffle(context, this);
        if (!WindFlow.Live(this)) return;
        // Three supporting wind puppets draw; the other three strike.
        await CardPileCmd.Draw(context, DynamicVars.Cards.BaseValue, Owner);
        if (WindFlow.Live(this) && play.Target is { IsAlive: true } target && target.CombatState == CombatState)
            await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, play).Targeting(target).WithHitCount(3).Execute(context);
    }
    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(2);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class ImmortalGhostHand() : ExtensionShaZhaoCardBase(1, CardType.Skill, TargetType.AnyEnemy, true)
{
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.TouDao];
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
        [.. base.AdditionalHoverTips, CanonTips.Tip("SNATCH"), CanonTips.Tip("SPOILS")];
    public override bool GainsBlock => true;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("Steal", 20), new PowerVar<StrengthPower>(3)];
    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        await Theft.TakeBlock(context, play, DynamicVars["Steal"].IntValue);
        await Theft.TakeStrength(context, play, DynamicVars[nameof(StrengthPower)].IntValue);
        await Theft.Snatch(context, play);
    }
    protected override void OnUpgrade() => DynamicVars["StrengthPower"].UpgradeValueBy(1);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class TunShiTianDi() : ExtensionShaZhaoCardBase(2, CardType.Attack, TargetType.AllEnemies, true)
{
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.ShiDao];
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Retain, CardKeyword.Exhaust];
    protected override IEnumerable<IHoverTip> AdditionalHoverTips => [.. base.AdditionalHoverTips, CanonTips.Tip("NOURISH")];
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new DamageVar(24, ValueProp.Move), new MaxHpVar(3), PowerVarWithTip<ShiDaoDaoHenPower>(2)];
    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        await PowerCmd.Apply<ShiDaoDaoHenPower>(context, Owner.Creature, DynamicVars["ShiDaoDaoHenPower"].BaseValue, Owner.Creature, this);
        await Nourishment.Strike(context, play, Harvest.Both);
    }
    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(8);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class TianGuangLunZhuan() : ExtensionShaZhaoCardBase(1, CardType.Skill, TargetType.Self, true)
{
    protected override IEnumerable<MegaCrit.Sts2.Core.HoverTips.IHoverTip> AdditionalHoverTips =>
        base.AdditionalHoverTips.Append(CanonTips.Tip("REFINEMENT"));

    // The first tag remains the recipe affinity, not the move's lore path.
    public override IEnumerable<CardTag> Tags => [ExpansionDaoTags.RenDao, ExpansionDaoTags.LianDao];
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar(3), new EnergyVar(1)];
    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        await CardPileCmd.Draw(context, DynamicVars.Cards.BaseValue, Owner);
        if (HumanCard.UpgradeLeft(this, 7) >= 3) await PlayerCmd.GainEnergy(DynamicVars.Energy.BaseValue, Owner);
    }
    protected override void OnUpgrade() => DynamicVars.Cards.UpgradeValueBy(1);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class JinDingNiuMao() : ExtensionShaZhaoCardBase(2, CardType.Attack, TargetType.AllEnemies, true)
{
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.JinDao];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(6, ValueProp.Move)];
    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        if (!MetalForge.Live(play) || CombatState is not { } combat) return;
        var hits = Owner.Creature.Block >= 8 ? 5 : 4;
        foreach (var enemy in combat.HittableEnemies.ToArray())
        {
            if (!MetalForge.Live(play) || CombatState != combat) return;
            if (enemy.IsAlive && combat.HittableEnemies.Contains(enemy))
                await MetalForge.Sunder(context, play, enemy, 6);
        }
        if (!MetalForge.Live(play) || CombatState != combat || !combat.HittableEnemies.Any(e => e.IsAlive)) return;
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, play).TargetingAllOpponents(combat).WithHitCount(hits).Execute(context);
    }
    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(1);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class XueYunJinDao() : ExtensionShaZhaoCardBase(1, CardType.Attack, TargetType.AnyEnemy, true)
{
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.YunDao];
    protected override bool IsPlayable => IsInCombat && LuckRoll.Stock(Owner) > 0;
    public override bool ShouldPlay(CardModel card, AutoPlayType autoPlayType) =>
        card != this || autoPlayType == AutoPlayType.None || IsPlayable;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(6, ValueProp.Move), new LuckHits()];
    private sealed class LuckHits() : DynamicVar("Hits", 0)
    {
        public override string ToString() => _owner is XueYunJinDao { IsMutable: true, Owner: { } player }
            ? LuckRoll.Stock(player).ToString() : "—";
    }
    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        int hits = LuckRoll.Stock(Owner);
        if (play.Target is not { IsAlive: true } target || !await LuckRoll.Spend(context, play, hits)) return;
        if (target.IsAlive && Owner.Creature.IsAlive)
            await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, play).Targeting(target).WithHitCount(hits).Execute(context);
        await ZouYunPower.Trigger(context, play);
    }
    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(2);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class DaErHuaXiao() : ExtensionShaZhaoCardBase(1, CardType.Skill, TargetType.AllEnemies, true)
{
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.LuDao];
    public override bool GainsBlock => true;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new BlockVar(10, ValueProp.Move), PowerVarWithTip<RuleLimitPower>(12), PowerVarWithTip<RuleSinglePower>(1)];
    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, play);
        foreach (var target in CombatState!.HittableEnemies.ToArray())
        {
            if (!target.IsAlive) continue;
            await PowerCmd.Apply<RuleLimitPower>(context, target, DynamicVars[nameof(RuleLimitPower)].BaseValue, Owner.Creature, this);
            if (target.IsAlive && !target.HasPower<RuleSinglePower>())
                await PowerCmd.Apply<RuleSinglePower>(context, target, 1, Owner.Creature, this);
        }
    }
    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(4);
        DynamicVars[nameof(RuleLimitPower)].UpgradeValueBy(6);
    }
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class GuMuQiuLong() : ExtensionShaZhaoCardBase(2, CardType.Skill, TargetType.AllEnemies, true)
{
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.MuDao];
    public override bool GainsBlock => true;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new BlockVar(25, ValueProp.Move), new PowerVar<WeakPower>(2), PowerVarWithTip<HuiChunPower>(2)];
    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, play);
        await PowerCmd.Apply<HuiChunPower>(context, Owner.Creature, DynamicVars["HuiChunPower"].BaseValue, Owner.Creature, this);
        foreach (var target in CombatState!.HittableEnemies.ToArray())
            await PowerCmd.Apply<WeakPower>(context, target, DynamicVars["WeakPower"].BaseValue, Owner.Creature, this);
    }
    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(6);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class TianJiangSanShan() : ExtensionShaZhaoCardBase(2, CardType.Attack, TargetType.AnyEnemy, true)
{
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.TuDao];
    public override bool GainsBlock => true;
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new DamageVar(11, ValueProp.Move), PowerVarWithTip<JiTuPower>(8), new BlockVar(9, ValueProp.Move)];
    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        await PowerCmd.Apply<JiTuPower>(context, Owner.Creature, DynamicVars["JiTuPower"].BaseValue, Owner.Creature, this);
        await EarthGuard.Start(context, this);
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, play);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, play).Targeting(play.Target!).WithHitCount(3).Execute(context);
    }
    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(2);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class HuiXuanLongYa() : ExtensionShaZhaoCardBase(1, CardType.Attack, TargetType.AnyEnemy, true)
{
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.GuDao];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(8, ValueProp.Move)];
    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        await BoneArms.Equip(context, this);
        var returning = PileType.Discard.GetPile(Owner).Cards.LastOrDefault(c =>
            c is not (HuiXuanLongYa or BoneVolley) && GuZhenRenTagRules.HasEffectiveTag(c, GuZhenRenTags.GuDao));
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, play).Targeting(play.Target!).WithHitCount(2).Execute(context);
        await BoneArms.Return(play, returning);
    }
    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(2);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class JuLunGuang() : ExtensionShaZhaoCardBase(1, CardType.Attack, TargetType.AllEnemies, true)
{
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.GuangDao];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(6, ValueProp.Move), PowerVarWithTip<ShanYaoPower>(1)];
    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        var shining = Owner.Creature.GetPower<ShanYaoPower>() != null;
        await ShanYaoPower.Apply(context, Owner.Creature, DynamicVars["ShanYaoPower"].BaseValue, Owner.Creature, this);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, play).TargetingAllOpponents(CombatState!).WithHitCount(shining ? 3 : 2).Execute(context);
    }
    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(1);
}
