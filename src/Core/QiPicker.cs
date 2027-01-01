using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Screens.ScreenContext;
using MegaCrit.Sts2.Core.Runs;

namespace GZR_KZB.Core;

// Choose is for local pre-queue aiming (the panel sends a combat id via QiAction).
// ChooseSynced is for an effect that already owns a player choice context.
internal static class QiPicker
{
    // The run-wide target manager retains its last filter even after cancellation.
    // Capture only ids, never the room, the hand, or the previous combat's entities.
    private static Func<Node, bool> Filter(uint?[] ids) => node => node is NCreature enemy &&
        enemy.Entity.IsHittable && ids.Contains(enemy.Entity.CombatId);

    internal static async Task<Creature?> ChooseSynced(PlayerChoiceContext context, Player player, CardModel? card = null)
    {
        var state = player.Creature.CombatState;
        bool Cancel() => state == null || player.Creature.CombatState != state || !player.Creature.IsAlive ||
            !CombatManager.Instance.IsInProgress || CombatManager.Instance.IsOverOrEnding;
        if (Cancel()) return null;
        bool Allowed(Creature target) => card == null || card.IsValidTarget(target);
        var targets = QiAction.Targets(player).Where(Allowed).ToArray();
        if (targets.Length <= 1) return targets.FirstOrDefault();

        // Synchronize the index into combat order, never a node index or screen position.
        var sync = RunManager.Instance.PlayerChoiceSynchronizer;
        var id = sync.ReserveChoiceId(player);
        await context.SignalPlayerChoiceBegun(player, PlayerChoiceOptions.None);
        int? index = null;
        try
        {
            if (LocalContext.IsMe(player) && RunManager.Instance.NetService.Type != NetGameType.Replay)
            {
                try
                {
                    var origin = QiAvatarView.Origin(player) ?? NCombatRoom.Instance?.GetCreatureNode(player.Creature)?.Hitbox;
                    if (origin != null && await Aim(origin, Cancel, targets) is { } chosen)
                        index = Array.IndexOf(targets, chosen);
                }
                catch (Exception ex) { Entry.Logger.Warn("Qi targeting cancelled: " + ex.Message); }
                sync.SyncLocalChoice(player, id, PlayerChoiceResult.FromIndex(index));
            }
            else index = (await sync.WaitForRemoteChoice(player, id)).AsIndexOrNull();
        }
        finally { await context.SignalPlayerChoiceEnded(); }
        if (Cancel() || index is not { } i || i < 0 || i >= targets.Length) return null;
        return Allowed(targets[i]) && QiAction.Targets(player).Contains(targets[i]) ? targets[i] : null;
    }

    internal static Task<Creature?> Choose(Player player, Control source, Func<bool> cancel) =>
        Aim(source, cancel, QiAction.Targets(player).ToArray());

    private static async Task<Creature?> Aim(Control source, Func<bool> cancel, Creature[] targets)
    {
        if (NCombatRoom.Instance is not { } room || NTargetManager.Instance is not { IsInSelection: false } aim || cancel())
            return null;
        if (targets.Length <= 1) return targets.FirstOrDefault();

        bool pad = NControllerManager.Instance?.IsUsingDirectionalNavigation == true;
        var hits = targets.Select(t => room.GetCreatureNode(t)?.Hitbox).OfType<Control>().ToArray();
        if (hits.Length == 0) return null;
        bool Cancel() => !GodotObject.IsInstanceValid(room) || !room.IsInsideTree() || NCombatRoom.Instance != room ||
            !GodotObject.IsInstanceValid(source) || !source.IsInsideTree() || cancel() || !targets.Any(t => t.IsAlive);
        try
        {
            var start = source is QiAvatarView avatar ? avatar.Orb : source.GetGlobalRect().GetCenter();
            aim.StartTargeting(TargetType.AnyEnemy, start,
                pad ? TargetMode.Controller : TargetMode.ClickMouseToTarget,
                Cancel, Filter(targets.Select(t => t.CombatId).ToArray()));
            if (pad)
            {
                room.RestrictControllerNavigation(hits);
                hits[0].GrabFocus();
            }
            return (await aim.SelectionFinished() as NCreature)?.Entity;
        }
        catch
        {
            if (GodotObject.IsInstanceValid(aim) && aim.IsInSelection) aim.CancelTargeting();
            throw;
        }
        finally
        {
            if (pad && GodotObject.IsInstanceValid(room) && room.IsInsideTree() && NCombatRoom.Instance == room)
            {
                room.EnableControllerNavigation();
                if (ActiveScreenContext.Instance.IsCurrent(room))
                {
                    if (GodotObject.IsInstanceValid(source) && source.IsVisibleInTree() &&
                        source.FocusMode == Control.FocusModeEnum.All) source.GrabFocus();
                    else room.DefaultFocusedControl.GrabFocus();
                }
            }
        }
    }
}
