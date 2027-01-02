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
    private readonly List<Rect2> _reserved = [];
    private Player _owner = null!;
    private Control _panel = null!;
    private QiAvatarView[] _earlier = [];
    private float _pulse;
    private double _refresh;
    private Vector2 _home;

    private static string Key(Player owner) => "GzrQiAvatar" + owner.NetId;

    private static QiAvatarView Create(Player owner, Control panel) => new()
    {
        _owner = owner, _panel = panel, Name = Key(owner), Visible = false,
        MouseFilter = MouseFilterEnum.Ignore, FocusMode = FocusModeEnum.None,
        ExpandMode = ExpandModeEnum.IgnoreSize, StretchMode = StretchModeEnum.KeepAspectCentered
    };

    internal static void Attach(NCombatUi ui, CombatState state, Control panel)
    {
        var earlier = new List<QiAvatarView>();
        foreach (var owner in state.Players.OrderByDescending(p => LocalContext.IsMe(p)))
        {
            var view = Create(owner, panel);
            view._earlier = earlier.ToArray();
            ui.AddChild(view);
            ui.MoveChild(view, earlier.Count);
            earlier.Add(view);
        }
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
            // A small forward step and a warm flash when the avatar acts. No RNG,
            // tween completion, or animation delay participates in combat timing.
            Position = _home + new Vector2(1, -.35f) * (Size.Y * .036f * light);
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
            room.GetCreatureNode(_owner.Creature) is not { } master || !master.IsVisibleInTree()) return false;

        // A room may be scaled or translated, and creature nodes live in a different
        // canvas subtree. Resolve everything into the portrait parent's coordinates.
        var local = room.Ui.GetGlobalTransformWithCanvas().AffineInverse();
        Rect2 Box(Control control) => local * control.GetGlobalTransformWithCanvas() * new Rect2(Vector2.Zero, control.Size);
        var area = local * GetViewportRect();
        var body = Box(master.Hitbox);
        if (!area.HasArea() || !body.HasArea()) return false;
        float unit = area.Size.Y / 1080f;
        _reserved.Clear();
        if (_panel.IsVisibleInTree()) _reserved.Add(Box(_panel));
        foreach (var other in _earlier)
            if (other.IsVisibleInTree()) _reserved.Add(Box(other));
        // Ordinary, unraised cards already lie below the field. Reserve the
        // actual hitbox as well when a hovered card extends into the battlefield.
        foreach (var card in room.Ui.Hand.ActiveHolders)
        {
            if (card.Hitbox is not { } hitbox) continue;
            var cardBox = Box(hitbox);
            if (cardBox.Position.Y < area.Position.Y + area.Size.Y * .69f) _reserved.Add(cardBox);
        }
        foreach (var node in room.CreatureNodes)
        {
            if (!node.IsVisibleInTree() || node.Hitbox == null) continue;
            var frame = Box(node.Hitbox);
            if (node.Visuals?.Bounds is { } bounds && bounds.Size.X > 0) frame = frame.Merge(Box(bounds));
            _reserved.Add(frame.GrowIndividual(0, 0, 0, 55 * unit));
            if (node.IntentContainer is not { } intent || !intent.IsVisibleInTree() || intent.GetChildCount() == 0) continue;
            // Intent sprites can overflow a zero-sized anchor. Reserve at least an
            // icon and a number per intent, even before the first container sort.
            var icons = Box(intent);
            var size = new Vector2(Math.Max(110, intent.GetChildCount() * 78), 94) * unit;
            _reserved.Add(icons.Merge(new Rect2(icons.GetCenter() - size * .5f, size)));
        }
        SetSlot(area, body, _reserved);
        return true;
    }

    private void SetSlot(Rect2 area, Rect2 body, List<Rect2> reserved)
    {
        Texture ??= ResourceLoader.Load<Texture2D>(Art) ?? throw new InvalidOperationException("Missing " + Art);
        var rect = Slot(area, body, reserved, (float)Texture.GetWidth() / Texture.GetHeight());
        Size = rect.Size;
        Position = _home = rect.Position;
        if (!Visible) _pulse = PulseSeconds;
        Show();
    }

    // Prefer a full-size, same-ground companion on the player's right. Crowded
    // boards can move it to either shoulder or shrink it before covering anyone.
    private static Rect2 Slot(Rect2 area, Rect2 owner, List<Rect2> obstacles, float aspect)
    {
        float h = area.Size.Y, gap = h * .012f;
        var field = new Rect2(area.Position + area.Size * new Vector2(.015f, .165f), area.Size * new Vector2(.78f, .515f));
        float height = Math.Clamp(owner.Size.Y * .98f, .18f * h, .265f * h);
        var best = default(Rect2);
        float bestCost = float.MaxValue;
        foreach (float factor in new[] { 1f, .8f, .62f, .46f })
        {
            var size = new Vector2(aspect, 1) * (height * factor);
            float right = owner.End.X + 2 * gap, left = owner.Position.X - size.X - 2 * gap;
            float floor = owner.End.Y - size.Y * SoleY, above = owner.Position.Y - size.Y - 2 * gap;
            void Consider(float x, float y)
            {
                var point = new Vector2(x, y).Clamp(field.Position, field.End - size);
                var box = new Rect2(point, size);
                var padded = box.Grow(gap);
                float cost = (1 - factor) * .53f + point.DistanceTo(new Vector2(right, floor)) / h;
                if (cost >= bestCost) return;
                foreach (var block in obstacles)
                    if (padded.Intersects(block)) cost += 2 + 20 * padded.Intersection(block).Area / padded.Area;
                if (cost < bestCost) { bestCost = cost; best = box; }
            }
            Consider(right, floor);
            Consider(left, floor);
            Consider(owner.GetCenter().X - size.X * .5f, above);
            Consider(right, above);
            Consider(left, above);
            if (bestCost < .1f) break;
            // If the immediate flanks are occupied, try the boundaries of real
            // obstacles instead of scanning every screen pixel.
            foreach (var block in obstacles)
            {
                Consider(block.End.X + 2 * gap, floor);
                Consider(block.Position.X - size.X - 2 * gap, floor);
                Consider(right, block.Position.Y - size.Y - 2 * gap);
                Consider(block.End.X + 2 * gap, above);
            }
        }
        return best;
    }

#if COMBAT_CHECK
    internal static void CheckPortrait(Player owner, Control host, Control panel)
    {
        if (!QiHarvest.Avatar(owner)) throw new InvalidOperationException("Qi avatar fixture not active");
        var view = Create(owner, panel);
        host.AddChild(view);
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
            if (view.Position.X < body.End.X || Math.Abs(view.Position.Y + view.Size.Y * 1430f / 1448f - body.End.Y) > 1)
                throw new InvalidOperationException($"Qi avatar boots misaligned at {size}");
            var ally = new Rect2(size * new Vector2(.39f, .45f), size * new Vector2(.09f, .21f));
            var intent = new Rect2(size * new Vector2(.36f, .33f), size * new Vector2(.12f, .10f));
            var hud = new Rect2(size * new Vector2(.01f, .18f), size * new Vector2(.21f, .43f));
            List<Rect2> occupied = [body, ally, intent, hud];
            view.SetSlot(field, body, occupied);
            var box = view.GetRect();
            if (!view.IsVisibleInTree() || view.MouseFilter != MouseFilterEnum.Ignore || !box.HasArea() ||
                !field.Encloses(box) || box.End.Y > size.Y * .69f || occupied.Any(r => r.Intersects(box)))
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
    }
#endif
}
