using Godot;
using GZR_KZB.Cards;
using GZR_KZB.Powers;
using GZR_KZB.Shazhao;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.Fonts;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.Cards.Holders;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Screens.ScreenContext;
using MegaCrit.Sts2.addons.mega_text;

namespace GZR_KZB.Core;

// A transparent modal intercepts the *first* mouse press before vanilla reparents
// the holder into its play queue. Aiming never alters the hand, the pile or the RNG.
internal sealed partial class UnravelSight : Control, IScreenContext
{
    private sealed record Spot(UnravelTarget Aim, Rect2 Area, int Price, bool Enabled, int Index);
    private readonly List<Spot> _spots = [];
    private CardModel _source = null!;
    private UnravelTarget[]? _replay;
    private TaskCompletionSource<int?>? _reply;
    private bool _finished, _directional, _drag, _armed;
    private Vector2 _start;
    private int _selection = -1;
    private double _refresh;
    private Label _hint = null!;
    private NHandCardHolder? _lifted;
    private MegaLabel? _cost;
    private string? _savedCost;
    private static readonly Color Jade = new("72efd4"), Gold = new("ffdb7a"), Dim = new("a89897");
    private static readonly Color Danger = new("ff8775");
    public Control DefaultFocusedControl => this;
    private bool Replaying => _replay != null;
    private static string TextFor(string name) => new LocString("card_selection", "GZR_KZB_UNRAVEL_" + name).GetFormattedText();

    internal static void Start(CardModel source, bool shortcut) => ShowAim(source, shortcut, null, null);

    internal static Task<int?> Replay(CardModel source, UnravelTarget[] options)
    {
        var reply = new TaskCompletionSource<int?>(TaskCreationOptions.RunContinuationsAsynchronously);
        ShowAim(source, true, options, reply);
        return reply.Task;
    }

    private static void ShowAim(CardModel source, bool shortcut, UnravelTarget[]? options, TaskCompletionSource<int?>? reply)
    {
        if (NModalContainer.Instance is not { OpenModal: null } modal || NCombatRoom.Instance == null)
        {
            reply?.TrySetResult(null);
            return;
        }
        var sight = new UnravelSight
        {
            Name = "GzrUnravelAim", _source = source, _replay = options, _reply = reply,
            _directional = NControllerManager.Instance?.IsUsingDirectionalNavigation == true,
            _drag = !shortcut && Input.IsMouseButtonPressed(MouseButton.Left),
            MouseFilter = MouseFilterEnum.Stop, FocusMode = FocusModeEnum.All
        };
        try
        {
            modal.Add(sight, showBackstop: false);
            if (modal.OpenModal != sight) sight.Close(null);
        }
        catch (Exception ex)
        {
            sight.Close(null);
            Entry.Logger.Warn("Unravel aim could not open: " + ex.Message);
        }
    }

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _start = GetLocalMousePosition();
        _hint = new Label
        {
            MouseFilter = MouseFilterEnum.Ignore, HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center, AutowrapMode = TextServer.AutowrapMode.WordSmart
        };
        _hint.ApplyLocaleFontSubstitution(FontType.Bold, "font");
        _hint.AddThemeFontSizeOverride("font_size", 23);
        _hint.AddThemeConstantOverride("outline_size", 5);
        _hint.AddThemeColorOverride("font_outline_color", new Color("111a22"));
        AddChild(_hint);
        if (!Replaying && NCard.FindOnTable(_source) is { } card)
        {
            _lifted = NPlayerHand.Instance?.GetCardHolder(_source) as NHandCardHolder;
            _lifted?.BeginDrag();
            _cost = card.GetNodeOrNull<MegaLabel>("%EnergyLabel");
            _savedCost = _cost?.Text;
        }
        if (_directional) GrabFocus();
        Refresh();
    }

    private Rect2 Bounds(Control node) => GetGlobalTransformWithCanvas().AffineInverse() *
        node.GetGlobalTransformWithCanvas() * new Rect2(Vector2.Zero, node.Size);

    private Rect2 Area(NCombatRoom room, UnravelTarget aim)
    {
        if (aim.Unit is { } unit && room.GetCreatureNode(unit) is { } view && view.IsVisibleInTree())
        {
            if (aim.Kind != UnravelKind.Intent) return Bounds(view.Hitbox);
            // An intent may be drawn by sprites whose parent has zero layout size.
            var group = view.IntentContainer;
            if (!group.IsVisibleInTree()) return default;
            Rect2 union = default;
            foreach (var intent in group.GetChildren().OfType<NIntent>())
            {
                if (!intent.IsVisibleInTree()) continue;
                var sprite = intent.GetNodeOrNull<Sprite2D>("%Intent");
                var rect = sprite is { Texture: not null }
                    ? GetGlobalTransformWithCanvas().AffineInverse() * sprite.GetGlobalTransformWithCanvas() * sprite.GetRect()
                    : Bounds(intent);
                if (rect.HasArea()) union = union.HasArea() ? union.Merge(rect) : rect;
            }
            if (union.HasArea()) return union.Grow(10);
            var center = Bounds(group).GetCenter();
            return new Rect2(center - new Vector2(45, 32), new Vector2(90, 64));
        }
        Control? node = aim.Kind switch
        {
            UnravelKind.Draw => room.Ui.DrawPile,
            UnravelKind.Discard => room.Ui.DiscardPile,
            UnravelKind.Exhaust => room.Ui.ExhaustPile,
            _ when aim.Item != null => room.Ui.Hand.GetCardHolder(aim.Item)?.Hitbox,
            _ => null
        };
        if (node == null || !node.IsVisibleInTree()) return default;
        var bounds = Bounds(node);
        if (aim.From != null && (bounds.Size.X < 48 || bounds.Size.Y < 48))
            bounds = new Rect2(bounds.GetCenter() - new Vector2(38, 38), new Vector2(76, 76));
        return bounds;
    }

    private Spot? Selected => _selection >= 0 && _selection < _spots.Count ? _spots[_selection] : null;

    private void Refresh()
    {
        if (NCombatRoom.Instance is not { } room || !UnravelRules.Live(_source) ||
            (!Replaying && !UnravelCast.CanStart(_source))) { Close(null); return; }
        var previous = Selected?.Aim;
        var current = UnravelRules.Options(_source).ToArray();
        var options = _replay ?? current;
        _spots.Clear();
        var prices = new Dictionary<int, (int Cost, bool Payable)>();
        for (int i = 0; i < options.Length; i++)
        {
            var aim = options[i];
            if (Replaying && !current.Contains(aim)) continue;
            var area = Area(room, aim).Intersection(new Rect2(Vector2.Zero, Size));
            if (!area.HasArea()) continue;
            (int Cost, bool Payable) quote = (0, true);
            if (!Replaying && !prices.TryGetValue(aim.Tier, out quote))
                prices[aim.Tier] = quote = UnravelCast.Quote(_source, aim.Tier);
            _spots.Add(new Spot(aim, area, quote.Cost, quote.Payable, i));
        }
        if (Replaying && _spots.Count == 0) { Close(null); return; }
        if (_directional) _selection = Math.Max(0, _spots.FindIndex(s => s.Aim == previous));
        else Point(GetLocalMousePosition());
        Preview();
    }

    private void Point(Vector2 cursor)
    {
        // Intent icons beat the body underneath. For fanned hands take the nearest centre.
        int best = -1;
        float score = float.MaxValue;
        for (int i = 0; i < _spots.Count; i++)
        {
            var spot = _spots[i];
            if (!spot.Area.HasPoint(cursor)) continue;
            var distance = spot.Area.GetCenter().DistanceTo(cursor);
            if (spot.Aim.Kind == UnravelKind.Intent || spot.Aim.From != null) distance -= 2000;
            if (distance < score) { score = distance; best = i; }
        }
        _selection = best;
    }

    private string Describe(UnravelTarget aim)
    {
        if (_source is SanQiGuiLai or ThreeQiForm && aim.Unit is { } target)
        {
            var hintKey = aim.Kind switch
            {
                UnravelKind.QiHeal => target.HasPower<RenQiShiHengPower>() ? "NO_HEAL" : "HEAL",
                UnravelKind.QiStrike => target.IsEnemy ? "HIT" : "FRIENDLY",
                _ => target.Block > 0 ? "BACKLASH" : "OPEN"
            };
            var hint = new LocString("card_selection", "GZR_KZB_SAN_QI_" + hintKey);
            hint.Add("Damage", _source is SanQiGuiLai ? ThreeQiEffects.BacklashAmount(_source.Owner) : ThreeQiEffects.StrikeAmount(target));
            return target.Name + " · " + hint.GetFormattedText();
        }
        if (aim.Kind == UnravelKind.Intent && aim.Unit is { } foe)
        {
            var parts = new List<string>();
            var effects = QianJieSealPower.Read(foe);
            foreach (var flag in Enum.GetValues<CounterIntent>())
            {
                if (flag == CounterIntent.None || !effects.HasFlag(flag)) continue;
                var label = TextFor(flag.ToString().ToUpperInvariant());
                if (flag == CounterIntent.Attack) label += " +" + QianJieSealPower.BlockFor(foe, _source.Owner.Creature);
                parts.Add(label);
            }
            return foe.Name + " · " + string.Join(" / ", parts);
        }
        var key = aim.Kind.ToString().ToUpperInvariant();
        if (_source is JieXianGu) key = "JIE_" + key;
        var what = aim.Item?.Title ?? aim.Unit?.Name;
        return (what == null ? "" : what + " · ") + TextFor(key);
    }

    private bool Hazard(Spot? spot) => spot?.Aim.Unit is { } unit && (_source switch
    {
        SanQiGuiLai => unit.IsEnemy ? unit.Block > 0 : unit.HasPower<RenQiShiHengPower>(),
        ThreeQiForm => !unit.IsEnemy,
        _ => false
    });

    private void Preview()
    {
        var spot = Selected;
        var price = spot?.Price.ToString() ?? (_source is QianJie ? "1–3" : _source.EnergyCost.GetResolved().ToString());
        if (_cost != null && IsInstanceValid(_cost) && _cost.Text != price) _cost.SetTextAutoSize(price);
        var cost = Replaying ? TextFor("REPLAY") : price + " " + TextFor("COST");
        var line = spot != null ? Describe(spot.Aim) : _source is SanQiGuiLai && ThreeQiEffects.IsSealed(_source.Owner)
            ? new LocString("card_selection", "GZR_KZB_SAN_QI_SEALED").GetFormattedText()
            : TextFor(_spots.Count == 0 ? "NONE" : "AIM");
        var enabled = spot?.Enabled != false;
        _hint.Position = new Vector2(Size.X * .07f, Size.Y * .085f);
        _hint.Size = new Vector2(Size.X * .86f, 78);
        _hint.Modulate = enabled && !Hazard(spot) ? Gold : Danger;
        _hint.Text = $"{_source.Title}   ·   {cost}   |   {line}" + (enabled ? "" : "   ·   " + TextFor("BLOCKED"));
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (_finished || _hint == null) return;
        DrawRect(new Rect2(Vector2.Zero, Size), new Color(0.015f, .04f, .065f, .20f));
        var mouse = GetLocalMousePosition();
        var focus = Selected;
        foreach (var spot in _spots)
        {
            bool hot = spot == focus;
            var tint = !spot.Enabled ? Dim : Hazard(spot) ? Danger : hot ? Gold : Jade;
            DrawRect(spot.Area, new Color(tint, hot ? .22f : .065f));
            DrawRect(spot.Area, tint, false, hot ? 4f : 2f);
            var badge = new Vector2(spot.Area.GetCenter().X, spot.Area.Position.Y + 13);
            DrawCircle(badge, 17, new Color("142331"));
            DrawArc(badge, 16, 0, Mathf.Tau, 32, tint, 2, true);
            DrawString(_hint.GetThemeFont("font"), badge + new Vector2(-14, 7), spot.Price.ToString(),
                HorizontalAlignment.Center, 28, 19, tint);
        }
        var origin = new Vector2(Size.X * .5f, Size.Y * .87f);
        if (!Replaying && NPlayerHand.Instance?.GetCardHolder(_source) is { } holder)
            origin = Bounds(holder.Hitbox).GetCenter();
        var end = _directional && focus != null ? focus.Area.GetCenter() : mouse;
        var color = focus == null ? Jade : !focus.Enabled ? Dim : Hazard(focus) ? Danger : Gold;
        DrawLine(origin, end, new Color("162131"), 6, true);
        DrawLine(origin, end, color, 2, true);
        DrawArc(end, 14, 0, Mathf.Tau, 28, color, 3, true);
        DrawRect(new Rect2(_hint.Position, _hint.Size), new Color(.04f,.08f,.12f,.91f));
    }

    public override void _Process(double delta)
    {
        if (_finished) return;
        _armed = true;
        if ((_refresh -= delta) > 0) return;
        _refresh = .09;
        try { Refresh(); }
        catch (Exception ex) { Close(null); Entry.Logger.Warn("Unravel preview closed: " + ex.Message); }
    }

    public override void _Input(InputEvent input)
    {
        if (_finished || NModalContainer.Instance?.OpenModal != this) return;
        if (input is InputEventMouseMotion)
        {
            _directional = false;
            var old = _selection;
            Point(GetLocalMousePosition());
            if (old != _selection) Preview(); else QueueRedraw();
            return;
        }
        if (input is not (InputEventMouseButton or InputEventKey or InputEventJoypadButton)) return;
        GetViewport().SetInputAsHandled();
        if (input is InputEventMouseButton button)
        {
            if (button.ButtonIndex == MouseButton.Right && button.Pressed) { Close(null); return; }
            if (button.ButtonIndex != MouseButton.Left || button.Pressed) return;
            var pos = GetLocalMousePosition();
            if (_drag && pos.DistanceTo(_start) < 12) { _drag = false; return; }
            _directional = false;
            Point(pos);
            if (Selected == null) Close(null); else Confirm();
            return;
        }
        if (!_armed || !input.IsPressed() || input.IsEcho()) return;
        var key = input is InputEventKey keyboard ? keyboard.Keycode : Key.None;
        var pad = input is InputEventJoypadButton joy ? joy.ButtonIndex : JoyButton.Invalid;
        if (key == Key.Escape || pad == JoyButton.B) { Close(null); return; }
        if (key is Key.Enter or Key.Space || pad == JoyButton.A) { Confirm(); return; }
        bool prev = key is Key.Left or Key.Up || pad is JoyButton.DpadLeft or JoyButton.DpadUp;
        bool next = key is Key.Right or Key.Down or Key.Tab || pad is JoyButton.DpadRight or JoyButton.DpadDown;
        if (_spots.Count == 0 || !(prev || next)) return;
        _directional = true;
        _selection = (_selection + _spots.Count + (prev ? -1 : 1)) % _spots.Count;
        Preview();
    }

    private void Confirm()
    {
        var before = Selected;
        Refresh();
        if (_finished || before == null || Selected is not { Enabled: true } pick ||
            before.Aim != pick.Aim || pick.Price > before.Price) return;
        Close(pick);
    }

    private void Close(Spot? choice)
    {
        if (_finished) return;
        _finished = true;
        RestoreLabel();
        Hide();
        if (NModalContainer.Instance is { } modal && modal.OpenModal == this) modal.ClearIfOpen(this);
        else QueueFree();
        if (_reply != null) _reply.TrySetResult(choice?.Index);
        else if (choice != null && !UnravelCast.Submit(_source, choice.Aim))
            Entry.Logger.Warn("Unravel: target changed before enqueue; no cost spent.");
    }

    private void RestoreLabel()
    {
        if (_lifted != null && IsInstanceValid(_lifted) && _lifted.IsInsideTree() && _lifted.CardModel == _source)
        {
            _lifted.CancelDrag();
            _lifted.SetDefaultTargets();
        }
        _lifted = null;
        if (_cost != null && IsInstanceValid(_cost) && _savedCost != null) _cost.SetTextAutoSize(_savedCost);
        _cost = null;
    }

    public override void _ExitTree()
    {
        RestoreLabel();
        if (!_finished) _reply?.TrySetResult(null);
    }
}
