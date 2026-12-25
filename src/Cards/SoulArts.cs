using GZR_KZB.Powers;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Interop.AutoRegistration;

namespace GZR_KZB.Cards;

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class SouHunGu() : SoulCard(1, CardType.Skill, CardRarity.Common, TargetType.Self)
{
    public override int Rank => 3;
    public override bool GainsBlock => true;
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new BlockVar(5, ValueProp.Move), new DynamicVar("Souls", 2)];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, play);
        await SoulPower.Gain(context, Owner.Creature, DynamicVars["Souls"].IntValue, this);
        var top = PileType.Draw.GetPile(Owner).Cards.Take(2).ToList();
        if (top.Count < 2)
        {
            await CardPileCmd.Draw(context, 1, Owner);
            return;
        }
        var prefs = new CardSelectorPrefs(new LocString("card_selection", "GZR_KZB_SELECT_LUCK"), 1, 1);
        var choice = await CardSelectCmd.FromSimpleGrid(context, top, Owner, prefs);
        if (choice.FirstOrDefault() is { } selected) await CardPileCmd.Add(selected, PileType.Hand);
    }
    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(3);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class GuiHuoGu() : SoulCard(0, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy)
{
    public override int Rank => 2;
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new DamageVar(4, ValueProp.Move), new DynamicVar("Souls", 2)];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        await SoulPower.Gain(context, Owner.Creature, DynamicVars["Souls"].IntValue, this);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, play).Targeting(play.Target!).Execute(context);
    }
    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(3);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class LianJingHuaShenGu() : SoulCard(0, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    public override int Rank => 4;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    public override bool CanBeGeneratedInCombat => false;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("Souls", 5), new CardsVar(1)];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        var body = Owner.Creature;
        if (body.CurrentHp > 2)
        {
            await CreatureCmd.Damage(context, body, 2, ValueProp.Unblockable | ValueProp.Unpowered, this, play);
            if (!body.IsAlive) return;
            await SoulMarkPower.Gain(context, body, 1, this);
            await SoulPower.Gain(context, body, DynamicVars["Souls"].IntValue, this);
        }
        else await SoulPower.Gain(context, body, 2, this);
        await CardPileCmd.Draw(context, DynamicVars.Cards.BaseValue, Owner);
    }
    protected override void OnUpgrade() => DynamicVars["Souls"].UpgradeValueBy(2);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class GuiLianGu() : SoulCard(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy)
{
    public override int Rank => 4;
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new DamageVar(9, ValueProp.Move), new DynamicVar("Bonus", 5), new PowerVar<VulnerablePower>(1)];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        var pressure = SoulPower.Pressure(Owner.Creature);
        var damage = DynamicVars.Damage.BaseValue + (pressure ? DynamicVars["Bonus"].BaseValue : 0);
        var target = play.Target!;
        await DamageCmd.Attack(damage).FromCard(this, play).Targeting(target).Execute(context);
        if (pressure && target.IsAlive) await PowerCmd.Apply<VulnerablePower>(context, target, 1, Owner.Creature, this);
    }
    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(3);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class LingChiGu() : SoulCard(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy)
{
    public override int Rank => 4;
    protected override IEnumerable<IHoverTip> AdditionalHoverTips => base.AdditionalHoverTips.Append(CanonTips.Tip("SETTLE"));
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(4, ValueProp.Move), new DynamicVar("Souls", 3)];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        // Start before the hits so a lethal second cut still counts towards settlement.
        await SoulPower.Gain(context, Owner.Creature, DynamicVars["Souls"].IntValue, this);
        await SoulRefinePower.Begin(context, this);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, play)
            .Targeting(play.Target!).WithHitCount(2).Execute(context);
    }
    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(2);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class ZangHunChan() : SoulCard(0, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    public override int Rank => 4;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    public override bool CanBeGeneratedInCombat => false;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar(1), new EnergyVar(1)];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        // Release only a full charge. A partial reserve remains intact on the storage branch.
        var release = await SoulPower.Spend(context, this, 3);
        if (release) await PlayerCmd.GainEnergy(DynamicVars.Energy.BaseValue, Owner);
        else await SoulPower.Gain(context, Owner.Creature, 3, this);
        await CardPileCmd.Draw(context, DynamicVars.Cards.BaseValue + (release ? 1 : 0), Owner);
    }
    protected override void OnUpgrade() => DynamicVars.Cards.UpgradeValueBy(1);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class QianHunShouYiGu() : SoulCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    public override int Rank => 5;
    public override bool GainsBlock => true;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Retain];
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new BlockVar(9, ValueProp.Move), new PowerVar<BlockNextTurnPower>(6)];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        var body = Owner.Creature;
        var pressure = SoulPower.Pressure(body);
        await CreatureCmd.GainBlock(body, DynamicVars.Block, play);
        if (pressure) await PowerCmd.Apply<BlockNextTurnPower>(context, body,
            DynamicVars["BlockNextTurnPower"].BaseValue, body, this);
        else await SoulPower.Gain(context, body, 2, this);
    }
    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(3);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class SheHunGu() : SoulCard(1, CardType.Attack, CardRarity.Rare, TargetType.AnyEnemy)
{
    public override int Rank => 6;
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new DamageVar(12, ValueProp.Move), new PowerVar<WeakPower>(2), new PowerVar<VulnerablePower>(2)];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        var body = Owner.Creature;
        var pressure = SoulPower.Pressure(body);
        var target = play.Target!;
        await SoulPower.Gain(context, body, 3, this);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, play).Targeting(target).Execute(context);
        if (!target.IsAlive) return;
        await PowerCmd.Apply<WeakPower>(context, target, DynamicVars["WeakPower"].BaseValue, body, this);
        if (pressure && target.IsAlive)
            await PowerCmd.Apply<VulnerablePower>(context, target, DynamicVars["VulnerablePower"].BaseValue, body, this);
    }
    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(4);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class LongHunGu() : SoulCard(1, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
{
    public override int Rank => 5;
    public override IEnumerable<CardTag> Tags => [ExpansionDaoTags.HunDao, GuZhenRenTags.BianHuaDao];
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new DamageVar(10, ValueProp.Move), new DynamicVar("Bonus", 5), PowerVarWithTip<BianHuaDaoDaoHenPower>(1)];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        var body = Owner.Creature;
        var empowered = SoulPower.Pressure(body) || body.GetPower<BianHuaDaoDaoHenPower>() is { Amount: > 0 };
        await SoulPower.Gain(context, body, 2, this);
        await PowerCmd.Apply<BianHuaDaoDaoHenPower>(context, body, DynamicVars["BianHuaDaoDaoHenPower"].BaseValue, body, this);
        var damage = DynamicVars.Damage.BaseValue + (empowered ? DynamicVars["Bonus"].BaseValue : 0);
        await DamageCmd.Attack(damage).FromCard(this, play).Targeting(play.Target!).Execute(context);
    }
    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(4);
}
