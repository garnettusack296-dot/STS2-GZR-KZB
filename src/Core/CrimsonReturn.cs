using Godot;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Nodes.Rooms;

namespace GZR_KZB.Core;

// Local, deterministic drawing only. The visual never advances the run RNG,
// holds live creature nodes, or gates game logic on an animation callback.
internal sealed partial class CrimsonReturn : Node2D
{
    private Vector2 _origin;
    private Vector2[] _targets = [];
    private float _time;
    private const float Duration = .76f;

    internal static async Task Cast(Creature owner, Creature[] targets)
    {
        if (NCombatRoom.Instance is not { } room || room.CombatVfxContainer is not { } layer ||
            !layer.IsInsideTree() || room.GetCreatureNode(owner) is not { } caster) return;
        try
        {
            var inverse = layer.GetGlobalTransformWithCanvas().AffineInverse();
            Vector2 Center(Control hitbox) => inverse * (hitbox.GetGlobalTransformWithCanvas() * (hitbox.Size * .5f));
            var points = targets.Select(t => room.GetCreatureNode(t)?.Hitbox).OfType<Control>().Select(Center).ToArray();
            if (points.Length == 0) return;
            layer.AddChild(new CrimsonReturn { _origin = Center(caster.Hitbox), _targets = points, ZIndex = 12 });
            await Cmd.CustomScaledWait(.25f, .34f);
        }
        catch (Exception e) { Entry.Logger.Warn("Steal Life VFX skipped: " + e.Message); }
    }

    public override void _Process(double delta)
    {
        _time += (float)delta / Duration;
        if (_time >= 1) QueueFree(); else QueueRedraw();
    }

    internal static float Reach(float t)
    {
        // A fast fan of needles, a beat at the target, then a slower gathering pulse.
        if (t <= .37f) return 1 - MathF.Pow(1 - t / .37f, 3);
        if (t < .47f) return 1;
        return 1 - MathF.Pow((t - .47f) / .53f, 1.6f);
    }

    private void Flare(Vector2 point, float scale)
    {
        if (scale <= 0) return;
        DrawCircle(point, 75 * scale, new Color(1, .01f, .04f, .14f));
        DrawCircle(point, 38 * scale, new Color(1, .05f, .08f, .44f));
        DrawCircle(point, 12 * scale, new Color(1, .82f, .52f, .94f));
    }

    public override void _Draw()
    {
        float t = Math.Clamp(_time, 0, 1);
        float a = Math.Min(1, (1 - t) * 10);
        foreach (var target in _targets)
        {
            var normal = (target - _origin).Normalized().Orthogonal();
            for (int j = -4; j <= 4; j++)
            {
                var speed = Math.Clamp(t - .009f * Math.Abs(j) * (1 - t), 0, 1);
                var reach = Reach(speed);
                var dest = target + normal * (j * 16);
                Vector2 At(float f) => _origin.Lerp(dest, f) + normal *
                    (MathF.Sin(MathF.PI * f) * (j * 20 + 13 * MathF.Sin(11 * t + j)));
                Vector2[] trail = new Vector2[15];
                for (int k = 0; k < trail.Length; k++) trail[k] = At(reach * k / 14);
                DrawPolyline(trail, new Color(.92f, .006f, .03f, .16f * a), 25, true);
                DrawPolyline(trail, new Color(1, .025f, .07f, .88f * a), 6, true);
                DrawPolyline(trail, new Color(1, .59f, .34f, .95f * a), 1.8f, true);
                DrawCircle(trail[^1], t > .47f ? 7 : 3, new Color(1, .57f, .35f, a));
            }
            Flare(target, 1.3f - Math.Abs(t - .4f) * 6);
        }
        Flare(_origin, a * (.5f + Math.Abs(Reach(t) - 1)));
    }
}
