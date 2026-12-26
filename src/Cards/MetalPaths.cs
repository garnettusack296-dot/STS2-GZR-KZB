using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Interop.AutoRegistration;
using R = MegaCrit.Sts2.Core.Entities.Cards.CardRarity;
using C = MegaCrit.Sts2.Core.GameActions.Multiplayer.PlayerChoiceContext;

namespace GZR_KZB.Cards;

// Shared command plumbing only. Conditions are evaluated before a hit changes the target.
public abstract class TemperedGu(int cost, R rarity, int rank, bool attack = false, bool targeted = false)
    : ExtensionGuCardBase(cost, attack ? CardType.Attack : CardType.Skill, rarity,
        attack || targeted ? TargetType.AnyEnemy : TargetType.Self)
{
    public override int Rank => rank;
    protected static DamageVar Hit(int n) => new(n, ValueProp.Move);
    protected static BlockVar Guard(int n) => new(n, ValueProp.Move);
    protected bool Has<T>() where T : PowerModel => Owner.Creature.GetPower<T>() != null;
    protected Task Strike(C context, CardPlay play, int hits = 1) => DamageCmd.Attack(DynamicVars.Damage.BaseValue)
        .FromCard(this, play).Targeting(play.Target!).WithHitCount(hits).WithHitFx("vfx/vfx_attack_slash").Execute(context);
    protected Task Protect(CardPlay play) => CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block.BaseValue, DynamicVars.Block.Props, play);
    protected Task Grant<T>(C context) where T : PowerModel =>
        PowerCmd.Apply<T>(context, Owner.Creature, DynamicVars[typeof(T).Name].BaseValue, Owner.Creature, this);
    protected Task Afflict<T>(C context, CardPlay play) where T : PowerModel => play.Target is { IsAlive: true } target
        ? PowerCmd.Apply<T>(context, target, DynamicVars[typeof(T).Name].BaseValue, Owner.Creature, this) : Task.CompletedTask;
    protected void Boost(string key, int amount) => DynamicVars[key].UpgradeValueBy(amount);
}

public abstract class MetalGu(int cost, R rarity, int rank, bool attack = false) : TemperedGu(cost, rarity, rank, attack)
{
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.JinDao];
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class JinZhenGu() : MetalGu(1, R.Common, 2, true)
{
    protected override IEnumerable<DynamicVar> CanonicalVars => [Hit(4)];
    protected override async Task OnPlay(C c, CardPlay p)
    {
        if (!MetalForge.CanStrike(p)) return;
        int hits = Has<JinDaoDaoHenPower>() ? 4 : 3;
        await MetalForge.Sunder(c, p, p.Target!, 3);
        if (MetalForge.CanStrike(p)) await Strike(c, p, hits);
    }
    protected override void OnUpgrade() => Boost("Damage", 1);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class JinGangGu() : MetalGu(1, R.Uncommon, 3)
{
    public override bool GainsBlock => true;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars => [Guard(10), PowerVarWithTip<JinDaoDaoHenPower>(2)];
    protected override async Task OnPlay(C c, CardPlay p)
    {
        await Protect(p);
        await Grant<JinDaoDaoHenPower>(c);
        await MetalForge.Forge(c, p);
    }
    protected override void OnUpgrade() { Boost("Block", 2); Boost("JinDaoDaoHenPower", 1); }
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class TieShouGu() : MetalGu(1, R.Common, 3, true)
{
    public override bool GainsBlock => true;
    protected override IEnumerable<DynamicVar> CanonicalVars => [Hit(8), Guard(7)];
    protected override async Task OnPlay(C c, CardPlay p)
    {
        await Protect(p);
        if (MetalForge.CanStrike(p))
        {
            await MetalForge.Sunder(c, p, p.Target!, 4);
            if (MetalForge.CanStrike(p)) await Strike(c, p);
        }
        await MetalForge.Forge(c, p);
    }
    protected override void OnUpgrade() { Boost("Damage", 2); Boost("Block", 2); }
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class TongPiGu() : MetalGu(0, R.Common, 3)
{
    public override bool GainsBlock => true;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars => [Guard(5), PowerVarWithTip<DexterityPower>(1)];
    protected override async Task OnPlay(C c, CardPlay p)
    {
        await Protect(p);
        await Grant<DexterityPower>(c);
        await MetalForge.Forge(c, p);
    }
    protected override void OnUpgrade() => Boost("Block", 3);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class YanChiGu() : MetalGu(1, R.Common, 4)
{
    public override bool GainsBlock => true;
    protected override IEnumerable<DynamicVar> CanonicalVars => [Guard(9)];
    protected override async Task OnPlay(C c, CardPlay p)
    {
        int count = Owner.Creature.Block > 0 ? 2 : 1;
        await Protect(p);
        await MetalForge.Forge(c, p);
        if (MetalForge.Live(p)) await CardPileCmd.Draw(c, count, Owner);
    }
    protected override void OnUpgrade() => Boost("Block", 3);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class JinLvYiGu() : MetalGu(2, R.Uncommon, 4)
{
    public override bool GainsBlock => true;
    protected override IEnumerable<DynamicVar> CanonicalVars => [Guard(20), PowerVarWithTip<JinDaoDaoHenPower>(2)];
    protected override async Task OnPlay(C c, CardPlay p)
    {
        await Grant<JinDaoDaoHenPower>(c);
        await Protect(p);
        await MetalForge.Forge(c, p);
    }
    protected override void OnUpgrade() => Boost("Block", 5);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class JinLongGu() : MetalGu(2, R.Rare, 4, true)
{
    protected override IEnumerable<DynamicVar> CanonicalVars => [Hit(21), new DynamicVar("Bonus", 14)];
    protected override async Task OnPlay(C c, CardPlay p)
    {
        if (!MetalForge.CanStrike(p)) return;
        bool armored = Owner.Creature.Block >= 8;
        var bonus = armored ? DynamicVars["Bonus"].BaseValue : 0;
        if (armored) await MetalForge.Sunder(c, p, p.Target!, 10);
        if (MetalForge.CanStrike(p))
            await DamageCmd.Attack(DynamicVars.Damage.BaseValue + bonus).FromCard(this, p).Targeting(p.Target!).Execute(c);
    }
    protected override void OnUpgrade() { Boost("Damage", 6); Boost("Bonus", 4); }
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class JinZhongZhaoGu() : MetalGu(2, R.Uncommon, 4)
{
    public override bool GainsBlock => true;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Retain];
    protected override IEnumerable<DynamicVar> CanonicalVars => [Guard(18)];
    protected override async Task OnPlay(C c, CardPlay p)
    {
        await Protect(p);
        if (Has<JinDaoDaoHenPower>()) await Protect(p);
        await MetalForge.Forge(c, p);
    }
    protected override void OnUpgrade() => Boost("Block", 3);
}

public abstract class BoneGu(int cost, R rarity, int rank, bool targeted = false) : TemperedGu(cost, rarity, rank, targeted: targeted)
{
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.GuDao];
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class GuZhuGu() : BoneGu(0, R.Common, 1)
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar(1)];
    protected override async Task OnPlay(C c, CardPlay p)
    {
        var bone = PileType.Discard.GetPile(Owner).Cards.LastOrDefault(card =>
            card is not BoneVolley && GuZhenRenTagRules.HasEffectiveTag(card, GuZhenRenTags.GuDao));
        if (bone != null) await CardPileCmd.Add(bone, PileType.Hand);
        await CardPileCmd.Draw(c, DynamicVars.Cards.IntValue, Owner);
        BoneArms.Hone(this);
    }
    protected override void OnUpgrade() => Boost("Cards", 1);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class JingTieGuGu() : BoneGu(1, R.Common, 4)
{
    public override bool GainsBlock => true;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars => [Guard(10), PowerVarWithTip<GuDaoDaoHenPower>(1)];
    protected override async Task OnPlay(C c, CardPlay p)
    {
        await BoneArms.Equip(c, this);
        await Protect(p);
        await Grant<GuDaoDaoHenPower>(c);
    }
    protected override void OnUpgrade() => Boost("Block", 4);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class GuYiGu() : BoneGu(1, R.Uncommon, 4)
{
    public override bool GainsBlock => true;
    protected override IEnumerable<DynamicVar> CanonicalVars => [Guard(6), new CardsVar(2)];
    protected override async Task OnPlay(C c, CardPlay p)
    {
        await BoneArms.Equip(c, this);
        var bonus = Has<GuDaoDaoHenPower>() ? 4 : 0;
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block.BaseValue + bonus, DynamicVars.Block.Props, p);
        await CardPileCmd.Draw(c, DynamicVars.Cards.IntValue, Owner);
    }
    protected override void OnUpgrade() => Boost("Block", 3);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class SongGuGu() : ExtensionGuCardBase(1, CardType.Skill, CardRarity.Uncommon, TargetType.AllEnemies)
{
    public override int Rank => 5;
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.GuDao];
    protected override IEnumerable<DynamicVar> CanonicalVars => [PowerVarWithTip<WeakPower>(1), PowerVarWithTip<VulnerablePower>(2)];
    protected override async Task OnPlay(C c, CardPlay p)
    {
        bool holding = BoneArms.Holding(this);
        foreach (var enemy in CombatState!.HittableEnemies.ToArray())
        {
            await PowerCmd.Apply<WeakPower>(c, enemy, DynamicVars["WeakPower"].BaseValue, Owner.Creature, this);
            if (enemy.IsAlive) await PowerCmd.Apply<VulnerablePower>(c, enemy, DynamicVars["VulnerablePower"].BaseValue, Owner.Creature, this);
        }
        if (holding) await CardPileCmd.Draw(c, 1, Owner);
    }
    protected override void OnUpgrade() => DynamicVars["WeakPower"].UpgradeValueBy(1);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class YuGuGu() : BoneGu(2, R.Rare, 5)
{
    public override bool GainsBlock => true;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars => [Guard(8), PowerVarWithTip<GuDaoDaoHenPower>(2), PowerVarWithTip<DexterityPower>(2)];
    protected override async Task OnPlay(C c, CardPlay p)
    {
        await BoneArms.Equip(c, this);
        await Protect(p);
        await Grant<GuDaoDaoHenPower>(c);
        await Grant<DexterityPower>(c);
    }
    protected override void OnUpgrade() => Boost("DexterityPower", 1);
}

public abstract class KillingGu(int cost, R rarity, int rank, bool attack = false) : TemperedGu(cost, rarity, rank, attack)
{
    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.ShaDao];
    protected bool Wounded(CardPlay p) => p.Target!.CurrentHp * 2 <= p.Target.MaxHp;
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class ShaXinGu() : KillingGu(1, R.Common, 2)
{
    public override bool GainsBlock => true;
    protected override IEnumerable<DynamicVar> CanonicalVars => [Guard(9), PowerVarWithTip<YiPower>(1)];
    protected override async Task OnPlay(C c, CardPlay p) { await Protect(p); await Grant<YiPower>(c); }
    protected override void OnUpgrade() => Boost("Block", 3);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class ShaQiGu() : KillingGu(1, R.Uncommon, 4)
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars => [PowerVarWithTip<ShaDaoDaoHenPower>(1), PowerVarWithTip<YiPower>(2)];
    protected override async Task OnPlay(C c, CardPlay p) { await Grant<ShaDaoDaoHenPower>(c); await Grant<YiPower>(c); }
    protected override void OnUpgrade() => Boost("ShaDaoDaoHenPower", 1);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class ShaNianGu() : KillingGu(0, R.Common, 2)
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar(1), PowerVarWithTip<YiPower>(1)];
    protected override async Task OnPlay(C c, CardPlay p) { await Grant<YiPower>(c); await CardPileCmd.Draw(c, DynamicVars.Cards.IntValue, Owner); }
    protected override void OnUpgrade() => Boost("Cards", 1);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class AnShaGu() : KillingGu(1, R.Common, 3, true)
{
    protected override IEnumerable<DynamicVar> CanonicalVars => [Hit(9)];
    protected override Task OnPlay(C c, CardPlay p) => Strike(c, p, Has<YiPower>() ? 2 : 1);
    protected override void OnUpgrade() => Boost("Damage", 2);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class ZhuiMingGu() : KillingGu(1, R.Common, 3, true)
{
    protected override IEnumerable<DynamicVar> CanonicalVars => [Hit(12)];
    protected override async Task OnPlay(C c, CardPlay p)
    {
        bool chase = Wounded(p);
        await Strike(c, p);
        if (chase) await CardPileCmd.Draw(c, 2, Owner);
    }
    protected override void OnUpgrade() => Boost("Damage", 3);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class CangFengGu() : KillingGu(1, R.Uncommon, 4)
{
    public override bool GainsBlock => true;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Retain];
    protected override IEnumerable<DynamicVar> CanonicalVars => [Guard(11)];
    protected override async Task OnPlay(C c, CardPlay p) { await Protect(p); if (Has<ShaDaoDaoHenPower>()) await CardPileCmd.Draw(c, 1, Owner); }
    protected override void OnUpgrade() => Boost("Block", 3);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class SuoHouGu() : KillingGu(1, R.Common, 3, true)
{
    protected override IEnumerable<DynamicVar> CanonicalVars => [Hit(9), PowerVarWithTip<VulnerablePower>(1)];
    protected override async Task OnPlay(C c, CardPlay p) { await Strike(c, p); await Afflict<VulnerablePower>(c, p); }
    protected override void OnUpgrade() { Boost("Damage", 2); Boost("VulnerablePower", 1); }
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class JueXiGu() : KillingGu(2, R.Uncommon, 5, true)
{
    protected override IEnumerable<DynamicVar> CanonicalVars => [Hit(18)];
    protected override Task OnPlay(C c, CardPlay p) => Strike(c, p, Wounded(p) ? 2 : 1);
    protected override void OnUpgrade() => Boost("Damage", 5);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class BaiShaGu() : KillingGu(2, R.Rare, 5, true)
{
    protected override IEnumerable<DynamicVar> CanonicalVars => [Hit(7)];
    protected override Task OnPlay(C c, CardPlay p) => Strike(c, p, 3 + Math.Clamp(Owner.Creature.GetPower<YiPower>()?.Amount ?? 0, 0, 2));
    protected override void OnUpgrade() => Boost("Damage", 2);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class ChiXinShaGu() : KillingGu(2, R.Rare, 5, true)
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars => [Hit(20), PowerVarWithTip<ShaDaoDaoHenPower>(1)];
    protected override async Task OnPlay(C c, CardPlay p)
    {
        bool execute = Wounded(p);
        await Strike(c, p);
        await Grant<ShaDaoDaoHenPower>(c);
        if (execute) await Grant<ShaDaoDaoHenPower>(c);
    }
    protected override void OnUpgrade() => Boost("Damage", 6);
}
