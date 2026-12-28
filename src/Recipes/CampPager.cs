using Godot;
using GZR_KZB.Core;
using HarmonyLib;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.RestSite;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.RestSite;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Screens.ScreenContext;
using MegaCrit.Sts2.Core.Runs;

namespace GZR_KZB.Recipes;

// Only change visibility. Both the game and Kai expect every option to remain
// a direct child of ChoicesContainer, in the order used by the synchronizer.
internal sealed partial class CampPager : Control
{
    internal const string NodeName = "GzrCampPager";
    private const int MaxSlots = 5, ArrowSize = 96, Margin = 16;
    private HBoxContainer _row = null!;
    private Func<bool> _active = null!;
    private Action<Control?> _remember = null!;
    private NGoldArrowButton? _left, _right;
    private Label _number = null!;
    private NRestSiteButton[] _buttons = [];
    private readonly HashSet<NRestSiteButton> _hidden = [];
    private RestSiteOption? _selected;
    private int _page, _slots, _pages;
    private bool _pending;

    internal static void Initialize()
    {
        try
        {
            new Harmony(Entry.ModId + ".CampPager").Patch(
                AccessTools.DeclaredMethod(typeof(NRestSiteRoom), nameof(NRestSiteRoom._Ready)),
                postfix: new HarmonyMethod(typeof(CampPager), nameof(AfterReady)));
        }
        catch (Exception ex) { Entry.Logger.Warn($"Camp pager unavailable: {ex.Message}"); }
    }

    private static void AfterReady(NRestSiteRoom __instance, IRunState ____runState)
    {
        var room = __instance;
        if (!____runState.Players.Any(p => p.Character is FangYuanCharacter && LocalContext.IsMe(p)) ||
            room.GetNodeOrNull<Control>("%ChoicesScreen") is not { } screen ||
            room.GetNodeOrNull<HBoxContainer>("%ChoicesContainer") is not { } row || row.GetParent() != screen) return;
        var focus = AccessTools.Field(typeof(NRestSiteRoom), "_lastFocused");
        if (focus != null) Attach(screen, row, () => ActiveScreenContext.Instance.IsCurrent(room),
            button => focus.SetValue(room, button));
    }

    internal static void Attach(Control screen, HBoxContainer row, Func<bool> active, Action<Control?> remember)
    {
        if (screen.HasNode(NodeName)) return;
        var pager = new CampPager { Name = NodeName, MouseFilter = MouseFilterEnum.Ignore, Visible = false,
            _row = row, _active = active, _remember = remember };
        screen.AddChild(pager);
        pager.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        // Defer until the native rebuild, Kai's pruning and the layout pass have finished.
        row.ChildOrderChanged += pager.Schedule;
        row.VisibilityChanged += pager.Schedule;
        screen.ChildOrderChanged += pager.Schedule;
        pager.Resized += pager.Schedule;
        pager.Schedule();
    }

    private void Schedule()
    {
        if (_pending || !IsInsideTree()) return;
        _pending = true;
        Callable.From(Refresh).CallDeferred();
    }

    private void Refresh()
    {
        _pending = false;
        if (!IsInstanceValid(this) || !IsInsideTree() || !IsInstanceValid(_row) || !_row.IsInsideTree() || Size.X <= 0) return;
        var children = _row.GetChildren().Where(c => !c.IsQueuedForDeletion()).ToArray();
        var buttons = children.OfType<NRestSiteButton>().ToArray();
        // Do not take over another mod's custom layout, arrows or already paged options.
        if (children.Length != buttons.Length || buttons.Any(b => !b.Visible && !_hidden.Contains(b)) ||
            GetParent().GetChildren().Any(c => c != this && (c is NGoldArrowButton or ScrollContainer ||
                c.Name.ToString().Contains("Page", StringComparison.OrdinalIgnoreCase) ||
                c.Name.ToString().Contains("Paginat", StringComparison.OrdinalIgnoreCase))))
        {
            // A late-installed pager owns its own hidden choices. Undo only ours.
            foreach (var b in buttons.Where(_hidden.Contains)) b.Show();
            _hidden.Clear();
            _page = _pages = 0;
            Hide();
            return;
        }
        var wasPaged = _pages > 1;
        foreach (var added in buttons.Except(_buttons))
            added.FocusEntered += () => _selected = added.Option;
        _buttons = buttons;
        if (buttons.Length == 0)
        {
            if (wasPaged) _remember(null);
            _hidden.Clear();
            _selected = null;
            _page = _pages = 0;
            Hide();
            return;
        }
        var width = Mathf.Ceil(buttons.Max(b => b.GetCombinedMinimumSize().X));
        var gap = _row.GetThemeConstant("separation");
        var fits = buttons.Length <= MaxSlots && (width + gap) * buttons.Length - gap <= Size.X - 2 * Margin;
        if (fits && !wasPaged) return;
        if (!fits && _left == null)
        {
            try { BuildArrows(); }
            catch (Exception ex) { Entry.Logger.Warn($"Camp pager controls unavailable: {ex.Message}"); return; }
        }
        var available = Size.X - 2 * (ArrowSize + 2 * Margin);
        _slots = fits ? buttons.Length : Math.Clamp((int)((available + gap) / (width + gap)), 1, MaxSlots);
        _pages = (buttons.Length + _slots - 1) / _slots;
        var selected = Array.FindIndex(buttons, b => ReferenceEquals(b.Option, _selected));
        _page = selected >= 0 ? selected / _slots : Math.Min(_page, _pages - 1);
        var center = _row.Position.Y + _row.Size.Y / 2;
        var inset = (Size.X - (_slots * (width + gap) - gap)) / 2 - ArrowSize - Margin;
        _left!.Position = new Vector2(inset, center - ArrowSize / 2);
        _right!.Position = new Vector2(Size.X - inset - ArrowSize, _left.Position.Y);
        _number.Position = _right.Position + new Vector2(0, ArrowSize);
        ShowPage(selected);
    }

    private void BuildArrows()
    {
        // Reuse the game's artwork and local shader but not the history screen's
        // subclass: it registers deck/exhaust hotkeys that do not belong here.
        var scene = GD.Load<PackedScene>("res://scenes/screens/run_history_screen/run_history_arrow.tscn");
        NGoldArrowButton Arrow(string name, int delta)
        {
            var source = scene.Instantiate<Control>();
            var icon = source.GetNode<TextureRect>("TextureRect");
            source.RemoveChild(icon);
            source.Free();
            var button = new NGoldArrowButton { Name = name, FocusMode = FocusModeEnum.All,
                Size = Vector2.One * ArrowSize, MouseFilter = MouseFilterEnum.Stop };
            icon.FlipH = delta > 0;
            icon.PivotOffset = button.Size / 2;
            button.AddChild(icon);
            AddChild(button);
            button.Released += _ => Turn(delta);
            return button;
        }
        _left = Arrow("Previous", -1);
        _right = Arrow("Next", 1);
        _number = new Label { Name = "Number", Size = new Vector2(ArrowSize, 40),
            HorizontalAlignment = HorizontalAlignment.Center, MouseFilter = MouseFilterEnum.Ignore };
        _number.AddThemeFontSizeOverride("font_size", 28);
        _number.AddThemeColorOverride("font_color", new Color("f6d487"));
        _number.AddThemeConstantOverride("outline_size", 5);
        AddChild(_number);
    }

    private bool Turn(int delta)
    {
        // A whole page may be grey. Only the room-wide input lock blocks paging.
        if (_pending || !IsVisibleInTree() || !_active() || !_buttons.Any(b => b.IsEnabled)) return false;
        _page = (_page + delta + _pages) % _pages;
        ShowPage(delta > 0 ? _page * _slots : Math.Min((_page + 1) * _slots, _buttons.Length) - 1);
        return true;
    }

    public override void _Input(InputEvent @event)
    {
        if (@event is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelUp or MouseButton.WheelDown } wheel ||
            !Visible || _left == null) return;
        var y = GetLocalMousePosition().Y - _row.Position.Y;
        if (y >= -Margin && y <= _row.Size.Y + 100 && Turn(wheel.ButtonIndex == MouseButton.WheelUp ? -1 : 1))
            GetViewport().SetInputAsHandled();
    }

    private void ShowPage(int selected)
    {
        var focus = GetViewport().GuiGetFocusOwner();
        var first = _page * _slots;
        var end = Math.Min(first + _slots, _buttons.Length);
        Visible = _pages > 1 && _row.Visible;
        _number.Text = $"{_page + 1} / {_pages}";
        var links = new List<Control>();
        if (_pages > 1) links.Add(_left!);
        _hidden.Clear();
        for (var i = 0; i < _buttons.Length; ++i)
        {
            var b = _buttons[i];
            b.Visible = i >= first && i < end;
            if (b.Visible) links.Add(b);
            else _hidden.Add(b);
        }
        if (_pages > 1) links.Add(_right!);
        for (var i = 0; i < links.Count; i++)
        {
            var button = links[i];
            button.FocusPrevious = button.FocusNeighborLeft = button.GetPathTo(links[(i + links.Count - 1) % links.Count]);
            button.FocusNext = button.FocusNeighborRight = button.GetPathTo(links[(i + 1) % links.Count]);
            button.FocusNeighborTop = button.FocusNeighborBottom = new NodePath(".");
        }
        var target = _buttons[selected >= first && selected < end ? selected : first];
        _selected = target.Option;
        _remember(target);
        if (_active() && target.IsVisibleInTree() && target.IsEnabled &&
            (NControllerManager.Instance?.IsUsingDirectionalNavigation == true || focus == _left || focus == _right ||
             focus is NRestSiteButton && focus != target)) target.GrabFocus();
    }
}
