using GZR_KZB.Cards;
using GZR_KZB.Powers;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Interop.AutoRegistration;

namespace GZR_KZB.Relics;

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class DangHunShan : PathHeirloom
{
    public override CardTag PathTag => ExpansionDaoTags.HunDao;
    public override RelicRarity Rarity => RelicRarity.Rare;
    protected override async Task Resolve(PlayerChoiceContext context)
    {
        var card = Owner.Creature.CombatState!.CreateCard<DanShiGu>(Owner);
        await CardPileCmd.AddGeneratedCardToCombat(card, PileType.Hand, Owner);
    }
}

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class MiHunHu : PathHeirloom
{
    public override CardTag PathTag => ExpansionDaoTags.HunDao;
    public override RelicRarity Rarity => RelicRarity.Uncommon;
    protected override bool Qualifies(CardPlay play, int pathPlays) => Owner.Creature.HasPower<SoulRefinePower>();
    protected override async Task Resolve(PlayerChoiceContext context)
    {
        await CreatureCmd.GainBlock(Owner.Creature, 5, ValueProp.Unpowered, null);
        await PlayerCmd.GainEnergy(1, Owner);
    }
}

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class HunHe : PathHeirloom
{
    public override CardTag PathTag => ExpansionDaoTags.HunDao;
    public override RelicRarity Rarity => RelicRarity.Common;
    protected override bool Qualifies(CardPlay play, int pathPlays) => pathPlays == 2;
    protected override Task Resolve(PlayerChoiceContext context) => SoulBeastPower.Rally(context, Owner.Creature, 1);
}

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class YouHunZhenChuan : PathHeirloom
{
    public override CardTag PathTag => ExpansionDaoTags.HunDao;
    public override RelicRarity Rarity => RelicRarity.Event;
    public override bool IsAllowedInShops => false;
    protected override bool IsAllowedInternal(IRunState runState) => false;
    protected override bool Qualifies(CardPlay play, int pathPlays) => play.Card is AbstractShaZhaoCard;
    protected override Task Resolve(PlayerChoiceContext context) => PlayerCmd.GainEnergy(1, Owner);
}
