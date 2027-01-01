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

internal enum QiCommand { Inhale = 1, Vent, Absorb, Split }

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

    private static bool Valid(Player player, Request request, out Creature? target)
    {
        target = null;
        if (request.Command is not (QiCommand.Vent or QiCommand.Split) && (request.Target != null || request.Keep)) return false;
        switch (request.Command)
        {
            case QiCommand.Inhale: return QiSea.CanInhale(player);
            case QiCommand.Absorb: return QiSea.CanAbsorb(player);
            case QiCommand.Vent or QiCommand.Split when request.Target is { } id && QiSea.CanVent(player):
                if (request.Command == QiCommand.Split && !QiSea.CanSplit(player)) return false;
                if (request.Keep && !QiSea.CanKeep(player)) return false;
                target = Targets(player).FirstOrDefault(enemy => enemy.CombatId == id);
                return target != null;
            default: return false;
        }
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
            _ => Task.CompletedTask
        };
    }
}
