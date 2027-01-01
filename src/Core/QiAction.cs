using System.Text.Json;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Runs;
using STS2RitsuLib.Networking.ManagedActions;

namespace GZR_KZB.Core;

// Append only: the first four values are already present in recorded qi_sea_v1 actions.
internal enum QiCommand { Inhale = 1, Vent, Absorb, Split, Order, Flip, Place, Delegate, Detonate, Drain, Hide }

internal static class QiAction
{
    // The panel never picks cards or spends a charge locally. The queue supplies both
    // the authenticated owner and the context for the native, synchronized card selectors.
    private readonly record struct Request(QiCommand Command, uint? Target, bool Keep);
    private static readonly RitsuLibManagedNetActionDescriptor<Request> Action = new(
        Entry.ModId, "qi_sea_v1", static x => JsonSerializer.SerializeToUtf8Bytes(x),
        static bytes => JsonSerializer.Deserialize<Request>(bytes), Execute, GameActionType.CombatPlayPhaseOnly);

    internal static void Register() => RitsuLibManagedNetActions.Register(Action);

    private static bool Playing(Player player) => player.Creature.IsAlive &&
        player.Creature.CombatState is { CurrentSide: CombatSide.Player } &&
        player.PlayerCombatState?.Phase == PlayerTurnPhase.Play &&
        CombatManager.Instance is { IsInProgress: true, IsOverOrEnding: false } combat &&
        combat.IsPartOfPlayerTurn(player) && !combat.IsPlayerReadyToEndTurn(player) && QiSea.Visible(player);

    // PlayerActionsDisabled is local (e.g. a teammate has already clicked End Turn).
    // Never use it, LocalContext, or a screen/hand node to gate a received action.
    internal static bool CanStart(Player player) => LocalContext.IsMe(player) && Playing(player) &&
        !CombatManager.Instance.PlayerActionsDisabled && RunManager.Instance.NetService.Type != NetGameType.Replay;

    internal static IEnumerable<Creature> Targets(Player player)
    {
        if (player.Creature.CombatState is not { } state) yield break;
        foreach (var enemy in state.HittableEnemies)
            if (enemy is { IsEnemy: true, IsAlive: true, CombatId: not null } &&
                Hook.ShouldAllowTargeting(state, enemy, out _)) yield return enemy;
    }

    // These commands carry no preselected object. Their choices run on the owning
    // player's queue, not in the HUD. Share the checks between the HUD and all peers.
    internal static bool Available(Player player, QiCommand command) => command switch
    {
        QiCommand.Inhale => QiSea.CanInhale(player),
        QiCommand.Absorb => QiSea.CanAbsorb(player),
        QiCommand.Order => QiArts.CanOrder(player),
        QiCommand.Flip => QiArts.CanFlip(player),
        QiCommand.Place => QiArts.CanPlace(player),
        QiCommand.Delegate => QiArts.CanDelegate(player),
        QiCommand.Detonate => QiHarvest.CanDetonate(player),
        QiCommand.Drain => QiDuke.CanDrain(player),
        QiCommand.Hide => QiHeirlooms.CanHide(player),
        _ => false
    };

    private static bool Valid(Player player, Request request, out Creature? target)
    {
        target = null;
        if (request.Command is not (QiCommand.Vent or QiCommand.Split))
            return request.Target == null && !request.Keep && Available(player, request.Command);
        if (request.Target is not { } id || !QiSea.CanVent(player)) return false;
        if (request.Command == QiCommand.Split && !QiSea.CanSplit(player)) return false;
        if (request.Keep && !QiSea.CanKeep(player)) return false;
        target = Targets(player).FirstOrDefault(enemy => enemy.CombatId == id);
        return target != null;
    }

    internal static bool Submit(Player player, QiCommand command, Creature? target = null, bool keep = false)
    {
        var request = new Request(command, target?.CombatId, keep);
        return CanStart(player) && Valid(player, request, out var current) && current == target &&
            RitsuLibManagedNetActions.Request(RunManager.Instance, Action, request, player.NetId);
    }

    private static Task Execute(RitsuLibManagedNetActionContext<Request> action)
    {
        var player = action.Player;
        var msg = action.Message;
        if (!Playing(player) || !Valid(player, msg, out var target)) return Task.CompletedTask;
        return msg.Command switch
        {
            QiCommand.Inhale => QiSea.ManualInhale(action.PlayerChoiceContext, player),
            QiCommand.Vent or QiCommand.Split when target != null =>
                QiSea.ManualVent(action.PlayerChoiceContext, player, target, msg.Keep, msg.Command == QiCommand.Split),
            QiCommand.Absorb => QiSea.ManualAbsorb(action.PlayerChoiceContext, player),
            QiCommand.Order => QiArts.Order(action.PlayerChoiceContext, player),
            QiCommand.Flip => QiArts.Flip(action.PlayerChoiceContext, player),
            QiCommand.Place => QiArts.Place(action.PlayerChoiceContext, player),
            QiCommand.Delegate => QiArts.DelegateCard(action.PlayerChoiceContext, player),
            QiCommand.Detonate => QiHarvest.Detonate(action.PlayerChoiceContext, player),
            QiCommand.Drain => QiDuke.Drain(action.PlayerChoiceContext, player),
            QiCommand.Hide => QiHeirlooms.Hide(action.PlayerChoiceContext, player),
            _ => Task.CompletedTask
        };
    }
}
