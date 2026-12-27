using GZR_KZB.Assets;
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
using STS2RitsuLib.Scaffolding.Content;

namespace GZR_KZB.Cards;

// The workshop owns aperture progression, removal penalties and the rank cap. These cards
// are opening picks, not ordinary rewards. By default the non-Powers Exhaust;
// Wolf Enslavement is reusable to mark multiple targets.
public abstract class PathVitalGu(int cost, CardType type = CardType.Skill)
    : AbstractBenMingGuCard(cost, type, CardRarity.Token,
        type == CardType.Attack ? TargetType.AnyEnemy : TargetType.Self)
{
    protected override IEnumerable<MegaCrit.Sts2.Core.HoverTips.IHoverTip> AdditionalHoverTips =>
        CanonTips.Vital(base.AdditionalHoverTips, Rank, this);

    public override CardAssetProfile AssetProfile => new(
        PortraitPath: ModAssetPaths.CardArtOrPlaceholder(GetType().Name));

    public override IEnumerable<CardKeyword> CanonicalKeywords
    {
        get
        {
            if (Type != CardType.Power) yield return CardKeyword.Exhaust;
            if (Rank >= 8) yield return CardKeyword.Innate;
        }
    }

    protected sealed override void OnUpgrade()
    {
        Grow(Rank);
        if (Rank == 8) AddKeyword(CardKeyword.Innate);
    }

    protected abstract void Grow(int rank);

    // Match an absolute rank rather than accumulating increments across save/load or synthesis.
    protected void SetValue(string key, int value) => DynamicVars[key].UpgradeValueBy(value - DynamicVars[key].BaseValue);
    protected void SetPower<T>(int amount) where T : PowerModel => SetValue(typeof(T).Name, amount);
    protected Task Give<T>(PlayerChoiceContext context) where T : PowerModel =>
        PowerCmd.Apply<T>(context, Owner.Creature, DynamicVars[typeof(T).Name].BaseValue, Owner.Creature, this);
    protected Task Draw(PlayerChoiceContext context) => CardPileCmd.Draw(context, DynamicVars.Cards.BaseValue, Owner);
    protected Task Guard(CardPlay play) => CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, play);
    protected Task Hit(PlayerChoiceContext context, CardPlay play, int count = 1) =>
        DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, play).Targeting(play.Target!)
            .WithHitCount(count).WithHitFx("vfx/vfx_attack_slash").Execute(context);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class FengRenGu() : PathVitalGu(1, CardType.Attack)
{
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.FengDao];
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new DamageVar(11m, ValueProp.Move), new PowerVar<FengDaoDaoHenPower>(1m), new CardsVar(1)];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        await WindFlow.Start(context, this);
        await Give<FengDaoDaoHenPower>(context);
        await Hit(context, play);
        if (WindFlow.Live(this)) await Draw(context);
    }

    protected override void Grow(int rank)
    {
        SetValue("Damage", rank + 10);
        SetPower<FengDaoDaoHenPower>(rank >= 9 ? 3 : rank >= 6 ? 2 : 1);
        SetValue("Cards", 1 + (rank - 1) / 3);
    }
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class GuangYuanGu() : PathVitalGu(0)
{
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.GuangDao];
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new CardsVar(2), new PowerVar<ShanYaoPower>(1m), new DynamicVar("DiscountCount", 1m)];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        await Draw(context);
        // Use the workshop entry point so its Shining history stays synchronized.
        await ShanYaoPower.Apply(context, Owner.Creature, DynamicVars["ShanYaoPower"].BaseValue, Owner.Creature, this);
        int remaining = DynamicVars["DiscountCount"].IntValue;
        foreach (var card in PileType.Hand.GetPile(Owner).Cards)
        {
            if (card.EnergyCost.CostsX || !GuZhenRenTagRules.HasEffectiveTag(card, GuZhenRenTags.GuangDao)) continue;
            int cost = card.EnergyCost.GetResolved();
            if (cost <= 0) continue;
            card.EnergyCost.SetThisTurnOrUntilPlayed(cost / 2, true);
            if (--remaining == 0) break;
        }
    }

    protected override void Grow(int rank)
    {
        SetValue("Cards", rank >= 7 ? 4 : rank >= 4 ? 3 : 2);
        SetPower<ShanYaoPower>(1 + rank / 3);
        SetValue("DiscountCount", rank >= 8 ? 4 : rank >= 5 ? 3 : rank >= 2 ? 2 : 1);
    }
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class GuRouTuanYuanGu() : PathVitalGu(1)
{
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.GuDao];
    public override bool GainsBlock => true;
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new BlockVar(12m, ValueProp.Move), new PowerVar<GuDaoDaoHenPower>(1m), new PowerVar<EnergyNextTurnPower>(1m)];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        await BoneArms.Equip(context, this);
        bool paired = PileType.Hand.GetPile(Owner).Cards.Any(card => card != this &&
            GuZhenRenTagRules.HasEffectiveTag(card, GuZhenRenTags.GuDao));
        await Guard(play);
        await Give<GuDaoDaoHenPower>(context);
        if (paired) await Give<EnergyNextTurnPower>(context);
    }

    protected override void Grow(int rank)
    {
        SetValue("Block", rank + 11);
        SetPower<GuDaoDaoHenPower>(1 + rank / 3);
        SetPower<EnergyNextTurnPower>(rank >= 6 ? 2 : 1);
    }
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class DianJinGu() : PathVitalGu(1, CardType.Attack)
{
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.JinDao];
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new DamageVar(12m, ValueProp.Move), new PowerVar<JinDaoDaoHenPower>(1m), new DynamicVar("Gild", 5)];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        await Give<JinDaoDaoHenPower>(context);
        await Hit(context, play);
        // 金化只作低血补刀，走正常伤害钩子，不强杀多阶段首领，也不凭空发钱。
        var limit = DynamicVars["Gild"].IntValue;
        if (play.Target is { IsAlive: true } enemy && enemy.CurrentHp <= limit)
            await CreatureCmd.Damage(context, enemy, limit, ValueProp.Unblockable | ValueProp.Unpowered, this, play);
        await MetalForge.Forge(context, play);
    }

    protected override void Grow(int rank)
    {
        SetValue("Damage", rank + 11);
        SetPower<JinDaoDaoHenPower>(1 + rank / 2);
        SetValue("Gild", rank + 4);
    }
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class GongPingGu() : PathVitalGu(1)
{
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.LuDao];
    public override bool GainsBlock => true;
    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
        [.. base.AdditionalHoverTips, HoverTipFactory.FromPower<RuleChainPower>()];
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new BlockVar(11m, ValueProp.Move), new PowerVar<LuDaoDaoHenPower>(1m), new PowerVar<RuleChainPower>(2), new CardsVar(1)];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        bool behind = CombatState!.Enemies.Any(e => e.IsAlive && e.Block > Owner.Creature.Block);
        await Guard(play);
        await Give<LuDaoDaoHenPower>(context);
        await Give<RuleChainPower>(context);
        if (behind) await Draw(context);
    }

    protected override void Grow(int rank)
    {
        SetValue("Block", rank + 10);
        SetPower<LuDaoDaoHenPower>(rank >= 9 ? 3 : rank >= 6 ? 2 : 1);
        SetPower<RuleChainPower>(rank >= 9 ? 4 : rank >= 5 ? 3 : 2);
        SetValue("Cards", rank >= 7 ? 3 : rank >= 4 ? 2 : 1);
    }
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class TianYuanBaoHuangLian() : PathVitalGu(0)
{
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.MuDao];
    protected override IEnumerable<IHoverTip> AdditionalHoverTips => [.. base.AdditionalHoverTips, HoverTipFactory.FromPower<HuiChunPower>()];
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new PowerVar<MuDaoDaoHenPower>(1m), new HealVar(2m), new EnergyVar(1), new PowerVar<HuiChunPower>(1)];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        await Give<MuDaoDaoHenPower>(context);
        await CreatureCmd.Heal(Owner.Creature, DynamicVars["Heal"].BaseValue);
        await PlayerCmd.GainEnergy(DynamicVars.Energy.BaseValue, Owner);
        await Give<HuiChunPower>(context);
    }

    protected override void Grow(int rank)
    {
        SetValue("Heal", 2 + rank / 2);
        SetPower<MuDaoDaoHenPower>(rank >= 7 ? 3 : rank >= 3 ? 2 : 1);
        SetValue("Energy", rank >= 5 ? 2 : 1);
        SetPower<HuiChunPower>(rank >= 9 ? 3 : rank >= 4 ? 2 : 1);
    }
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class QiXiangJiuChong() : PathVitalGu(0)
{
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.ShiDao];
    protected override IEnumerable<IHoverTip> AdditionalHoverTips => [.. base.AdditionalHoverTips, HoverTipFactory.FromCard<PinChang>()];
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new EnergyVar(1), new PowerVar<VigorPower>(5m), new PowerVar<ShiDaoDaoHenPower>(1m)];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        await PlayerCmd.GainEnergy(DynamicVars.Energy.BaseValue, Owner);
        await Give<VigorPower>(context);
        await Give<ShiDaoDaoHenPower>(context);
        await CardPileCmd.AddGeneratedCardToCombat(CombatState!.CreateCard<PinChang>(Owner), PileType.Hand, Owner);
    }

    protected override void Grow(int rank)
    {
        SetPower<VigorPower>(rank + 4);
        SetPower<ShiDaoDaoHenPower>(rank >= 9 ? 3 : rank >= 5 ? 2 : 1);
        SetValue("Energy", rank >= 7 ? 2 : 1);
    }
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class DiLiGu() : PathVitalGu(0)
{
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.TuDao];
    public override bool GainsBlock => true;
    protected override IEnumerable<IHoverTip> AdditionalHoverTips => [.. base.AdditionalHoverTips, HoverTipFactory.FromPower<HuiChunPower>()];
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new PowerVar<TuDaoDaoHenPower>(1m), new BlockVar(8m, ValueProp.Move), new PowerVar<JiTuPower>(5m)];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        var planted = PileType.Hand.GetPile(Owner).Cards.Any(c => GuZhenRenTagRules.HasEffectiveTag(c, GuZhenRenTags.MuDao));
        await Give<TuDaoDaoHenPower>(context);
        await Guard(play);
        await Give<JiTuPower>(context);
        await EarthGuard.Start(context, this);
        if (planted) await PowerCmd.Apply<HuiChunPower>(context, Owner.Creature, 1, Owner.Creature, this);
    }

    protected override void Grow(int rank)
    {
        SetValue("Block", rank + 7);
        SetPower<TuDaoDaoHenPower>(rank >= 9 ? 3 : rank >= 5 ? 2 : 1);
        SetPower<JiTuPower>(rank + 4);
    }
}

// Snapshot the enemy's move before the first hit. A stolen strike may be turned on a different enemy.
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class QieXiGu() : PathVitalGu(1, CardType.Attack)
{
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.TouDao];
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new PowerVar<TouDaoDaoHenPower>(1m), new DamageVar(4m, ValueProp.Move), new EnergyVar(1)];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        ArgumentNullException.ThrowIfNull(play.Target);
        bool opening = play.Target.GetPower<WeakPower>() != null || play.Target.GetPower<VulnerablePower>() != null ||
            play.Target.GetPowerAmount<StrengthPower>() < 0;
        await Give<TouDaoDaoHenPower>(context);
        await Theft.Snatch(context, play);
        if (play.Target.IsAlive && Owner.Creature.IsAlive) await Hit(context, play, 2);
        if (opening) await PlayerCmd.GainEnergy(DynamicVars.Energy.BaseValue, Owner);
    }

    protected override void Grow(int rank)
    {
        SetValue("Damage", 4 + rank / 2);
        SetPower<TouDaoDaoHenPower>(1 + (rank - 1) / 2);
        SetValue("Energy", rank >= 7 ? 2 : 1);
    }
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class HongYunGu() : PathVitalGu(0, CardType.Power)
{
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.YunDao];
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new PowerVar<YunDaoDaoHenPower>(3m), new PowerVar<ZhuanYunPower>(4m), new CardsVar(2)];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        await Give<YunDaoDaoHenPower>(context);
        await Give<ZhuanYunPower>(context);
        await Draw(context);
    }

    protected override void Grow(int rank)
    {
        SetPower<YunDaoDaoHenPower>(rank + 2);
        SetPower<ZhuanYunPower>(4 + rank / 2);
        SetValue("Cards", rank >= 9 ? 4 : rank >= 5 ? 3 : 2);
    }
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class XiWangGu() : PathVitalGu(0)
{
    public override IEnumerable<CardTag> Tags => [ExpansionDaoTags.RenDao];
    public override bool GainsBlock => true;
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new BlockVar(5m, ValueProp.Move), new CardsVar(1), new DynamicVar("Refine", 1m)];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        await Guard(play);
        await Draw(context);
        // No selection UI, no additional RNG. Upgrades affect combat copies only.
        HumanCard.UpgradeLeft(this, DynamicVars["Refine"].IntValue);
        var body = Owner.Creature;
        if (body.IsAlive && !body.HasPower<PassTorchPower>())
            await PowerCmd.Apply<PassTorchPower>(context, body, 1, body, this);
    }

    protected override void Grow(int rank)
    {
        SetValue("Block", rank + 4);
        SetValue("Cards", rank >= 9 ? 3 : rank >= 6 ? 2 : 1);
        SetValue("Refine", 1 + (rank - 1) / 3);
    }
}
