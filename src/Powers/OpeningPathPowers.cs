using GZR_KZB.Assets;
using GZR_KZB.Cards;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Content;
using STS2RitsuLib.Scaffolding.Content.Patches;

namespace GZR_KZB.Powers;

// The game's temporary-power bookkeeping adds real Thorns, including stacked copies,
// then subtracts only those stacks after the enemy turn. Keep our own origin for the tooltip.
[RegisterPower]
public sealed class StartRibsPower : TemporaryThornsPower, IModPowerAssetOverrides
{
    public override AbstractModel OriginModel => ModelDb.Card<StartRibs>();
    public PowerAssetProfile AssetProfile => new(
        ModAssetPaths.PowerIcon(nameof(JianJiaoFormPower)), ModAssetPaths.PowerIcon("JianJiaoFormPower_p"));
    public string? CustomIconPath => AssetProfile.IconPath;
    public string? CustomBigIconPath => AssetProfile.BigIconPath;
}

[RegisterPower]
public sealed class StartFortunePower : ModPowerTemplate
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;
    public override PowerAssetProfile AssetProfile => new(
        ModAssetPaths.PowerIcon(nameof(LinkedLuckPower)), ModAssetPaths.PowerIcon("LinkedLuckPower_p"));

    private CardPile? _drawPath;
    internal CardModel? TopCardPath { get; private set; }

    public override LocString Description
    {
        get
        {
            var text = base.Description;
            text.Add("TopCard", TopCardPath?.Title ?? "—");
            return text;
        }
    }

    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
        TopCardPath is { } top ? [HoverTipFactory.FromCard(top)] : [];

    public override Task AfterApplied(Creature? applier, CardModel? cardSource)
    {
        _drawPath = PileType.Draw.GetPile(Owner.Player!);
        TopCardPath = _drawPath.Cards.FirstOrDefault();
        if (TopCardPath == null) return PowerCmd.Remove(this);
        _drawPath.ContentsChanged += ChangedPath;
        Removed += DetachPath;
        return Task.CompletedTask;
    }

    // Check instance identity, not card ID: even another copy of the same card ends the reveal.
    // Listen to the pile itself for insertions above the card as well as ordinary draws.
    private Task CheckTopPath() => TopCardPath != null && !ReferenceEquals(TopCardPath, _drawPath?.Cards.FirstOrDefault())
        ? PowerCmd.Remove(this) : Task.CompletedTask;

    private void ChangedPath() => _ = TaskHelper.RunSafely(CheckTopPath());

    public override Task AfterShuffle(PlayerChoiceContext context, Player shuffler) => CheckTopPath();

    public override Task AfterCardPlayed(PlayerChoiceContext context, CardPlay play) => CheckTopPath();

    private void DetachPath()
    {
        Removed -= DetachPath;
        if (_drawPath != null) _drawPath.ContentsChanged -= ChangedPath;
        _drawPath = null;
        TopCardPath = null;
    }
}
