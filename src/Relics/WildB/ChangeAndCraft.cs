using GZR_KZB.Cards;
using GZR_KZB.Core;
using GZR_KZB.Powers;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Saves.Runs;
using STS2RitsuLib.Interop.AutoRegistration;

namespace GZR_KZB.Relics;

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class ChameleonScale : OpeningFind
{
    protected override string IconFileName => "Wonder46";
    public override RelicRarity Rarity => RelicRarity.Common;

    protected override Task Open(PlayerChoiceContext context)
    {
        // Stable order on both parents; grant direct marks, not the Kai variants
        // which revert to Transformation at the beginning of the next turn.
        PowerModel[] options = [ModelDb.Power<LiDaoDaoHenPower>(), ModelDb.Power<JianDaoDaoHenPower>(),
            ModelDb.Power<YanDaoDaoHenPower>(), ModelDb.Power<XueDaoDaoHenPower>(), ModelDb.Power<ShaDaoDaoHenPower>(),
            ModelDb.Power<FengDaoDaoHenPower>(), ModelDb.Power<MuDaoDaoHenPower>(), ModelDb.Power<TuDaoDaoHenPower>(),
            ModelDb.Power<GuDaoDaoHenPower>(), ModelDb.Power<GuangDaoDaoHenPower>(), ModelDb.Power<ZhiDaoDaoHenPower>(),
            ModelDb.Power<TouDaoDaoHenPower>(), ModelDb.Power<YunDaoDaoHenPower>(), ModelDb.Power<LuDaoDaoHenPower>(),
            ModelDb.Power<ZhouDaoDaoHenPower>(), ModelDb.Power<ShiDaoDaoHenPower>(), ModelDb.Power<JinDaoDaoHenPower>()];
        var mark = Owner.RunState.Rng.CombatCardSelection.NextItem(options)!;
        return PowerCmd.Apply(context, mark.ToMutable(), Owner.Creature, 1, Owner.Creature, null);
    }
}

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class BeastKingTusk : FieldRelic
{
    protected override string IconFileName => "Wonder47";
    public override RelicRarity Rarity => RelicRarity.Uncommon;
    public override Task AfterCardPlayed(PlayerChoiceContext context, CardPlay play) =>
        play.Player == Owner && play.Card is AbstractShaZhaoCard &&
        GuZhenRenTagRules.HasEffectiveTag(play.Card, GuZhenRenTags.BianHuaDao) && FirstInFight()
            ? Grant<StrengthPower>(context, 2) : Task.CompletedTask;
}

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class RecklessTotem : FieldRelic
{
    protected override string IconFileName => "Wonder48";
    public override RelicRarity Rarity => RelicRarity.Rare;
    private HashSet<ModelId>? _paths;
    private AbstractDaoHenPower? _pending;
    protected override void ResetFight() { _paths = null; _pending = null; }

    // The mark comes from the restoration observer, not a guess based on tags.
    // Do not apply from inside Creature.PowerIncreased (a synchronous event).
    internal void Observe(AbstractDaoHenPower mark) => _pending = mark;

    internal async Task Finish()
    {
        var mark = _pending;
        _pending = null;
        if (!Active || mark == null || mark.Owner != Owner.Creature || mark.Amount <= 0 ||
            !Owner.Creature.Powers.Contains(mark)) return;
        _paths ??= [];
        if (_paths.Count >= 4 || !_paths.Add(mark.Id)) return;
        Flash();
        await PowerCmd.ModifyAmount(new ThrowingPlayerChoiceContext(), mark, 1, Owner.Creature, null);
    }
}

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class BambooWineJar : FieldRelic
{
    protected override string IconFileName => "Wonder49";
    public override RelicRarity Rarity => RelicRarity.Common;
    public override bool HasUponPickupEffect => true;
    public override async Task AfterObtained()
    {
        if (!IsMelted) await RewardsCmd.OfferCustom(Owner, [new PotionReward(Owner)]);
    }
}

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class GreasyChopsticks : FieldRelic
{
    protected override string IconFileName => "Wonder50";
    public override RelicRarity Rarity => RelicRarity.Common;
    internal int ExtraDraw() => FirstInFight() ? 1 : 0;
}

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class GluttonFeast : FieldRelic
{
    protected override string IconFileName => "Wonder51";
    public override RelicRarity Rarity => RelicRarity.Rare;
    private bool _served;
    protected override void ResetFight() => _served = false;

    // A Fatal on the last enemy can resolve after IsOverOrEnding. Like the food
    // ledger this is a permanent reward, but it is neither a second kill nor HP.
    internal int ExtraPart()
    {
        if (IsMelted || _served || !Owner.Creature.IsAlive || Owner.PlayerCombatState == null) return 0;
        _served = true;
        Flash();
        return 1;
    }
}

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class StrawSandals : FieldRelic
{
    protected override string IconFileName => "Wonder52";
    public override RelicRarity Rarity => RelicRarity.Common;
    [SavedProperty] public int LastFloor { get; set; } = -1;
    public override async Task AfterRoomEntered(AbstractRoom room)
    {
        var run = Owner.RunState;
        if (IsMelted || !Owner.Creature.IsAlive || run.CurrentMapPointHistoryEntry?.MapPointType != MapPointType.Unknown ||
            LastFloor == run.TotalFloor) return;
        LastFloor = run.TotalFloor;
        if (Owner.Creature.CurrentHp >= Owner.Creature.MaxHp) return;
        Flash();
        await CreatureCmd.Heal(Owner.Creature, 1);
    }
}

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class ScholarInkstone : FieldRelic
{
    protected override string IconFileName => "Wonder53";
    public override RelicRarity Rarity => RelicRarity.Uncommon;

    internal void Train(CardModel source)
    {
        if (source.Pile?.Type != PileType.Hand || !FirstInFight()) return;
        var other = Owner.PlayerCombatState!.Hand.Cards.LastOrDefault(c => c != source && HumanWill.Eligible(c) && c.IsUpgradable);
        if (other != null) CardCmd.Upgrade(other);
    }
}

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class EmperorCityFresco : FieldRelic
{
    protected override string IconFileName => "Wonder54";
    public override RelicRarity Rarity => RelicRarity.Rare;
    private HashSet<CardModel>? _trained;
    protected override void ResetFight() => _trained = null;
    public override Task AfterCombatEnd(CombatRoom room) { _trained = null; return Task.CompletedTask; }

    internal void Note(CardModel card)
    {
        if (!Active || !HumanWill.Eligible(card) || card is AbstractShaZhaoCard or AbstractGuWuCard or AbstractXuYingCard ||
            card.Rarity is not (CardRarity.Basic or CardRarity.Common or CardRarity.Uncommon or CardRarity.Rare) ||
            card.IsClone || card.IsDupe || card.EnergyCost.CostsX || card.EnergyCost.Canonical < 0) return;
        (_trained ??= []).Add(card);
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext context, CardPlay play)
    {
        if (play.Player != Owner || !play.Card.IsUpgraded || _trained?.Contains(play.Card) != true ||
            Owner.Creature.CombatState is not { } combat || !FirstInFight()) return;
        var copy = combat.CreateCard(play.Card.CanonicalInstance, Owner);
        copy.EnergyCost.AddUntilPlayed(-1, reduceOnly: true);
        ExhaustingCopy.Mark(copy);
        await CardPileCmd.AddGeneratedCardToCombat(copy, PileType.Hand, Owner);
    }
}

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class FurnaceAsh : OpeningFind
{
    protected override string IconFileName => "Wonder55";
    public override RelicRarity Rarity => RelicRarity.Common;
    protected override Task Open(PlayerChoiceContext context) => Grant<LuHuoPower>(context, 1);
}

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class HairyManBellows : FieldRelic
{
    protected override string IconFileName => "Wonder56";
    public override RelicRarity Rarity => RelicRarity.Uncommon;
    internal bool KeepEmber() => FirstInFight();
}

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class LongHairLid : FieldRelic
{
    protected override string IconFileName => "Wonder57";
    public override RelicRarity Rarity => RelicRarity.Rare;
    internal bool SecondProduct() => FirstInFight();
}
