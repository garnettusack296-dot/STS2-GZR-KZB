using GZR_KZB.Cards;
using GZR_KZB.Powers;
using GZR_KZB.Relics;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Interop.AutoRegistration;

namespace GZR_KZB.Shazhao;

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class HunYa() : ExtensionShaZhaoCardBase(1, CardType.Skill, TargetType.AllEnemies, true)
{
    public override IEnumerable<CardTag> Tags => [ExpansionDaoTags.HunDao];
    public override bool GainsBlock => true;
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new BlockVar(10, ValueProp.Move), new PowerVar<WeakPower>(1)];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        var body = Owner.Creature;
        var souls = SoulPower.Current(body);
        var weak = DynamicVars[nameof(WeakPower)].BaseValue + (souls >= SoulPower.Threshold(body) ? 1 : 0);
        await CreatureCmd.GainBlock(body, DynamicVars.Block.BaseValue + souls, DynamicVars.Block.Props, play);
        await PowerCmd.Apply<WeakPower>(context, CombatState!.HittableEnemies.ToArray(), weak, body, this);
    }

    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(4);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class RanHunBaoYun() : ExtensionShaZhaoCardBase(0, CardType.Skill, TargetType.Self, true)
{
    public override IEnumerable<CardTag> Tags => [ExpansionDaoTags.HunDao, GuZhenRenTags.YunDao];
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new CardsVar(1), new DynamicVar("Limit", 4), PowerVarWithTip<YunDaoDaoHenPower>(1), new EnergyVar(1)];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        var body = Owner.Creature;
        var burn = Math.Min(SoulPower.Current(body), DynamicVars["Limit"].IntValue);
        if (burn > 0 && await SoulPower.Spend(context, this, burn))
        {
            await PowerCmd.Apply<YunDaoDaoHenPower>(context, body,
                burn * DynamicVars[nameof(YunDaoDaoHenPower)].BaseValue, body, this);
            if (burn >= 2) await PlayerCmd.GainEnergy((burn / 2) * DynamicVars.Energy.BaseValue, Owner);
        }
        await CardPileCmd.Draw(context, DynamicVars.Cards.BaseValue, Owner);
    }

    protected override void OnUpgrade() => DynamicVars.Cards.UpgradeValueBy(1);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class LuoPoYin() : ExtensionShaZhaoCardBase(2, CardType.Attack, TargetType.AnyEnemy, true)
{
    public override IEnumerable<CardTag> Tags => [ExpansionDaoTags.HunDao];
    protected override IEnumerable<IHoverTip> AdditionalHoverTips => base.AdditionalHoverTips.Append(CanonTips.Tip("SETTLE"));
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new DamageVar(30, ValueProp.Move | ValueProp.Unblockable), new DynamicVar("PerSession", 2), new DynamicVar("Valley", 12)];

    protected override Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        var sessions = Owner.GetRelic<SoulLedger>() is { IsMelted: false } ledger ? ledger.Sessions : 0;
        var valley = Owner.GetRelic<Parent.Relics.LuoPoGu>() is { IsMelted: false } ? DynamicVars["Valley"].BaseValue : 0;
        return PiercingHit(context, play, DynamicVars.Damage.BaseValue + sessions * DynamicVars["PerSession"].BaseValue + valley);
    }

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(8);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class BaiBaShiNu() : ExtensionShaZhaoCardBase(2, CardType.Attack, TargetType.AllEnemies, true)
{
    public override IEnumerable<CardTag> Tags => Core.ModSettingsPage.ResolvePath("enslavement") is { } path
        ? [ExpansionDaoTags.HunDao, path] : [ExpansionDaoTags.HunDao];
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new DamageVar(17, ValueProp.Move), new DynamicVar("PerUnit", 3), new DynamicVar("Limit", 5),
         new DynamicVar("Weight", 2), new PowerVar<VulnerablePower>(2)];

    internal static int ArmySize(MegaCrit.Sts2.Core.Entities.Players.Player owner)
    {
        var units = owner.Creature.GetPower<SoulBeastPower>()?.Amount ?? 0;
#if MY_GUZHENREN
        // A deployed Kai slave has a PetOwner but need not be in the vanilla pets list.
        // Do not query the roster, mutate enslavement marks or count other players' pets.
        if (ParentMod.FindType("Powers.NuLiPower") is { } slave)
            units += owner.Creature.CombatState!.Allies.Count(c => c.IsAlive && c.PetOwner == owner && c.Powers.Any(p => p.GetType() == slave));
#else
        units += (owner.Creature.GetPower<WolfPackPower>()?.Amount ?? 0) + Core.Retinue.Team(owner).Count();
#endif
        return Math.Max(0, units);
    }

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        var combat = CombatState!;
        var body = Owner.Creature;
        var units = Math.Min(ArmySize(Owner), DynamicVars["Limit"].IntValue);
        var pressure = SoulPower.Current(body) + units * DynamicVars["Weight"].IntValue >= SoulPower.Threshold(body);
        var damage = DynamicVars.Damage.BaseValue + units * DynamicVars["PerUnit"].BaseValue;
        await DamageCmd.Attack(damage).FromCard(this, play).TargetingAllOpponents(combat).Execute(context);
        if (pressure && combat.HittableEnemies.Any())
            await PowerCmd.Apply<VulnerablePower>(context, combat.HittableEnemies.ToArray(),
                DynamicVars[nameof(VulnerablePower)].BaseValue, body, this);
    }

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(5);
}
