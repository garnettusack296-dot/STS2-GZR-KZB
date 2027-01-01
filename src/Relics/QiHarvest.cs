using GZR_KZB.Cards;
using GZR_KZB.Core;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves.Runs;
using STS2RitsuLib.Interop.AutoRegistration;

namespace GZR_KZB.Relics;

// Only growth and the final decision persist. The combat host, counters and
// choice context must never follow a player through a save or into another fight.
[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class QiGongGuo : ExtensionRelicBase
{
    internal const int AvatarBranch = 1, PlotBranch = 2;
    internal const int Bloom = 10, Ripe = 20;
    public override RelicRarity Rarity => RelicRarity.Event;
    public override bool IsAllowedInShops => false;
    protected override bool IsAllowedInternal(IRunState runState) => false;
    public override bool ShowCounter => true;
    public override int DisplayAmount => Growth;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar(nameof(Growth), 0), new RouteVar()];

    [SavedProperty]
    public int Growth
    {
        get => DynamicVars[nameof(Growth)].IntValue;
        set
        {
            AssertMutable();
            DynamicVars[nameof(Growth)].BaseValue = Math.Clamp(value, 0, Ripe);
            InvokeDisplayAmountChanged();
        }
    }

    private int _branch;
    [SavedProperty]
    public int Branch
    {
        get => _branch;
        set
        {
            AssertMutable();
            _branch = value is AvatarBranch or PlotBranch ? value : 0;
            InvokeDisplayAmountChanged();
        }
    }

    private sealed class RouteVar() : DynamicVar("FruitRoute", 0)
    {
        public override string ToString()
        {
            CardModel? route = (_owner as QiGongGuo)?.Branch switch
            {
                AvatarBranch => ModelDb.Card<InquiryQiAvatar>(),
                PlotBranch => ModelDb.Card<InquiryQiPlot>(),
                _ => null
            };
            if (route == null) return new LocString("relics", "GZR_KZB_RELIC_QI_GONG_GUO.growing").GetFormattedText();
            return $"[gold]{route.Title}[/gold]\n" + new LocString("cards", route.Id.Entry + ".description").GetFormattedText();
        }
    }

    public override Task BeforeCombatStart()
    {
        QiHarvest.Begin(this);
        return Task.CompletedTask;
    }

    public override Task AfterPlayerTurnStartLate(PlayerChoiceContext context, Player player) =>
        player == Owner ? QiHarvest.Turn(context, this) : Task.CompletedTask;

    public override Task AfterCombatEnd(CombatRoom room) => QiHarvest.End(Owner);
    public override Task AfterRemoved() => QiHarvest.End(Owner);
}
