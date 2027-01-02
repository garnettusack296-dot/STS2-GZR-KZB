using GZR_KZB.Core;
using GZR_KZB.Powers;
using GZR_KZB.Recipes;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves.Runs;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Interop.AutoRegistration;

namespace GZR_KZB.Relics;

public abstract class RealmRelic(int icon) : ExtensionRelicBase
{
    protected sealed override string IconFileName => $"Wonder{icon:00}";
    public sealed override RelicRarity Rarity => RelicRarity.Event;
    protected sealed override bool IsAllowedInternal(IRunState runState) => false;
    public sealed override bool IsAllowedInShops => false;

    private bool _triggered;
    public sealed override Task BeforeCombatStart()
    {
        _triggered = false;
        return Task.CompletedTask;
    }
    protected bool Available => !IsMelted && !_triggered && Owner.Creature.IsAlive;
    protected void Trigger()
    {
        _triggered = true;
        Flash();
    }
    protected void UpdateCounter()
    {
        if (IsUsedUp) Status = RelicStatus.Disabled;
        InvokeDisplayAmountChanged();
    }
}

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class LongHairNotes() : RealmRelic(67)
{
    public override async Task AfterPlayerTurnStartLate(PlayerChoiceContext context, Player player)
    {
        if (player != Owner || !Available || player.PlayerCombatState?.TurnNumber != 1) return;
        var count = player.Relics.Count(r => r is (ExtensionRecipeRelicBase or Parent.Relics.AbstractRecipeRelic)
            && !r.IsMelted && !r.IsUsedUp);
        if (count == 0) return;
        Trigger();
        await CreatureCmd.GainBlock(player.Creature, 3 * Math.Min(count, 3), ValueProp.Unpowered, null);
    }
}

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class LangYaPromise() : RealmRelic(68)
{
    [SavedProperty] public int Redeemed { get; set; }
    [SavedProperty] public int Camp { get; set; } = -1;
    public override bool IsUsedUp => Redeemed >= 3;
    public override bool ShowCounter => !IsUsedUp;
    public override int DisplayAmount => Math.Max(0, 3 - Redeemed);
    private bool _busy;

    // RestSiteRoom.EnterInternal awaits AfterRoomEntered *before* the fade-in.
    // Open the deck from a real camp action instead, never behind the curtain.
    public override Task AfterRestSiteHeal(Player player, bool isMimicked) =>
        isMimicked ? Task.CompletedTask : Honor(player, false);
    public override Task AfterRestSiteSmith(Player player) => Honor(player, true);

    private async Task Honor(Player p, bool refine)
    {
        if (p != Owner || _busy || IsUsedUp || IsMelted || p.RunState.CurrentRoom is not RestSiteRoom ||
            Camp == p.RunState.TotalFloor || !Pilgrimage.Solo(p)) return;
        _busy = true;
        try
        {
            if (refine)
            {
                if (!await PromotionSystem.TryRefine(p)) return;
            }
            else
            {
                bool Legal(CardModel c) => c.IsUpgradable && c is not AbstractBenMingGuCard;
                if (!p.Deck.Cards.Any(Legal)) return;
                var pick = (await CardSelectCmd.FromDeckGeneric(p,
                    new CardSelectorPrefs(CardSelectorPrefs.UpgradeSelectionPrompt, 1)
                    { Cancelable = true, RequireManualConfirmation = true }, Legal)).FirstOrDefault();
                if (pick == null || !p.Deck.Cards.Contains(pick) || !Legal(pick)) return;
                CardCmd.Upgrade(pick, CardPreviewStyle.EventLayout);
                if (!pick.IsUpgraded) return;
            }
            Camp = p.RunState.TotalFloor;
            Redeemed++;
            Flash();
            UpdateCounter();
        }
        finally { _busy = false; }
    }
}

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class MireJar() : RealmRelic(69) { }

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class FireflySwarm() : RealmRelic(70)
{
    public override async Task AfterPlayerTurnStartLate(PlayerChoiceContext context, Player player)
    {
        if (player != Owner || !Available || player.PlayerCombatState?.TurnNumber != 4) return;
        Trigger();
        await PlayerCmd.GainEnergy(1, Owner);
        await ShanYaoPower.Apply(context, Owner.Creature, 1, Owner.Creature, null);
    }
}

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class FrostFeather() : RealmRelic(71)
{
    public override bool TryModifyPowerAmountReceived(PowerModel power, Creature target, decimal amount,
        Creature? applier, out decimal modifiedAmount)
    {
        modifiedAmount = amount;
        if (target != Owner.Creature || !Available || power is not (WeakPower or FrailPower) || amount <= 0) return false;
        modifiedAmount = Math.Max(0, amount - 1);
        return true;
    }
    // Preview calls the modifier too. Only commit on the engine's actual
    // receipt, which runs even when the last layer was reduced to zero.
    public override Task AfterModifyingPowerAmountReceived(PowerModel power)
    {
        Trigger();
        return Task.CompletedTask;
    }
}

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class FortuneChain() : RealmRelic(72)
{
    public override decimal ModifyHandDraw(Player player, decimal count) =>
        !IsMelted && player == Owner && player.PlayerCombatState?.TurnNumber == 1 ? Math.Max(0, count - 1) : count;
    public override Task BeforeCombatStartLate()
    {
        if (!Available) return Task.CompletedTask;
        Trigger();
        return PowerCmd.Apply<StoredLuckPower>(new ThrowingPlayerChoiceContext(), Owner.Creature, 1, Owner.Creature, null);
    }
}

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class HeavenlyBell() : RealmRelic(73)
{
    public override async Task AfterPlayerTurnStartLate(PlayerChoiceContext context, Player player)
    {
        if (player != Owner || !Available || player.PlayerCombatState?.TurnNumber != 3) return;
        Trigger();
        await CreatureCmd.GainBlock(Owner.Creature, 8, ValueProp.Unpowered, null);
        if (Owner.Creature.CombatState?.Encounter?.RoomType is RoomType.Elite or RoomType.Boss)
            await CardPileCmd.Draw(context, 1, Owner);
    }
}

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class CrystalEagleEgg() : RealmRelic(74)
{
    internal const int Hatch = 6;
    [SavedProperty] public int Victories { get; set; }
    [SavedProperty] public bool Flown { get; set; }
    [SavedProperty] public int BootsUsed { get; set; }
    public override bool IsUsedUp => Flown;
    public override bool ShowCounter => !IsUsedUp;
    public override int DisplayAmount => Victories < Hatch ? Hatch - Victories : 1;
    public override LocString Title => IsMutable && Victories >= Hatch ? new LocString("relics", Id.Entry + ".eagle") : base.Title;
    public override Task AfterObtained()
    {
        BootsUsed = Owner.GetRelic<WingedBoots>()?.TimesUsed ?? 0;
        return Task.CompletedTask;
    }
    public override Task AfterCombatVictory(CombatRoom room)
    {
        if (!IsMelted && !Flown && Victories < Hatch && Owner.Creature.IsAlive)
        {
            Victories++;
            Flash();
            UpdateCounter();
        }
        return Task.CompletedTask;
    }
    public override bool ShouldAllowFreeTravel() => !Flown && !IsMelted && Victories >= Hatch &&
        Owner.RunState.CurrentActIndex is >= 0 and < 3 && Owner.RunState.Players.Count == 1;

    public override Task AfterRoomEntered(AbstractRoom room)
    {
        if (IsMelted || Flown || Owner.RunState is not RunState run || run.CurrentRoomCount > 1) return Task.CompletedTask;
        bool crossed = run.VisitedMapCoords.Count > 1 && run.Map.GetPoint(run.VisitedMapCoords[^2]) is { } last &&
            run.CurrentMapPoint is { } here && !last.Children.Contains(here);
        var boots = Owner.GetRelic<WingedBoots>();
        // If our callback runs before the boots, account for the use they are
        // about to spend. In particular the third use cannot cover two jumps.
        bool covered = crossed && boots is { IsMelted: false } && (!boots.IsUsedUp || boots.TimesUsed > BootsUsed);
        BootsUsed = covered ? Math.Max(BootsUsed + 1, boots!.TimesUsed) : boots?.TimesUsed ?? 0;
        if (!crossed || covered || !ShouldAllowFreeTravel()) return Task.CompletedTask;
        Flown = true;
        Flash();
        UpdateCounter();
        return Task.CompletedTask;
    }
}

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class DogKingWhistle() : RealmRelic(75)
{
    public override Task AfterCardPlayed(PlayerChoiceContext context, CardPlay play)
    {
        if (play.Player != Owner || !Available || ModSettingsPage.ResolvePath("enslavement") is not { } tag ||
            !GuZhenRenTagRules.HasEffectiveTag(play.Card, tag)) return Task.CompletedTask;
        Trigger();
        return SoulBeastPower.Rally(context, play.Card, 1);
    }
}

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class ThreeKingsToken() : RealmRelic(76)
{
    [SavedProperty] public int Uses { get; set; }
    public override bool IsUsedUp => Uses >= 3;
    public override bool ShowCounter => !IsUsedUp;
    public override int DisplayAmount => Math.Max(0, 3 - Uses);
    private WeakReference<CombatRoom>? _last;
    public override bool TryModifyCardRewardOptions(Player player, List<CardCreationResult> options, CardCreationOptions creation)
    {
        if (player != Owner || IsMelted || IsUsedUp || options.Count == 0 ||
            player.RunState.CurrentRoom is not CombatRoom { RoomType: RoomType.Monster } room ||
            _last != null && _last.TryGetTarget(out var last) && last == room ||
            creation.Source != CardCreationSource.Encounter || !creation.Flags.HasFlag(CardCreationFlags.IsCardReward) ||
            (creation.Flags & (CardCreationFlags.NoModifyHooks | CardCreationFlags.NoCardModelModifications)) != 0) return false;
        var valid = creation.GetPossibleCards(player).Select(c => c.Id).ToHashSet();
        var candidates = Pilgrimage.Pool(player).Where(c => valid.Contains(c.Id) && options.All(r => r.Card.Id != c.Id)).ToArray();
        if (candidates.Length == 0) return false;
        var rng = new Rng(player.RunState.Rng.Seed, $"GZR_KZB.kings.{player.RunState.TotalFloor}.{Uses}");
        options.Add(new CardCreationResult(player.RunState.CreateCard(candidates[rng.NextInt(candidates.Length)], player)));
        _last = new(room);
        Uses++;
        Flash();
        UpdateCounter();
        return true;
    }
}

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class MeritRubbing() : RealmRelic(77)
{
    internal const int Reef = 1, Ferry = 2, Hunt = 3;
    [SavedProperty] public int Contract { get; set; }
    [SavedProperty] public int Battles { get; set; }
    [SavedProperty] public bool Closed { get; set; }
    public override bool IsUsedUp => Closed;
    public override bool ShowCounter => !Closed && Contract != 0;
    public override int DisplayAmount => Closed ? 0 : Math.Max(0, (Contract == Reef ? 2 : 3) - Battles);
    protected override IEnumerable<DynamicVar> CanonicalVars => [new TaskText()];
    private sealed class TaskText() : DynamicVar("Task", 0)
    {
        public override string ToString() => _owner is MeritRubbing { IsMutable: true, Contract: > 0 } seal
            ? new LocString("relics", seal.Id.Entry + ".task" + (seal.Closed ? 0 : seal.Contract)).GetFormattedText() : "";
    }
    public override async Task AfterCombatVictory(CombatRoom room)
    {
        if (Closed || IsMelted || !Owner.Creature.IsAlive || Contract is < Reef or > Hunt) return;
        Battles++;
        var cleared = Contract switch
        {
            Reef => Battles >= 2,
            Ferry => Battles >= 3,
            _ => room.RoomType is RoomType.Elite or RoomType.Boss
        };
        Closed = cleared || Battles >= 3;
        UpdateCounter();
        if (!Closed) return;
        Flash();
        if (!cleared) return;
        if (Contract == Ferry) await CreatureCmd.GainMaxHp(Owner.Creature, 7);
        else await PlayerCmd.GainGold(Contract == Hunt ? 120 : 65, Owner);
    }
}

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class OldBrush() : RealmRelic(78)
{
    public override Task AfterCardPlayed(PlayerChoiceContext context, CardPlay play)
    {
        if (play.Player != Owner || !Available || !play.Card.IsUpgraded || play.Card.Rarity != CardRarity.Basic ||
            play.Card is AbstractBenMingGuCard) return Task.CompletedTask;
        Trigger();
        return CardPileCmd.Draw(context, 1, Owner);
    }
}
