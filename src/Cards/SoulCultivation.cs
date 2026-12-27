using GZR_KZB.Powers;
using GZR_KZB.Relics;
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
public sealed class HunGu() : PathVitalGu(1)
{
    public override IEnumerable<CardTag> Tags => [ExpansionDaoTags.HunDao];
    public override bool GainsBlock => true;
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new BlockVar(5, ValueProp.Move), new DynamicVar("Souls", 3), new DynamicVar("Marks", 1),
         new DynamicVar("Devour", 0), new DynamicVar("Split", 0), new DynamicVar("Unite", 0)];

    protected override void Grow(int rank)
    {
        SetValue("Block", 5 + rank / 2);
        SetValue("Souls", rank >= 5 ? 5 : rank >= 3 ? 4 : 3);
        SetValue("Marks", rank >= 4 ? 2 : 1);
        SetValue("Devour", rank >= 6 ? 1 : 0);
        SetValue("Split", rank >= 7 ? 1 : 0);
        SetValue("Unite", rank >= 9 ? 1 : 0);
    }

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        var body = Owner.Creature;
        await Guard(play);
        await SoulMarkPower.Gain(context, body, DynamicVars["Marks"].IntValue, this);
        await SoulPower.Gain(context, body, DynamicVars["Souls"].IntValue, this);
        if (Rank >= 6 && !body.HasPower<SplitSoulPower>())
        {
            await PowerCmd.Apply<SplitSoulPower>(context, body, Rank, body, this);
            if (Rank >= 9 && Owner.GetRelic<SoulLedger>() is { } ledger) await ledger.GrantLegacy(context);
        }
        // Let the last energy buy a complete opener. Only the generated card is
        // discounted and the discount cannot survive a play or an end of turn.
        var eye = CombatState!.CreateCard<MuJiGu>(Owner);
        eye.EnergyCost.SetThisTurnOrUntilPlayed(0, reduceOnly: true);
        await CardPileCmd.AddGeneratedCardToCombat(eye, PileType.Hand, Owner);
    }
}

public abstract class SoulCard(int cost, CardType type, CardRarity rarity, TargetType target)
    : ExtensionGuCardBase(cost, type, rarity, target)
{
    public override IEnumerable<CardTag> Tags => [ExpansionDaoTags.HunDao];
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class DanShiGu() : SoulCard(0, CardType.Skill, CardRarity.Common, TargetType.Self)
{
    public override int Rank => 1;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    public override bool CanBeGeneratedInCombat => false;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("Souls", 4), new CardsVar(1)];
    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        await SoulPower.Gain(context, Owner.Creature, DynamicVars["Souls"].IntValue, this);
        await CardPileCmd.Draw(context, DynamicVars.Cards.BaseValue, Owner);
    }
    protected override void OnUpgrade() => DynamicVars["Souls"].UpgradeValueBy(2);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class MuJiGu() : SoulCard(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy)
{
    public override int Rank => 3;
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new DamageVar(7, ValueProp.Move | ValueProp.Unblockable), new DynamicVar("Bonus", 5)];
    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        // A hand with only attacks should still be able to build toward pressure.
        // Crossing the threshold on this hit only empowers the next one.
        var pressured = SoulPower.Pressure(Owner.Creature);
        await Shazhao.ExtensionShaZhaoCardBase.PiercingHit(this, context, play, DynamicVars.Damage.BaseValue +
            (pressured ? DynamicVars["Bonus"].BaseValue : 0));
        if (!pressured && Owner.Creature.CombatState?.HittableEnemies.Any() == true)
            await SoulPower.Gain(context, Owner.Creature, 1, this);
    }
    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(3);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class GuiJiaoGu() : SoulCard(1, CardType.Attack, CardRarity.Common, TargetType.AllEnemies)
{
    public override int Rank => 3;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(6, ValueProp.Move), new PowerVar<WeakPower>(1)];
    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        var pressure = SoulPower.Pressure(Owner.Creature);
        var combat = CombatState!;
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, play).TargetingAllOpponents(combat).Execute(context);
        if (pressure)
            await PowerCmd.Apply<WeakPower>(context, combat.HittableEnemies.ToArray(), 1, Owner.Creature, this);
        else if (combat.HittableEnemies.Any())
            await SoulPower.Gain(context, Owner.Creature, 1, this);
    }
    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(3);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class JingHunGu() : SoulCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    public override int Rank => 6;
    public override bool GainsBlock => true;
    protected override IEnumerable<IHoverTip> AdditionalHoverTips => base.AdditionalHoverTips.Append(CanonTips.Tip("SETTLE"));
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(8, ValueProp.Move)];
    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, play);
        await SoulRefinePower.Begin(context, this);
    }
    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(3);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class HunXiaoGu() : SoulCard(1, CardType.Attack, CardRarity.Rare, TargetType.AllEnemies)
{
    public override int Rank => 6;
    protected override IEnumerable<IHoverTip> AdditionalHoverTips => base.AdditionalHoverTips.Append(CanonTips.Tip("BREAK_SEAL"));
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(7, ValueProp.Move), new DynamicVar("Bonus", 10)];
    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        var paid = await SoulPower.Burn(context, play, 3);
        // Auto-plays and repeats must never silently confiscate a pending settlement.
        if (!paid && !play.IsAutoPlay && play.IsFirstInSeries && !IsDupe && !IsClone &&
            Owner.Creature.GetPower<SoulRefinePower>() is { } pending &&
            Owner.GetRelic<SoulLedger>() is { Pending: true } ledger)
        {
            var prefs = new CardSelectorPrefs(new LocString("card_selection", "GZR_KZB_SOUL_BREAK_SEAL"), 0, 1)
                { Cancelable = true, RequireManualConfirmation = true };
            var chosen = await CardSelectCmd.FromSimpleGrid(context, [this], Owner, prefs);
            if (chosen.Contains(this) && ledger.Pending && Owner.Creature.GetPower<SoulRefinePower>() == pending)
            {
                ledger.Pending = false;
                await PowerCmd.Remove(pending);
                // A confirmed break turns the sealed reserve into a real payment.
                Owner.Creature.GetPower<DesolateSoulPower>()?.RecordBurn(play);
                paid = true;
            }
        }
        var bonus = paid ? DynamicVars["Bonus"].BaseValue : 0;
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue + bonus).FromCard(this, play).TargetingAllOpponents(CombatState!).Execute(context);
    }
    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(4);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class LangHunGu() : SoulCard(1, CardType.Skill, CardRarity.Common, TargetType.Self)
{
    public override int Rank => 3;
    public override bool GainsBlock => true;
#if MY_GUZHENREN
    public override IEnumerable<CardTag> Tags => Core.ModSettingsPage.ResolvePath("enslavement") is { } tag
        ? [ExpansionDaoTags.HunDao, tag] : [ExpansionDaoTags.HunDao];
#else
    public override IEnumerable<CardTag> Tags => [ExpansionDaoTags.HunDao, ExpansionDaoTags.NuDao];
#endif
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(6, ValueProp.Move), new DynamicVar("Souls", 2)];
    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, play);
        await SoulPower.Gain(context, Owner.Creature, DynamicVars["Souls"].IntValue, this);
#if MY_GUZHENREN
        // Only augment this player's existing native marks. Never spawn, convert,
        // or reassign a slave; older Kai builds do not have this power at all.
        var markType = ParentMod.FindType("Powers.NuYiPower");
        var vitalType = ParentMod.FindType("Cards.NuLiGu");
        if (markType == null || vitalType == null || !Owner.Deck.Cards.Any(c => c.GetType() == vitalType)) return;
        foreach (var enemy in CombatState!.HittableEnemies.ToArray())
        {
            var mark = enemy.Powers.FirstOrDefault(p => p.GetType() == markType && p.Applier == Owner.Creature);
            if (mark != null && mark.Amount > 0)
                await PowerCmd.ModifyAmount(context, mark, 3, Owner.Creature, this);
        }
#else
        await WolfPackPower.Rally(context, this, 1);
        await Core.Retinue.Reinforce(context, this);
#endif
    }
    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(3);
}
