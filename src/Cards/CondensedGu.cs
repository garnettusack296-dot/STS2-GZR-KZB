using GZR_KZB.Powers;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Interop.AutoRegistration;

namespace GZR_KZB.Cards;

// Condensing a technique trades sustained or board-dependent effects for an
// immediate, compact play. These are not extra drops or new copies of a recipe.
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class JianJiaoXianGu() : RefinedGu(1, CardType.Attack, TargetType.AnyEnemy)
{
    public override int Rank => 7;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.BianHuaDao, GuZhenRenTags.JianDao];
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new DamageVar(5, ValueProp.Move), new PowerVar<JianHenPower>(4)];
    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        var target = play.Target!;
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, play).Targeting(target)
            .WithHitCount(3).Execute(context);
        if (target.IsAlive) await PowerCmd.Apply<JianHenPower>(context, target,
            DynamicVars[nameof(JianHenPower)].BaseValue, Owner.Creature, this);
    }
    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(2);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class BuGuaGuiXianGu() : RefinedGu(1, CardType.Skill, TargetType.Self)
{
    public override int Rank => 7;
    public override bool GainsBlock => true;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.BianHuaDao, GuZhenRenTags.ZhiDao];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(12, ValueProp.Move), new CardsVar(2)];
    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, play);
        var drawn = await CardPileCmd.Draw(context, DynamicVars.Cards.BaseValue, Owner);
        foreach (var card in drawn)
            if (card.Pile?.Type == PileType.Hand && !card.ShouldRetainThisTurn) card.GiveSingleTurnRetain();
    }
    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(4);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class BaiBaShiNuXianGu() : RefinedGu(1, CardType.Attack, TargetType.AllEnemies)
{
    public override int Rank => 7;
    protected override IEnumerable<IHoverTip> AdditionalHoverTips => base.AdditionalHoverTips.Append(CanonTips.Tip("BEASTS"));
    public override IEnumerable<CardTag> Tags => Core.ModSettingsPage.ResolvePath("enslavement") is { } path
        ? [ExpansionDaoTags.HunDao, path] : [ExpansionDaoTags.HunDao];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(10, ValueProp.Move), new DynamicVar("Beasts", 2)];
    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        await SoulBeastPower.Rally(context, this, DynamicVars["Beasts"].IntValue);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, play)
            .TargetingAllOpponents(CombatState!).Execute(context);
    }
    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(4);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class WanWoXianGu() : RefinedGu(1, CardType.Skill, TargetType.Self)
{
    public override int Rank => 7;
    public override bool GainsBlock => true;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.LiDao];
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(10, ValueProp.Move), new DynamicVar("Shadows", 2)];
    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, play);
        // Unlike the original move, these are just the base game's normal hand
        // shadows. No force-trigger, damage copy or extra summon on our side.
        for (var i = 0; i < DynamicVars["Shadows"].IntValue && Owner.Creature.IsAlive; i++)
            await CardPileCmd.AddGeneratedCardToCombat(CombatState!.CreateCard<Gu.WoLiXuYing>(Owner), PileType.Hand, Owner);
    }
    protected override void OnUpgrade() => DynamicVars["Shadows"].UpgradeValueBy(1);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class WanJiao() : RefinedGu(2, CardType.Attack, TargetType.AllEnemies)
{
    public override int Rank => 0;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.JianDao, GuZhenRenTags.LiDao, GuZhenRenTags.BianHuaDao];
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Retain, CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new DamageVar(7, ValueProp.Move), new PowerVar<JianHenPower>(5)];
    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        var combat = CombatState!;
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, play).TargetingAllOpponents(combat)
            .WithHitCount(6).Execute(context);
        if (combat.HittableEnemies.Any()) await PowerCmd.Apply<JianHenPower>(context,
            combat.HittableEnemies.ToArray(), DynamicVars[nameof(JianHenPower)].BaseValue, Owner.Creature, this);
    }
    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(2);
}
