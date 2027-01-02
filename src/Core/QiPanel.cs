using Godot;
using GZR_KZB.Assets;
using GZR_KZB.Relics;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.Fonts;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.Core.Nodes.HoverTips;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Screens.ScreenContext;

namespace GZR_KZB.Core;

// The HUD is owned by one combat UI. Don't patch the hand or put a full-screen
// input catcher over it. A player can first acquire this path *during* combat.
internal sealed partial class QiPanel : Control
{
    private const int PageSize = 6;
    private const string PanelName = "GzrQiSea";
    private const string PileArt = ModAssetPaths.ResourcePrefix + "images/ui/QiSeaPile.png";
    private const float OpenWidth = 358, LeftMargin = 12, Diameter = 90;
    private static readonly Color Gold = new("ffe19c"), Jade = new("91f3dc"), Cream = new("f6eed7");
    private sealed record KeyButton(NButton Node, Label Caption);
    private readonly Dictionary<QiCommand, KeyButton> _arts = [];
    private Player _player = null!;
    private NButton _pile = null!;
    private TextureRect _icon = null!;
    private Label _count = null!;
    private PanelContainer _menu = null!;
    private Control? _energyLabel;
    private NHoverTipSet? _tip;
    private string? _tipBody;
    private VFlowContainer? _tipColumn;
    private VBoxContainer _body = null!;
    private GridContainer _artsGrid = null!;
    private HBoxContainer _plot = null!;
    private Label _host = null!;
    private KeyButton _detonate = null!;
    private KeyButton _more = null!, _inhale = null!, _vent = null!, _split = null!, _absorb = null!, _keepButton = null!;
    private Control? _handEntry;
    private NodePath? _panelPath;
    private bool _focused, _rightDown, _keep, _choosing;
    private int _page;
    private double _refresh, _debounce;
    private static bool Pad => NControllerManager.Instance?.IsUsingDirectionalNavigation == true;

    internal static void Initialize()
    {
        try
        {
            QiAction.Register();
            var activate = AccessTools.DeclaredMethod(typeof(NCombatUi), nameof(NCombatUi.Activate), [typeof(CombatState)]);
            new Harmony(Entry.ModId + ".QiPanel").Patch(activate, postfix: new HarmonyMethod(typeof(QiPanel), nameof(Attach)));
        }
        catch (Exception ex) { Entry.Logger.Warn("Qi Sea unavailable: " + ex.Message); }
    }

    private static void Attach(NCombatUi __instance, CombatState __0)
    {
        try
        {
            if (LocalContext.GetMe(__0) is not { } player || __instance.GetNodeOrNull<QiPanel>(PanelName) != null) return;
            var panel = new QiPanel
            {
                Name = PanelName, _player = player, Visible = false, MouseFilter = MouseFilterEnum.Ignore
            };
            __instance.AddChild(panel);
            QiAvatarView.Attach(__instance, __0);
        }
        catch (Exception ex) { Entry.Logger.Warn("Qi Sea panel could not attach: " + ex.Message); }
    }

    private static LocString Line(string key) => new("card_selection", "GZR_KZB_QI_UI_" + key);
    private static string Text(string key) => Line(key).GetFormattedText();

    private bool ReadyForInput => _debounce <= 0 && !CombatManager.Instance.IsExecutingCardOrPotionEffect(_player);

    private bool Active() => IsInstanceValid(this) && IsInsideTree() && QiAction.CanStart(_player) &&
        NCombatRoom.Instance is { } room && room.Ui == GetParent() && room.Ui.IsVisibleInTree() &&
        ActiveScreenContext.Instance.IsCurrent(room) && room.Ui.Hand is { InCardPlay: false, IsInCardSelection: false } hand &&
        !hand.PeekButton.IsPeeking;

    // The hand wraps left/right; Down on its first card normally points at itself.
    // Extend that dead end only, and don't overwrite a different mod's navigation.
    private void LinkHand()
    {
        if (!Pad) { UnlinkHand(); return; }
        var hand = GetParent<NCombatUi>().Hand;
        var first = (Control?)hand.ActiveHolders.FirstOrDefault() ?? hand.CardHolderContainer;
        if (first != _handEntry) UnlinkHand();
        var path = first.GetPath();
        if (first.FocusNeighborBottom != path) return;
        _handEntry = first;
        _panelPath = _pile.GetPath();
        first.FocusNeighborBottom = _panelPath;
        _pile.FocusNeighborTop = path;
    }

    private void UnlinkHand()
    {
        if (_handEntry is { } entry && IsInstanceValid(entry) && entry.IsInsideTree() && entry.FocusNeighborBottom == _panelPath)
            entry.FocusNeighborBottom = entry.GetPath();
        _handEntry = null;
        _panelPath = null;
    }

    public override void _ExitTree()
    {
        UnlinkHand();
        ClearTip();
    }

    private void Dismiss()
    {
        if (!Visible && !_focused && _handEntry == null) return;
        UnlinkHand();
        if (_menu != null)
        {
            LeavePile();
            _menu.Hide();
            _more.Caption.Text = Text("ARTS");
        }
        Hide();
    }

    public override void _Process(double delta)
    {
        _debounce -= delta;
        if ((_refresh -= delta) > 0) return;
        _refresh = Visible ? .15 : .3;
        try
        {
            if (_choosing || !Active() || NTargetManager.Instance.IsInSelection) { Dismiss(); return; }
            if (_pile == null) Build(command => TaskHelper.RunSafely(Use(command)));
            Refresh();
            Show();
            LinkHand();
        }
        catch (Exception ex)
        {
            Dismiss();
            SetProcess(false);
            Entry.Logger.Warn("Qi Sea panel hidden for this combat: " + ex.Message);
        }
    }

    private void Build(Action<QiCommand> quickAction)
    {
        MouseFilter = MouseFilterEnum.Ignore;
        Size = Vector2.One * Diameter;
        _pile = new NButton { Name = "QiSeaPile", Size = Size, MouseFilter = MouseFilterEnum.Stop,
            FocusMode = FocusModeEnum.All, MouseDefaultCursorShape = CursorShape.PointingHand };
        AddChild(_pile);
        _icon = new TextureRect { Texture = ResourceLoader.Load<Texture2D>(PileArt) ?? throw new InvalidOperationException(PileArt),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, Size = Size, PivotOffset = Size / 2,
            MouseFilter = MouseFilterEnum.Ignore };
        _pile.AddChild(_icon);
        _count = Caption(29, Colors.White);
        _count.ApplyLocaleFontSubstitution(FontType.Bold, "font");
        _count.AddThemeConstantOverride("outline_size", 8);
        _count.AddThemeColorOverride("font_outline_color", new Color("101921"));
        _count.Size = new Vector2(72, 44);
        _count.Position = new Vector2(38, 51);
        _pile.AddChild(_count);
        _pile.Focused += _ =>
        {
            _focused = true;
            _icon.Scale = Vector2.One * 1.1f;
            RefreshTip();
        };
        _pile.Unfocused += _ => LeavePile();
        _pile.Released += _ =>
        {
            if (!_pile.IsVisibleInTree()) return;
            if (Pad) ToggleMenu();
            else if (_inhale.Node.IsEnabled) quickAction(QiCommand.Inhale);
        };
        // NButton only releases on left/select. Right *press* cancels a live
        // target in the game, so start aiming only after a full right click.
        _pile.MousePressed += input =>
        {
            _rightDown = input is InputEventMouseButton { ButtonIndex: MouseButton.Right } && _focused && _vent.Node.IsEnabled;
        };
        _pile.MouseReleased += input =>
        {
            bool vent = _rightDown && input is InputEventMouseButton { ButtonIndex: MouseButton.Right };
            _rightDown = false;
            if (vent && _focused && _pile.IsVisibleInTree() && _vent.Node.IsEnabled) quickAction(QiCommand.Vent);
        };
        _pile.MouseExited += () => _rightDown = false;
        _pile.GuiInput += PageInput;

        _more = AddButton(this, "QiArts", Text("ARTS"), ToggleMenu, tab:true);
        _more.Node.Size = new Vector2(82, 38);
        _more.Node.Position = new Vector2(4, -38);
        _menu = new PanelContainer { Name = "ArtsMenu", Visible = false, CustomMinimumSize = new Vector2(OpenWidth, 0),
            MouseFilter = MouseFilterEnum.Stop };
        _menu.AddThemeStyleboxOverride("panel", Style("1a2733fa", "849da1", 9));
        AddChild(_menu);
        _body = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        _body.AddThemeConstantOverride("separation", 5);
        _menu.AddChild(_body);
        // Exhaling the entire sea must stay a single action even with Hu Di.
        var actions = Row();
        _inhale = AddButton(actions, "Inhale", Text("INHALE"), () => TaskHelper.RunSafely(Use(QiCommand.Inhale)));
        _vent = AddButton(actions, "Vent", Text("VENT"), () => TaskHelper.RunSafely(Use(QiCommand.Vent)));
        var domains = Row();
        _absorb = AddButton(domains, "Absorb", Text("ABSORB"), () => TaskHelper.RunSafely(Use(QiCommand.Absorb)));
        _split = AddButton(domains, "Split", Text("SPLIT"), () => TaskHelper.RunSafely(Use(QiCommand.Split)));
        _keepButton = AddButton(_body, "Keep", "", () => { _keep = !_keep; _refresh = 0; });
        _artsGrid = new GridContainer { Columns = 3, MouseFilter = MouseFilterEnum.Ignore };
        _artsGrid.AddThemeConstantOverride("h_separation", 5);
        _artsGrid.AddThemeConstantOverride("v_separation", 5);
        _body.AddChild(_artsGrid);
        AddArt(QiCommand.Order, "ORDER");
        AddArt(QiCommand.Flip, "TO_BOTTOM");
        AddArt(QiCommand.Place, "PLACE");
        AddArt(QiCommand.Delegate, "DELEGATE");
        AddArt(QiCommand.Drain, "DRAIN");
        AddArt(QiCommand.Hide, "HIDE");
        _plot = Row();
        _host = Caption(18, Cream);
        _host.MouseFilter = MouseFilterEnum.Pass;
        _plot.AddChild(_host);
        _detonate = AddButton(_plot, "Detonate", Text("DETONATE"), () => TaskHelper.RunSafely(Use(QiCommand.Detonate)));
        _detonate.Node.TooltipText = Text("DETONATE_HINT");
        _detonate.Node.SizeFlagsHorizontal = SizeFlags.ShrinkEnd;
        _detonate.Node.CustomMinimumSize = new Vector2(110, 38);
        _detonate.Caption.AddThemeColorOverride("font_color", new Color("ffab95"));
    }

    private void AddArt(QiCommand command, string key)
    {
        var button = AddButton(_artsGrid, command.ToString(), Text(key), () => TaskHelper.RunSafely(Use(command)));
        button.Node.TooltipText = Text(key + "_HINT");
        button.Caption.AddThemeColorOverride("font_color", Jade);
        button.Caption.AddThemeFontSizeOverride("font_size", 17);
        _arts.Add(command, button);
    }

    private void UpdateArts(bool ready)
    {
        int count = 0;
        foreach (var (command, button) in _arts)
        {
            button.Node.Visible = QiAction.Available(_player, command);
            if (button.Node.Visible) ++count;
            SetEnabled(button, ready && button.Node.Visible);
        }
        _artsGrid.Visible = count > 0;
        _artsGrid.Columns = Math.Clamp(count, 1, 3);
        bool bottom = QiArts.FromBottom(_player);
        _inhale.Caption.Text = Text(bottom ? "INHALE_BOTTOM" : "INHALE");
        var flip = _arts[QiCommand.Flip];
        flip.Caption.Text = Text(bottom ? "TO_TOP" : "TO_BOTTOM");
        flip.Node.TooltipText = Text(bottom ? "TO_TOP_HINT" : "TO_BOTTOM_HINT");

        // The plot branch has its own row: the irreversible detonation never
        // slides into a different action's slot as grid buttons disappear.
        var host = QiHarvest.Host(_player);
        _plot.Visible = host != null;
        if (host == null) return;
        var label = Line("HOST");
        label.Add("Damage", QiHarvest.Payload(_player));
        label.Add("Target", host.Name);
        _host.Text = _host.TooltipText = label.GetFormattedText();
        _detonate.Node.Visible = QiAction.Available(_player, QiCommand.Detonate);
        SetEnabled(_detonate, ready && _detonate.Node.Visible);
    }

    private HBoxContainer Row()
    {
        var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", 6);
        _body.AddChild(row);
        return row;
    }

    private void Refresh()
    {
        UpdateBody();
        _count.Text = QiSea.Count(_player).ToString();
        _icon.Modulate = _inhale.Node.IsEnabled || _vent.Node.IsEnabled ? Colors.White : new Color("b7c3ca");
        _more.Node.Visible = _menu.Visible || Pad || _split.Node.Visible || _absorb.Node.Visible ||
            _keepButton.Node.Visible || _artsGrid.Visible || _plot.Visible;
        var ui = GetParent<CanvasItem>();
        var local = ui.GetGlobalTransformWithCanvas().AffineInverse();
        var bounds = local * GetViewportRect();
        Vector2? center = null;
        if (ui is NCombatUi combat)
        {
            var anchor = combat.EnergyCounterContainer;
            if (!IsInstanceValid(_energyLabel) || !_energyLabel!.IsInsideTree())
                _energyLabel = anchor.GetChildren().OfType<NEnergyCounter>().FirstOrDefault()?.GetNodeOrNull<Control>("Label");
            // The energy counter slides in from offscreen. Its resting position
            // in the container is zero; only use the label's local offset.
            if (_energyLabel != null) center = local * anchor.GetGlobalTransformWithCanvas() * CounterCenter(_energyLabel);
        }
        Place(bounds, center);
        if (_focused) RefreshTip();
    }

    private static Vector2 CounterCenter(Control label)
    {
        var center = label.GetRect().GetCenter();
        // Before the first anchor pass the centered label is still at (0, 0).
        return center.IsZeroApprox() ? new Vector2(64, 64) : center;
    }

    private static float PanelScale(Vector2 size) => Mathf.Min(1.1f, Mathf.Min(size.X / 1600f, size.Y / 1080f));

    // Reserve the open panel's lane even while selecting cards or folding the HUD.
    internal static Rect2 OpenLane(Rect2 bounds) => new(bounds.Position,
        new Vector2((LeftMargin + OpenWidth) * PanelScale(bounds.Size), bounds.Size.Y));

    private void Place(Rect2 bounds, Vector2? energy = null)
    {
        float unit = PanelScale(bounds.Size);
        if (unit <= 0) return;
        Scale = Vector2.One * unit;
        // The gap immediately left of energy, directly above Draw, is outside
        // the hand fan. Don't follow the counter's off-screen entrance tween.
        float y = bounds.End.Y - 198 * unit;
        if (energy is { } ball && bounds.HasPoint(ball))
        {
            y = Math.Min(y, ball.Y);
            if (ball.X - bounds.Position.X < 156 * unit) y -= 110 * unit;
        }
        y = Math.Max(y, bounds.Position.Y + 430 * unit);
        Position = new Vector2(bounds.Position.X + LeftMargin * unit, y - Diameter * unit / 2).Round();
        if (!_menu.Visible) return;
        _menu.ResetSize();
        _menu.Position = new Vector2(0, -44 - _menu.Size.Y);
    }

#if COMBAT_CHECK
    // The isolated battle has no NRun. Feed native input into the same buttons,
    // then let the test queue the returned command against its single enemy.
    internal static void CheckEmpty(Player player)
    {
        var host = new Control();
        ((SceneTree)Engine.GetMainLoop()).Root.AddChild(host);
        try
        {
            var panel = new QiPanel { _player = player };
            host.AddChild(panel);
            panel.SetProcess(false);
            var sent = false;
            panel.Build(_ => sent = true);
            panel.Refresh();
            var pile = panel._pile;
            pile.EmitSignal(Control.SignalName.MouseEntered);
            using var click = new InputEventMouseButton { ButtonIndex = MouseButton.Right, Pressed = true };
            pile._GuiInput(click);
            click.Pressed = false;
            pile._GuiInput(click);
            if (sent || panel._count.Text != "0" || panel._more.Node.Visible || panel._menu.Visible ||
                panel._tipBody?.Contains(Text("EMPTY")) != true) throw new InvalidOperationException("Qi HUD empty pile");
            pile.EmitSignal(Control.SignalName.MouseExited);
            GD.Print("[CombatCheck] Qi HUD: empty hover, icon only and blocked right click passed");
        }
        finally { host.Free(); }
    }

    internal static QiCommand CheckClick(Player player, MouseButton button)
    {
        var panel = new QiPanel { _player = player };
        ((SceneTree)Engine.GetMainLoop()).Root.AddChild(panel);
        try
        {
            panel.SetProcess(false);
            List<QiCommand> requests = [];
            panel.Build(requests.Add);
            panel.UpdateBody();
            var pile = panel._pile;
            pile.EmitSignal(Control.SignalName.MouseEntered);
            using var down = new InputEventMouseButton { ButtonIndex = button, Pressed = true };
            using var up = new InputEventMouseButton { ButtonIndex = button, Pressed = false };
            pile._GuiInput(down);
            if (requests.Count != 0) throw new InvalidOperationException("Qi HUD fired on press");
            pile._GuiInput(up);
            pile.EmitSignal(Control.SignalName.MouseExited);
            if (requests.Count != 1 || panel._tip != null || panel._menu.Visible)
                throw new InvalidOperationException($"Qi HUD {button}: {requests.Count} commands or lingering UI");
            GD.Print($"[CombatCheck] Qi HUD: {button} released -> {requests.Single()}");
            return requests.Single();
        }
        finally { panel.Free(); }
    }

    internal static async Task CheckHud(Player player)
    {
        static void Check(bool ok, string detail)
        {
            if (!ok) throw new InvalidOperationException("Qi HUD: " + detail);
        }
        var activate = AccessTools.DeclaredMethod(typeof(NCombatUi), nameof(NCombatUi.Activate), [typeof(CombatState)]);
        Check(Harmony.GetPatchInfo(activate)?.Postfixes.Any(p => p.PatchMethod.DeclaringType == typeof(QiPanel)) == true,
            "combat UI hook");
        var tree = (SceneTree)Engine.GetMainLoop();
        var host = new Control { Size = new Vector2(1600, 900) };
        tree.Root.AddChild(host);
        try
        {
            var panel = new QiPanel { _player = player };
            host.AddChild(panel);
            panel.SetProcess(false);
            List<QiCommand> requests = [];
            panel.Build(requests.Add);
            panel.Refresh();
            // Use the installed, unmodified scenes without starting another run.
            var room = ResourceLoader.Load<PackedScene>(NCombatRoom.AssetPaths.Single()).Instantiate<Control>();
            var orb = ResourceLoader.Load<PackedScene>($"res://{ParentMod.Id}/scenes/fang_yuan_energy_counter.tscn").Instantiate<Control>();
            try
            {
                room.Size = new Vector2(1920, 1080);
                var ui = room.FindChildren("*", owned:false).OfType<NCombatUi>().Single();
                ui.Size = room.Size;
                var anchor = ui.GetNode<Control>("%EnergyCounterContainer");
                var label = orb.GetNode<Control>("Label");
                var draw = ui.FindChildren("*", owned:false).OfType<NDrawPileButton>().Single();
                // Bottom anchors are relative to zero until the room enters the tree.
                var bottom = new Vector2(0, room.Size.Y);
                var center = anchor.GetGlobalPosition() + bottom + CounterCenter(label);
                var drawBox = new Rect2(draw.GetGlobalPosition() + bottom, draw.Size);
                panel.Place(new Rect2(Vector2.Zero, room.Size), center);
                var iconBox = panel._pile.GetGlobalRect();
                Check(label.GetRect().HasArea() && !iconBox.Intersects(drawBox) &&
                    iconBox.GetCenter().DistanceTo(center) is > 99 and < 150, "native energy or draw pile collision");
                GD.Print($"[CombatCheck] Qi HUD: energy {center}, draw {drawBox}, Qi {iconBox}");
            }
            finally { room.Free(); orb.Free(); }
            Check(panel._icon.Texture.GetSize() == new Vector2(256, 256) && panel._count.Text == "7" && !panel._menu.Visible,
                "wrong pile texture, count or initial menu");
            foreach (var area in new[] { host.Size, new Vector2(800, 450), new Vector2(1920, 1080), new Vector2(2560, 1440) })
            {
                var bounds = new Rect2(new Vector2(0, area.X == 2560 ? 80 : 0), area);
                var unit = area.Y / 1080;
                var energy = new Rect2(bounds.Position + new Vector2(104, 830) * unit, new Vector2(118, 118) * unit);
                var draw = new Rect2(bounds.Position + new Vector2(0, 952) * unit, new Vector2(120, 128) * unit);
                panel.Place(bounds, energy.GetCenter());
                await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
                var box = panel._pile.GetGlobalRect();
                Check(bounds.Encloses(box) && !box.Intersects(energy) && !box.Intersects(draw) &&
                    box.GetCenter().DistanceTo(energy.GetCenter()) < 165 * unit, $"{area} pile at {box}, energy {energy}");
            }
            Check(!panel._inhale.Node.IsEnabled && panel._absorb.Node.Visible && panel._vent.Node.IsEnabled &&
                panel._split.Node.IsEnabled && panel._split.Node.Visible, "seven-card HUD");
            var pile = panel._pile;
            panel.Place(new Rect2(0, 0, 1920, 1080), new Vector2(164, 892));
            pile.EmitSignal(Control.SignalName.MouseEntered);
            await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
            panel.RefreshTip();
            var first = panel.PileTip();
            var rows = first.Description.Split('\n');
            Check(panel._tip is { } tip && tip.IsInsideTree() && first.Title!.Contains('7') &&
                !first.Description.Contains("GZR_KZB") && !first.Description.Contains('{') &&
                QiSea.Held(player).Take(PageSize).Select((card,i) => rows[3+i].EndsWith(card.Title)).All(x => x),
                "native hover or ordered card rows: " + first.Description);
            var column = panel._tipColumn ?? throw new InvalidOperationException("Qi HUD: no native text column");
            var description = column.GetChild<Control>(0).GetNode<RichTextLabel>("%Description").GetParsedText();
            Check(description.Contains(QiSea.Held(player)[0].Title) &&
                column.GetGlobalRect().End.Y <= panel._more.Node.GetGlobalRect().Position.Y, "native text or tip overlap");
            GD.Print($"[CombatCheck] Qi HUD: pile {pile.GetGlobalRect()}, tip {column.GetGlobalRect()}, " + description.Replace('\n', '|'));
            pile.ForceClick();
            using var wheel = new InputEventMouseButton { ButtonIndex = MouseButton.WheelDown, Pressed = true };
            pile.EmitSignal(Control.SignalName.GuiInput, wheel);
            Check(panel._page == 1 && panel._tipBody!.Contains(QiSea.Held(player)[6].Title), "wheel page");
            wheel.ButtonIndex = MouseButton.WheelUp;
            pile.EmitSignal(Control.SignalName.GuiInput, wheel);
            Check(panel._page == 0 && panel._tipBody!.Contains(first.Description), "reverse page");
            using var right = new InputEventMouseButton { ButtonIndex = MouseButton.Right, Pressed = true };
            pile._GuiInput(right);
            pile.EmitSignal(Control.SignalName.MouseExited);
            right.Pressed = false;
            pile._GuiInput(right);
            Check(panel._tip == null && panel._page == 0 && requests.Count == 0, "disabled left, drag-out or hover cleanup");
            panel._more.Node.ForceClick();
            Check(panel._menu.Visible && panel._split.Node.IsVisibleInTree(), "open arts");
            panel._more.Node.ForceClick();
            Check(!panel._menu.Visible, "close arts");
            pile.EmitSignal(Control.SignalName.MouseEntered);
            var retiring = panel._tip!;
            panel.Dismiss();
            Check(!panel.Visible && panel._tip == null && retiring.IsQueuedForDeletion(), "retired hover");
            await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
            await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
            Check(!IsInstanceValid(retiring), "hover survived exit");
            GD.Print("[CombatCheck] Qi HUD: native hover, duplicates, wheel pages, cancel, arts, 800/1600/1920/2560 layout passed");
        }
        finally { host.Free(); }
    }

    internal static async Task CheckView(Player player)
    {
        var tree = (SceneTree)Engine.GetMainLoop();
        var host = new Control { Size = new Vector2(1600, 900) };
        tree.Root.AddChild(host);
        try
        {
            var panel = new QiPanel { _player = player };
            host.AddChild(panel);
            panel.SetProcess(false);
            panel.Build(_ => throw new InvalidOperationException("Unexpected quick action"));
            panel.Refresh();
            QiAvatarView.CheckPortrait(player, host, panel);
            panel._more.Node.ForceClick();
            if (panel._plot.Visible || panel._arts.Count != 6 || panel._arts.Any(pair =>
                pair.Value.Node.Visible != QiAction.Available(player, pair.Key) ||
                pair.Value.Node.TooltipText.Contains("GZR_KZB") || pair.Value.Caption.Text.Contains("GZR_KZB")))
                throw new InvalidOperationException("Qi avatar actions: wrong branch, availability, or localization");

            // Force maximal occupancy without granting the player any powers or relics.
            panel._artsGrid.Visible = true;
            panel._artsGrid.Columns = 3;
            foreach (var key in panel._arts.Values) key.Node.Visible = true;
            panel._keepButton.Node.Visible = panel._plot.Visible = true;
            panel._split.Node.GetParent<HBoxContainer>().Visible = panel._split.Node.Visible = panel._absorb.Node.Visible = true;
            foreach (var size in new[] { new Vector2(800, 450), new Vector2(1440, 1080), new Vector2(2560, 1080) })
            {
                var bounds = new Rect2(Vector2.Zero, size);
                panel.Place(bounds);
                await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
                panel.Place(bounds);
                await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
                var rect = panel._menu.GetGlobalRect();
                if (!bounds.Encloses(rect) || rect.Intersects(panel._more.Node.GetGlobalRect()) || panel._arts.Values.Any(key =>
                    !key.Node.GetGlobalRect().HasArea() || !rect.Grow(1).Encloses(key.Node.GetGlobalRect())))
                    throw new InvalidOperationException($"Qi avatar panel: {rect} in {size}");
            }
            GD.Print("[CombatCheck] Qi avatar: transparent portrait, collision avoidance and full action grid at 800/1440/2560 passed");
        }
        finally { host.Free(); }
    }
#endif

    private void UpdateBody()
    {
        _absorb.Node.Visible = _player.GetRelic<XiDi>() is { IsMelted: false };
        _split.Node.Visible = _player.GetRelic<HuDi>() is { IsMelted: false };
        _split.Node.GetParent<HBoxContainer>().Visible = _absorb.Node.Visible || _split.Node.Visible;
        _keepButton.Node.Visible = QiSea.CanKeep(_player);
        if (!_keepButton.Node.Visible) _keep = false;
        _keepButton.Caption.Text = Text(_keep ? "KEEP_ON" : "KEEP_OFF");
        _keepButton.Caption.Modulate = _keep ? Jade : Cream;
        bool ready = ReadyForInput;
        UpdateArts(ready);
        SetEnabled(_inhale, ready && QiSea.CanInhale(_player));
        SetEnabled(_vent, ready && QiSea.CanVent(_player) && QiAction.Targets(_player).Any());
        SetEnabled(_split, ready && _vent.Node.IsEnabled && QiSea.CanSplit(_player));
        SetEnabled(_absorb, ready && _absorb.Node.Visible && QiSea.CanAbsorb(_player));
    }

    private void ToggleMenu()
    {
        if (_menu.Visible) { CloseMenu(); return; }
        ClearTip();
        _menu.Show();
        _more.Caption.Text = Text("CLOSE");
        Refresh();
        if (Pad)
        {
            var first = _menu.FindChildren("*", owned:false).OfType<NButton>().FirstOrDefault(n => n.IsVisibleInTree() && n.IsEnabled);
            (first ?? _more.Node).GrabFocus();
        }
    }

    private void CloseMenu()
    {
        _menu.Hide();
        _more.Caption.Text = Text("ARTS");
        if (Pad && _pile.IsVisibleInTree()) _pile.GrabFocus();
        _refresh = 0;
    }

    public override void _Input(InputEvent input)
    {
        if (_menu is not { Visible: true } || !IsVisibleInTree()) return;
        if (input is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left or MouseButton.Right } &&
            !_menu.GetGlobalRect().HasPoint(GetGlobalMousePosition()) && !_more.Node.GetGlobalRect().HasPoint(GetGlobalMousePosition()))
            CloseMenu(); // Don't eat the click on the battlefield.
        else if (input.IsActionPressed("ui_cancel"))
        {
            CloseMenu();
            GetViewport().SetInputAsHandled();
        }
    }

    private void PageInput(InputEvent input)
    {
        if (!_focused || _menu.Visible || QiSea.Count(_player) <= PageSize) return;
        if (input is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelDown } || input.IsActionPressed("ui_right")) ++_page;
        else if (input is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelUp } || input.IsActionPressed("ui_left")) --_page;
        else return;
        _pile.AcceptEvent();
        RefreshTip();
    }

    private HoverTip PileTip()
    {
        var held = QiSea.Held(_player);
        var title = Line("PILE");
        title.Add("Count", held.Count);
        var depth = Line("DEPTH");
        depth.Add("Depth", QiSea.Depth(_player));
        depth.Add("Charges", QiSea.Charges(_player));
        var damage = Line("DAMAGE");
        damage.Add("Damage", QiSea.VentDamage(_player));
        string ActionLine(string key, KeyButton action, string detail)
        {
            string prefix = Pad ? "" : Text(key) + " ";
            string label = prefix + action.Caption.Text;
            return action.Node.IsEnabled ? $"[gold]{label}[/gold]  {detail}" : $"{label}  {detail} · {Text("LOCKED")}";
        }
        var lines = new List<string>
        {
            ActionLine("LEFT", _inhale, depth.GetFormattedText()),
            ActionLine("RIGHT", _vent, damage.GetFormattedText())
        };
        if (Pad) lines.Add(Text("PAD"));
        if (_keep) lines.Add(Text("KEEP_ON"));
        lines.Add("");
        if (held.Count == 0) lines.Add(Text("EMPTY"));
        int pages = Math.Max(1, (held.Count + PageSize - 1) / PageSize);
        _page = (_page % pages + pages) % pages;
        for (int i = _page * PageSize; i < Math.Min(held.Count, (_page + 1) * PageSize); ++i)
        {
            var card = held[i];
            var aspect = QiSea.Flavor(card) switch
            {
                "剑气" => "BLADE", "罡气" => "AEGIS", "风气" => "WIND", "生气" => "VITAL", "浊气" => "TAINTED", _ => "PRIMAL"
            };
            lines.Add($"[gold]{Text(aspect)}[/gold]  {card.Title}");
        }
        if (pages > 1) lines.Add($"{Text(Pad ? "PAD_PAGES" : "PAGES")}  {_page + 1} / {pages}");
        return new HoverTip(title, string.Join('\n', lines));
    }

    private void RefreshTip()
    {
        if (!_pile.IsVisibleInTree() || _menu.Visible || _choosing) return;
        var data = PileTip();
        var body = data.Title + "\n" + data.Description;
        if (_tipBody != body || !IsInstanceValid(_tip) || _tip!.IsQueuedForDeletion())
        {
            _tip = NHoverTipSet.CreateAndShow(_pile, data);
            _tipColumn = _tip?.GetChildren().OfType<VFlowContainer>().FirstOrDefault();
            _tipBody = body;
        }
        if (_tip == null) return;
        // Like a pile, dock above the icon rather than covering energy/hand.
        // SetFollowOwner() can process once more after the owner has been freed.
        var anchor = (_more.Node.Visible ? _more.Node : _pile).GetGlobalRect().Position;
        if (_tipColumn is { Size.Y: > 0 } column)
        {
            var point = new Vector2(anchor.X, Math.Max(8, anchor.Y - column.Size.Y - 8));
            if (_tip.GlobalPosition != point) _tip.SetAlignmentBelow(point);
        }
        else _tip.SetAlignment(_pile, HoverTipAlignment.Right);
    }

    private void ClearTip()
    {
        if (_tip != null && IsInstanceValid(_pile)) NHoverTipSet.Remove(_pile);
        _tip = null;
        _tipColumn = null;
        _tipBody = null;
    }

    private void LeavePile()
    {
        _focused = _rightDown = false;
        _icon.Scale = Vector2.One;
        _page = 0;
        ClearTip();
    }

    private async Task Use(QiCommand command)
    {
        if (_choosing || !ReadyForInput || !Active() || NTargetManager.Instance.IsInSelection) return;
        _choosing = true;
        ClearTip();
        if (_menu.Visible) CloseMenu();
        try
        {
            Creature? target = null;
            bool exhale = command is QiCommand.Vent or QiCommand.Split;
            bool keep = exhale && _keep;
            if (exhale)
            {
                bool Available() => command == QiCommand.Split ? QiSea.CanSplit(_player) : QiSea.CanVent(_player);
                if (!Available()) return;
                target = await QiPicker.Choose(_player, _pile,
                    () => !Active() || !ReadyForInput || !Available() || (keep && !QiSea.CanKeep(_player)));
                if (target == null) return;
            }
            if (!Active() || !QiAction.Submit(_player, command, target, keep)) return;
            _debounce = .4;
        }
        finally { _choosing = false; _refresh = 0; }
    }

    private static Label Caption(int size, Color color)
    {
        var label = new Label
        {
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = MouseFilterEnum.Ignore, SizeFlagsHorizontal = SizeFlags.ExpandFill,
            ClipText = true, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis
        };
        label.ApplyLocaleFontSubstitution(FontType.Regular, "font");
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", color);
        return label;
    }

    private static StyleBoxFlat Style(string fill, string edge, int margin)
    {
        var style = new StyleBoxFlat { BgColor = new Color(fill), BorderColor = new Color(edge) };
        style.SetCornerRadiusAll(9);
        style.SetBorderWidthAll(1);
        style.SetContentMarginAll(margin);
        return style;
    }

    private static KeyButton AddButton(Control host, string name, string text, Action click, bool tab = false)
    {
        var node = new NButton
        {
            Name = name, FocusMode = FocusModeEnum.All, MouseFilter = MouseFilterEnum.Stop,
            SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(0, 38),
            MouseDefaultCursorShape = CursorShape.PointingHand
        };
        var face = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore };
        var normal = tab ? Style("101a22dc", "b59d68", 2) : Style("243945", "54717b", 3);
        var focus = Style("36585e", "ffe19c", 3);
        if (tab) { normal.SetCornerRadiusAll(18); focus.SetCornerRadiusAll(18); }
        face.AddThemeStyleboxOverride("panel", normal);
        node.AddChild(face);
        face.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var label = Caption(19, Gold);
        label.Text = text;
        face.AddChild(label);
        node.Focused += _ => face.AddThemeStyleboxOverride("panel", focus);
        node.Unfocused += _ => face.AddThemeStyleboxOverride("panel", normal);
        node.Released += _ => { if (node.IsEnabled && node.IsVisibleInTree()) click(); };
        host.AddChild(node);
        return new KeyButton(node, label);
    }

    private static void SetEnabled(KeyButton key, bool enabled)
    {
        if (key.Node.IsEnabled == enabled) return;
        if (enabled) key.Node.Enable(); else key.Node.Disable();
        key.Node.MouseDefaultCursorShape = enabled ? CursorShape.PointingHand : CursorShape.Arrow;
        key.Node.Modulate = enabled ? Colors.White : new Color("a4a6a8be");
    }
}
