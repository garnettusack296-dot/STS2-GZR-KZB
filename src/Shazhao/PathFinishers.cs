using GuZhenRen.CardPools;
using GuZhenRen.Powers;
using GuZhenRen.Systems;
using GuZhenRen.Tags;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Interop.AutoRegistration;

namespace GZR_KZB.Shazhao;

// Historical names describe the techniques. Their path tags are also the gameplay
// affinities used by the recipe selector; they are not a taxonomy of the novel.
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class QiShaHongGuang() : ExtensionShaZhaoCardBase(2, CardType.Attack, TargetType.AnyEnemy, true)
{
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.ShaDao, GuZhenRenTags.GuangDao];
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
        // Three supporting wind puppets draw; the other three strike.
        await CardPileCmd.Draw(context, DynamicVars.Cards.BaseValue, Owner);
        if (play.Target is { IsAlive: true } target)
            await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, play).Targeting(target).WithHitCount(3).Execute(context);
    }
    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(2);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class ImmortalGhostHand() : ExtensionShaZhaoCardBase(1, CardType.Skill, TargetType.AnyEnemy, true)
{
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.TouDao];
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    public override bool GainsBlock => true;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("Steal", 20), new PowerVar<StrengthPower>(3)];
    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        var enemy = play.Target!;
        var before = enemy.Block;
        var amount = Math.Min(before, DynamicVars["Steal"].IntValue);
        if (amount > 0)
        {
            await CreatureCmd.LoseBlock(context, enemy, amount, Owner.Creature);
            var stolen = Math.Clamp(before - enemy.Block, 0, amount);
            if (stolen > 0) await CreatureCmd.GainBlock(Owner.Creature, stolen, ValueProp.Unpowered, play);
        }
        if (!enemy.IsAlive) return;
        var strength = enemy.GetPower<StrengthPower>()?.Amount ?? 0;
        await PowerCmd.Apply<StrengthPower>(context, enemy, -DynamicVars["StrengthPower"].BaseValue, Owner.Creature, this);
        var gain = Math.Clamp(strength - (enemy.GetPower<StrengthPower>()?.Amount ?? 0), 0, DynamicVars["StrengthPower"].IntValue);
        if (gain > 0) await PowerCmd.Apply<StrengthPower>(context, Owner.Creature, gain, Owner.Creature, this);
    }
    protected override void OnUpgrade() => DynamicVars["StrengthPower"].UpgradeValueBy(1);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class TunShiTianDi() : ExtensionShaZhaoCardBase(1, CardType.Skill, TargetType.Self, true)
{
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.ShiDao];
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar(4), new EnergyVar(2), PowerVarWithTip<ShiDaoDaoHenPower>(2)];
    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        var prefs = new CardSelectorPrefs(CardSelectorPrefs.ExhaustSelectionPrompt, 1);
        var food = (await CardSelectCmd.FromHand(context, Owner, prefs, null, this)).FirstOrDefault();
        if (food is null) return;
        await CardCmd.Exhaust(context, food);
        if (food.Pile?.Type != PileType.Exhaust) return;
        await PowerCmd.Apply<ShiDaoDaoHenPower>(context, Owner.Creature, DynamicVars["ShiDaoDaoHenPower"].BaseValue, Owner.Creature, this);
        await PlayerCmd.GainEnergy(DynamicVars.Energy.BaseValue, Owner);
        await CardPileCmd.Draw(context, DynamicVars.Cards.BaseValue, Owner);
    }
    protected override void OnUpgrade() => DynamicVars.Cards.UpgradeValueBy(1);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class TianGuangLunZhuan() : ExtensionShaZhaoCardBase(1, CardType.Skill, TargetType.Self, true)
{
    protected override IEnumerable<MegaCrit.Sts2.Core.HoverTips.IHoverTip> AdditionalHoverTips =>
        GZR_KZB.Cards.CanonTips.Group(base.AdditionalHoverTips, "REFINEMENT");

    // The first tag remains the recipe affinity, not the move's lore path.
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.GuChongDao, GZR_KZB.Cards.ExpansionDaoTags.LianDao];
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar(3), new EnergyVar(1)];
    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        await CardPileCmd.Draw(context, DynamicVars.Cards.BaseValue, Owner);
        var cards = PileType.Hand.GetPile(Owner).Cards.Where(c => c.IsUpgradable).Take(7).ToArray();
        foreach (var card in cards) CardCmd.Upgrade(card);
        if (cards.Length >= 3) await PlayerCmd.GainEnergy(DynamicVars.Energy.BaseValue, Owner);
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
        var hits = Owner.Creature.Block >= 8 ? 5 : 4;
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, play).TargetingAllOpponents(CombatState!).WithHitCount(hits).Execute(context);
    }
    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(1);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class XueYunJinDao() : ExtensionShaZhaoCardBase(1, CardType.Attack, TargetType.AnyEnemy, true)
{
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.YunDao];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(17, ValueProp.Move), new DynamicVar("ChanceGain", 25)];
    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        ProbabilitySystem.IncreaseHandProbabilities(Owner, DynamicVars["ChanceGain"].BaseValue);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, play).Targeting(play.Target!).Execute(context);
    }
    protected override void OnUpgrade() { DynamicVars.Damage.UpgradeValueBy(4); DynamicVars["ChanceGain"].UpgradeValueBy(5); }
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class DaErHuaXiao() : ExtensionShaZhaoCardBase(1, CardType.Skill, TargetType.AllEnemies, true)
{
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.LuDao];
    public override bool GainsBlock => true;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(12, ValueProp.Move), PowerVarWithTip<LuDaoStrengthDownPower>(4)];
    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, play);
        foreach (var target in CombatState!.HittableEnemies.ToArray())
            await PowerCmd.Apply<LuDaoStrengthDownPower>(context, target, DynamicVars["LuDaoStrengthDownPower"].BaseValue, Owner.Creature, this);
    }
    protected override void OnUpgrade() => DynamicVars["LuDaoStrengthDownPower"].UpgradeValueBy(2);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class GuMuQiuLong() : ExtensionShaZhaoCardBase(2, CardType.Skill, TargetType.AllEnemies, true)
{
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.MuDao];
    public override bool GainsBlock => true;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(25, ValueProp.Move), new PowerVar<WeakPower>(2)];
    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, play);
        foreach (var target in CombatState!.HittableEnemies.ToArray())
            await PowerCmd.Apply<WeakPower>(context, target, DynamicVars["WeakPower"].BaseValue, Owner.Creature, this);
    }
    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(6);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class TianJiangSanShan() : ExtensionShaZhaoCardBase(2, CardType.Attack, TargetType.AnyEnemy, true)
{
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.TuDao];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(11, ValueProp.Move), PowerVarWithTip<JiTuPower>(8)];
    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        await PowerCmd.Apply<JiTuPower>(context, Owner.Creature, DynamicVars["JiTuPower"].BaseValue, Owner.Creature, this);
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
        var returning = PileType.Discard.GetPile(Owner).Cards.LastOrDefault(c => GuZhenRenTagRules.HasEffectiveTag(c, GuZhenRenTags.GuDao) && c is not HuiXuanLongYa);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, play).Targeting(play.Target!).WithHitCount(2).Execute(context);
        if (returning?.Pile?.Type == PileType.Discard) await CardPileCmd.Add(returning, PileType.Hand);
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
