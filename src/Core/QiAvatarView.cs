using Godot;
using GZR_KZB.Assets;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;

namespace GZR_KZB.Core;

// A portrait in the room's battle canvas, *not* a Creature, Pet, or a target.
// Keep it behind all controls, including the hand, and independent of the HUD's
// local input checks: other players' avatars and enemy-turn avatars still exist.
internal sealed partial class QiAvatarView : TextureRect
{
    private const string FileName = "images/characters/QiSeaAncestor.png";
    private const string Art = ModAssetPaths.ResourcePrefix + FileName;
    // Landmarks in the uncropped full-body painting, including transparent margins.
    private static readonly Vector2 PalmLight = new(895f / 1086f, 290f / 1448f);
    private const float SoleY = 1430f / 1448f;
    private const float PulseSeconds = .42f;
    private static readonly float[] StanceScales = [1f, .9f, .8f];
    private readonly List<Rect2> _reserved = [];
    private Player _owner = null!;
    private QiAvatarView[] _earlier = [];
    private float _pulse;
    private double _refresh;

    private static string Key(Player owner) => "GzrQiAvatar" + owner.NetId;

    private static QiAvatarView Mount(Control ui, Player owner, List<QiAvatarView> earlier)
    {
        var view = new QiAvatarView
        {
            _owner = owner, _earlier = earlier.ToArray(), Name = Key(owner), Visible = false,
            MouseFilter = MouseFilterEnum.Ignore, FocusMode = FocusModeEnum.None,
            ExpandMode = ExpandModeEnum.IgnoreSize, StretchMode = StretchModeEnum.KeepAspectCentered
        };
        ui.AddChild(view);
        ui.MoveChild(view, earlier.Count);
        return view;
    }

    internal static void Attach(NCombatUi ui, CombatState state)
    {
        var earlier = new List<QiAvatarView>();
        foreach (var owner in state.Players.OrderByDescending(p => LocalContext.IsMe(p)))
            earlier.Add(Mount(ui, owner, earlier));
    }

    private static QiAvatarView? Find(Player owner) => NCombatRoom.Instance?.Ui?.GetNodeOrNull<QiAvatarView>(Key(owner));
    internal static Control? Origin(Player owner) => Find(owner) is { } view && view.IsVisibleInTree() ? view : null;

    internal Vector2 Orb => GetGlobalTransform() * (Size * PalmLight);

    internal static void Pulse(Player owner)
    {
        if (Find(owner) is not { } view) return;
        view._refresh = 0;
        view._pulse = PulseSeconds;
    }

    public override void _Process(double delta)
    {
        try
        {
            if ((_refresh -= delta) <= 0)
            {
                _refresh = Visible ? .1 : .24;
                if (!Locate()) { Hide(); return; }
            }
            if (!Visible || _pulse <= 0) return;
            _pulse = Math.Max(0, _pulse - (float)delta);
            float light = MathF.Sin(Mathf.Pi * _pulse / PulseSeconds);
            // Flash in place: neither the boots nor the aim origin should drift.
            SelfModulate = new Color(1 + .52f * light, 1 + .36f * light, 1 + .14f * light);
        }
        catch (Exception e)
        {
            Hide();
            SetProcess(false);
            Entry.Logger.Warn("Qi avatar display unavailable this battle: " + e.Message);
        }
    }

    private bool Locate()
    {
        if (!CombatManager.Instance.IsInProgress || CombatManager.Instance.IsOverOrEnding ||
            _owner.PlayerCombatState == null || !_owner.Creature.IsAlive || !QiHarvest.Avatar(_owner) ||
            NCombatRoom.Instance is not { } room || room.Ui != GetParent() || !room.Ui.IsVisibleInTree() ||
            room.GetCreatureNode(_owner.Creature) is not { } master || !master.IsVisibleInTree() ||
            master.Visuals?.Bounds is not { } bounds) return false;

        return Place(room.Ui, GetViewportRect(), master, bounds, room.CreatureNodes);
    }

    private bool Place(Control ui, Rect2 viewport, Control master, Control bounds, IEnumerable<NCreature> creatures)
    {
        // Use the formation node, not the animated Visuals transform or the hitbox
        // derived from it. Cards and tooltips draw in front and never occupy a slot.
        var local = ui.GetGlobalTransformWithCanvas().AffineInverse();
        Rect2 Stance(Control node, Control frame) => local * node.GetGlobalTransformWithCanvas() * frame.GetRect();
        var area = local * viewport;
        var body = Stance(master, bounds);
        if (!area.HasArea() || !body.HasArea()) return false;
        // Both Fang Yuan scenes: Bounds ends at -7, the painted soles at -10.
        body = body.GrowIndividual(0, 0, 0, -body.Size.Y * (3f / 303f));
        float unit = area.Size.Y / 1080f;
        _reserved.Clear();
        _reserved.Add(body);
        _reserved.Add(QiPanel.OpenLane(area));
        foreach (var other in _earlier)
            if (other.IsVisibleInTree()) _reserved.Add(other.GetRect());
        foreach (var node in creatures)
        {
            if (node == master || !node.IsVisibleInTree() || node.Visuals?.Bounds is not { } frame) continue;
            // Fixed space for intents and bars, independent of preview icon count.
            var slot = Stance(node, frame);
            if (slot.HasArea()) _reserved.Add(slot.GrowIndividual(0, 94 * unit, 0, 55 * unit));
        }
        SetSlot(area, body, _reserved);
        return true;
    }

    private void SetSlot(Rect2 area, Rect2 body, List<Rect2> reserved)
    {
        Texture ??= ResourceLoader.Load<Texture2D>(Art) ?? throw new InvalidOperationException("Missing " + Art);
        var rect = Slot(area, body, reserved, (float)Texture.GetWidth() / Texture.GetHeight());
        if (Size != rect.Size) Size = rect.Size;
        if (Position != rect.Position) Position = rect.Position;
        if (!Visible) _pulse = PulseSeconds;
        Show();
    }

    // Prefer a full-size companion on the right. Search only along the ground;
    // try a smaller size only if no full-size slot fits the actual formation.
    private static Rect2 Slot(Rect2 area, Rect2 owner, List<Rect2> obstacles, float aspect)
    {
        float h = area.Size.Y, gap = h * .008f;
        float height = Math.Min(owner.Size.Y, .28f * h);
        float right = owner.End.X + 1.5f * gap;
        float start = area.Position.X + .015f * area.Size.X, end = area.Position.X + .795f * area.Size.X;
        var best = default(Rect2);
        float bestCost = float.MaxValue;
        foreach (float factor in StanceScales)
        {
            var size = new Vector2(aspect, 1) * (height * factor);
            float floor = owner.End.Y - size.Y * SoleY;
            void Consider(float x)
            {
                x = Mathf.Clamp(x, start, end - size.X);
                var box = new Rect2(new Vector2(x, floor), size);
                var padded = box.Grow(gap);
                float cost = Math.Abs(x - right) / area.Size.X;
                if (cost >= bestCost) return;
                foreach (var block in obstacles)
                    if (padded.Intersects(block)) cost += 2 + 20 * padded.Intersection(block).Area / padded.Area;
                if (cost < bestCost) { bestCost = cost; best = box; }
            }
            Consider(right);
            if (bestCost == 0) break;
            foreach (var block in obstacles)
            {
                Consider(block.End.X + 1.5f * gap);
                Consider(block.Position.X - size.X - 1.5f * gap);
            }
            if (bestCost < 2) break;
        }
        return best;
    }

#if COMBAT_CHECK
    internal static void CheckPortrait(Player owner, Control host, Control panel)
    {
        if (!QiHarvest.Avatar(owner)) throw new InvalidOperationException("Qi avatar fixture not active");
        var view = Mount(host, owner, []);
        view.SetProcess(false);
        // A headless renderer needn't implement texture readback. Sample the same PNG on CPU.
        using var image = new Image();
        var png = System.IO.File.ReadAllBytes(System.IO.Path.Combine(Entry.ModDirectory, "assets", FileName));
        if (image.LoadPngFromBuffer(png) != Error.Ok || image.DetectAlpha() == Image.AlphaMode.None ||
            image.GetSize() != new Vector2I(1086, 1448) || !image.GetUsedRect().HasArea())
            throw new InvalidOperationException("Qi avatar missing transparent full-body art");
        foreach (var size in new[] { new Vector2(800, 450), new Vector2(1440, 1080), new Vector2(2560, 1080) })
        {
            var field = new Rect2(Vector2.Zero, size);
            var body = new Rect2(size * new Vector2(.26f, .40f), size * new Vector2(.105f, .265f));
            view.SetSlot(field, body, [body]);
            if (view.Position.X < body.End.X || Math.Abs(view.Size.Y - body.Size.Y) > 1 ||
                Math.Abs(view.Position.Y + view.Size.Y * 1430f / 1448f - body.End.Y) > 1)
                throw new InvalidOperationException($"Qi avatar size or boots misaligned at {size}");
            var ally = new Rect2(size * new Vector2(.39f, .45f), size * new Vector2(.09f, .21f));
            var intent = new Rect2(size * new Vector2(.36f, .33f), size * new Vector2(.12f, .10f));
            List<Rect2> occupied = [body, ally, intent, QiPanel.OpenLane(field)];
            view.SetSlot(field, body, occupied);
            var box = view.GetRect();
            if (!view.IsVisibleInTree() || view.MouseFilter != MouseFilterEnum.Ignore || !box.HasArea() ||
                !field.Encloses(box) || Math.Abs(box.Size.Y - body.Size.Y) > 1 ||
                Math.Abs(box.Position.Y + box.Size.Y * SoleY - body.End.Y) > 1 || occupied.Any(r => r.Intersects(box)))
                throw new InvalidOperationException($"Qi avatar placement {box} in {size}");
            if (view.Texture.GetWidth() != image.GetWidth() || view.Texture.GetHeight() != image.GetHeight())
                throw new InvalidOperationException("Qi avatar texture dimensions differ from the PNG");
            var uv = (view.GetGlobalTransform().AffineInverse() * view.Orb) / view.Size;
            var pixel = uv * (Vector2)image.GetSize();
            if (pixel.DistanceTo(new Vector2(895, 290)) > 3 ||
                image.GetPixel(Mathf.RoundToInt(pixel.X), Mathf.RoundToInt(pixel.Y)) is not { R: > .9f, G: > .9f, B: > .9f, A: > .9f })
                throw new InvalidOperationException($"Qi avatar aim misses the palm light: {pixel} in {size}");
        }
        GD.Print("[CombatCheck] Qi avatar: 1086x1448 full body, grounded boots and palm aim at 800/1440/2560 passed");
        view.CheckStance(host, panel);
    }

    private void CheckStance(Control host, Control panel)
    {
        // Reproduce the 2560x1600 capture: a 1920x1080 arena with 80px bars.
        var viewport = new Rect2(0, 80, 2560, 1440);
        var master = new Control { Position = new Vector2(480, 740) };
        var card = new Control { Position = new Vector2(605, 875), Size = new Vector2(330, 432) };
        var visible = panel.Visible;
        host.AddChild(master);
        host.AddChild(card);
        var visuals = ResourceLoader.Load<PackedScene>($"res://{ParentMod.Id}/scenes/fang_yuan_character.tscn").Instantiate<Node2D>();
        master.AddChild(visuals);
        var frame = visuals.GetNode<Control>("%Bounds");
        var sprite = visuals.GetNode<Sprite2D>("Visuals");
        var soles = master.Position.Y + (sprite.Transform * sprite.GetRect().End).Y;
        host.Position = viewport.Position;
        host.Scale = Vector2.One * (4f / 3f);
        bool Refresh() => Place(host, viewport, master, frame, []);
        try
        {
            if (!Refresh() || Position.X is < 595 or > 625 || Size.Y is < 295 or > 303 ||
                Math.Abs(Position.Y + Size.Y * SoleY - soles) > 1 || GetIndex() >= card.GetIndex())
                throw new InvalidOperationException($"Qi avatar not next to Fang Yuan: {GetRect()}, soles {soles}");
            var standing = GetRect();
            var aim = Orb;
            card.Position = new Vector2(605, 647);
            if (!standing.Intersects(card.GetRect()) || !Refresh() || GetRect() != standing || Orb != aim)
                throw new InvalidOperationException("Qi avatar moved on card hover");
            panel.Hide();
            visuals.Scale = Vector2.One * 1.5f;
            visuals.Position = new Vector2(8, -6);
            if (!Refresh() || GetRect() != standing || Orb != aim)
                throw new InvalidOperationException("Qi avatar followed temporary scaling or targeting UI");
            card.Hide();
            panel.Visible = visible;
            visuals.Scale = Vector2.One;
            visuals.Position = Vector2.Zero;
            if (!Refresh() || GetRect() != standing || Orb != aim)
                throw new InvalidOperationException("Qi avatar moved on cancel");
            _refresh = 1;
            _pulse = PulseSeconds;
            _Process(PulseSeconds / 2);
            if (GetRect() != standing || Orb != aim || SelfModulate.R <= 1)
                throw new InvalidOperationException("Qi avatar flash displaced the palm");
            GD.Print($"[CombatCheck] Qi avatar: 2560x1600 {GetGlobalRect()}, hover/target/1.5x/cancel/flash fixed, soles {soles}");
        }
        finally
        {
            host.Position = Vector2.Zero;
            host.Scale = Vector2.One;
            panel.Visible = visible;
            master.Free();
            card.Free();
        }
    }
#endif
}
