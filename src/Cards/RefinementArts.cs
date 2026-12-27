using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Interop.AutoRegistration;

namespace GZR_KZB.Cards;

internal static class RefiningMaterials
{
    internal static bool IsToken(CardModel card) => card is ChiRenToken or YuYiToken;

    // Only a card that actually left this hand for the Exhaust Pile pays the cost.
    internal static async Task<CardModel?> ExhaustOne(PlayerChoiceContext context, CardModel source,
        Func<CardModel, bool> eligible, LocString? prompt = null)
    {
        var hand = PileType.Hand.GetPile(source.Owner);
        if (!hand.Cards.Any(eligible)) return null;
        var prefs = new CardSelectorPrefs(prompt ?? CardSelectorPrefs.ExhaustSelectionPrompt, 0, 1);
        var chosen = (await CardSelectCmd.FromHand(context, source.Owner, prefs, eligible, source)).FirstOrDefault();
        if (chosen == null || chosen.Pile != hand || !eligible(chosen)) return null;
        await CardCmd.Exhaust(context, chosen);
        return chosen.Pile == PileType.Exhaust.GetPile(source.Owner) ? chosen : null;
    }
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class FanRanGu() : RefiningCard(0, CardType.Skill, CardRarity.Common, TargetType.Self)
{
    public override int Rank => 2;
    public override bool GainsBlock => true;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(4, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, play);
        var product = await RefiningMaterials.ExhaustOne(context, this,
            static card => card is YueMangGu or YueNiShang or YueXuanGu or YueHenGu);
        if (product != null)
        {
            // Combat instances only. Little Light stands in for the unavailable Trace Stone.
            var combat = CombatState!;
            var moonlight = combat.CreateCard<Gu.YueGuangGu>(Owner);
            moonlight.EnergyCost.SetThisTurnOrUntilPlayed(0, reduceOnly: true);
            List<CardModel> materials = [moonlight];
            switch (product)
            {
                case YueMangGu:
                    materials.Add(combat.CreateCard<Gu.XiaoGuangGu>(Owner));
                    materials.Add(combat.CreateCard<Gu.XiaoGuangGu>(Owner));
                    break;
                case YueNiShang: materials.Add(combat.CreateCard<Gu.YuPiGu>(Owner)); break;
                case YueXuanGu: materials.Add(combat.CreateCard<XuanFengGu>(Owner)); break;
                case YueHenGu: materials.Add(combat.CreateCard<Gu.XiaoGuangGu>(Owner)); break;
            }
            foreach (var card in materials)
            {
                card.AddKeyword(CardKeyword.Exhaust);
                await CardPileCmd.AddGeneratedCardToCombat(card, PileType.Hand, Owner);
            }
        }
        await Refine.Add(context, this, 1);
    }
    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(3);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class HuiRong() : RefiningCard(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy)
{
    public override int Rank => 0;
    public override bool GainsBlock => true;
    public override IEnumerable<CardTag> Tags => [ExpansionDaoTags.LianDao, GuZhenRenTags.TouDao];
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new DamageVar(8, ValueProp.Move), new DynamicVar("Steal", 6), new CardsVar(2)];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        await StealBlock(context, play);
        if (await RefiningMaterials.ExhaustOne(context, this, RefiningMaterials.IsToken) != null)
            await CardPileCmd.Draw(context, DynamicVars.Cards.BaseValue, Owner);
        await Refine.Add(context, this, 1);
        if (play.Target!.IsAlive)
            await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, play).Targeting(play.Target).Execute(context);
    }
    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(3);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class XueLian() : RefiningCard(0, CardType.Skill, CardRarity.Common, TargetType.Self)
{
    public override int Rank => 0;
    public override IEnumerable<CardTag> Tags => [ExpansionDaoTags.LianDao, GuZhenRenTags.XueDao];
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    public override bool CanBeGeneratedInCombat => false;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar(1)];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        var body = Owner.Creature;
        var paid = false;
        if (body.CurrentHp > 2)
        {
            // Keep prevention and HP-loss hooks, but never scale this payment as an attack.
            var loss = await CreatureCmd.Damage(context, new[] { body }, 2,
                ValueProp.Unblockable | ValueProp.Unpowered, body, this, play, ModifyDamageHookType.Cap);
            if (!body.IsAlive) return;
            paid = loss.Any(hit => hit.Receiver == body && hit.UnblockedDamage > 0);
        }
        var drawn = await CardPileCmd.Draw(context, DynamicVars.Cards.BaseValue, Owner);
        if (paid) RefiningHand.UpgradeHeld(this, drawn);
        await Refine.Add(context, this, paid ? 2 : 1);
    }
    protected override void OnUpgrade() => DynamicVars.Cards.UpgradeValueBy(1);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class MoHua() : RefiningCard(0, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
{
    public override int Rank => 0;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(5, ValueProp.Move | ValueProp.Unblockable)];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        await Refine.Add(context, this, play.Target!.Block > 0 ? 2 : 1);
        await Shazhao.ExtensionShaZhaoCardBase.PiercingHit(this, context, play, DynamicVars.Damage.BaseValue);
    }
    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(3);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class BaiZhanBuDaiGu() : RefiningCard(0, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    public override int Rank => 5;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    public override bool CanBeGeneratedInCombat => false;

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        await Refine.Add(context, this, 3);
        if (IsUpgraded) await CardPileCmd.Draw(context, 1, Owner);
    }
    protected override void OnUpgrade() { }
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class LeiLian() : RefiningCard(1, CardType.Attack, CardRarity.Uncommon, TargetType.AllEnemies)
{
    public override int Rank => 0;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(3, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        var hits = Refine.Heat(Owner.Creature) > 0 ? 3 : 2;
        await Refine.Add(context, this, 1);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, play)
            .TargetingAllOpponents(CombatState!).WithHitCount(hits).Execute(context);
    }
    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(1);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class XueBenGu() : RefiningCard(1, CardType.Skill, CardRarity.Rare, TargetType.Self)
{
    public override int Rank => IsUpgraded ? 7 : 6;
    public override bool GainsBlock => true;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    public override IEnumerable<CardTag> Tags => [ExpansionDaoTags.LianDao, GuZhenRenTags.XueDao];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(8, ValueProp.Move)];

    // Copies must not form a loop with the original Blood Asset.
    internal static CardModel? Recoverable(IEnumerable<CardModel> pile) =>
        pile.LastOrDefault(RefiningMaterials.IsToken) ?? pile.LastOrDefault(c => c is RefiningCard and not XueBenGu);

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, play);
        var saved = Recoverable(PileType.Exhaust.GetPile(Owner).Cards);
        if (saved != null) await CardPileCmd.Add(saved, PileType.Hand);
        await Refine.Add(context, this, 1);
    }
    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(4);
}

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class LianJi() : RefiningCard(0, CardType.Skill, CardRarity.Rare, TargetType.Self)
{
    public override int Rank => 0;
    public override bool GainsBlock => true;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(5, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        var body = Owner.Creature;
        PowerModel?[] burdens = [body.GetPower<WeakPower>(), body.GetPower<VulnerablePower>(), body.GetPower<FrailPower>()];
        var heat = 0;
        foreach (var power in burdens)
        {
            if (power is not { Amount: > 0 } || !body.Powers.Contains(power)) continue;
            var before = power.Amount;
            if (await PowerCmd.ModifyAmount(context, power, -1, body, this) < before) heat++;
        }
        await CreatureCmd.GainBlock(body, DynamicVars.Block, play);
        await Refine.Mark(context, this, 1);
        if (heat > 0) await Refine.Add(context, this, heat);
    }
    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(3);
}
