using Godot;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Screens.ScreenContext;

namespace GZR_KZB.Core;

// Local aiming only. The panel sends the target's combat id through QiAction;
// a card effect using this picker must sync its answer in its own choice context.
internal static class QiPicker
{
    // The run-wide target manager retains its last filter even after cancellation.
    // Capture only ids, never the room, the hand, or the previous combat's entities.
    private static Func<Node, bool> Filter(uint?[] ids) => node => node is NCreature enemy &&
        enemy.Entity.IsHittable && ids.Contains(enemy.Entity.CombatId);

    internal static async Task<Creature?> Choose(Player player, Control source, Func<bool> cancel)
    {
        if (NCombatRoom.Instance is not { } room || NTargetManager.Instance is not { IsInSelection: false } aim || cancel())
            return null;
        var targets = QiAction.Targets(player).ToArray();
        if (targets.Length <= 1) return targets.FirstOrDefault();

        bool pad = NControllerManager.Instance?.IsUsingDirectionalNavigation == true;
        var hits = targets.Select(t => room.GetCreatureNode(t)?.Hitbox).OfType<Control>().ToArray();
        if (hits.Length == 0) return null;
        bool Cancel() => !GodotObject.IsInstanceValid(room) || !room.IsInsideTree() || NCombatRoom.Instance != room ||
            !GodotObject.IsInstanceValid(source) || !source.IsInsideTree() || cancel() || !targets.Any(t => t.IsAlive);
        try
        {
            aim.StartTargeting(TargetType.AnyEnemy, source.GetGlobalRect().GetCenter(),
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
                    if (GodotObject.IsInstanceValid(source) && source.IsVisibleInTree()) source.GrabFocus();
                    else room.DefaultFocusedControl.GrabFocus();
                }
            }
        }
    }
}
