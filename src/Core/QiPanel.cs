using Godot;
using GZR_KZB.Relics;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.Fonts;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Screens.ScreenContext;

namespace GZR_KZB.Core;

// The HUD is owned by one combat UI. Don't patch the hand or put a full-screen
// input catcher over it. A player can first acquire this path *during* combat.
internal sealed partial class QiPanel : PanelContainer
{
    private const int PageSize = 3;
    private const string PanelName = "GzrQiSea";
    private const float OpenWidth = 358, LeftMargin = 18;
    private static readonly Color Gold = new("ffe19c"), Jade = new("91f3dc"), Cream = new("f6eed7");
    private sealed record KeyButton(NButton Node, Label Caption);
    private readonly List<(HBoxContainer Row, Label Aspect, Label Name)> _cards = [];
    private readonly Dictionary<QiCommand, KeyButton> _arts = [];
    private Player _player = null!;
    private VBoxContainer _body = null!;
    private GridContainer _artsGrid = null!;
    private HBoxContainer _pages = null!, _plot = null!;
    private Label _stats = null!, _pageNo = null!, _host = null!;
    private KeyButton _detonate = null!;
    private KeyButton _head = null!, _inhale = null!, _vent = null!, _split = null!, _absorb = null!, _keepButton = null!;
    private Control? _handEntry;
    private NodePath? _panelPath;
    private bool _folded, _keep, _choosing;
    private int _page;
    private double _refresh, _debounce;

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
        if (NControllerManager.Instance?.IsUsingDirectionalNavigation != true) { UnlinkHand(); return; }
        var hand = GetParent<NCombatUi>().Hand;
        var first = (Control?)hand.ActiveHolders.FirstOrDefault() ?? hand.CardHolderContainer;
        if (first != _handEntry) UnlinkHand();
        var path = first.GetPath();
        if (first.FocusNeighborBottom != path) return;
        _handEntry = first;
        _panelPath = _head.Node.GetPath();
        first.FocusNeighborBottom = _panelPath;
        _head.Node.FocusNeighborTop = path;
    }

    private void UnlinkHand()
    {
        if (_handEntry is { } entry && IsInstanceValid(entry) && entry.IsInsideTree() && entry.FocusNeighborBottom == _panelPath)
            entry.FocusNeighborBottom = entry.GetPath();
        _handEntry = null;
        _panelPath = null;
    }

    public override void _ExitTree() => UnlinkHand();

    public override void _Process(double delta)
    {
        _debounce -= delta;
        if ((_refresh -= delta) > 0) return;
        _refresh = Visible ? .15 : .3;
        try
        {
            if (_choosing || !Active() || NTargetManager.Instance.IsInSelection) { UnlinkHand(); Hide(); return; }
            if (_body == null) Build();
            Refresh();
            Show();
            LinkHand();
        }
        catch (Exception ex)
        {
            UnlinkHand();
            Hide();
            SetProcess(false);
            Entry.Logger.Warn("Qi Sea panel hidden for this combat: " + ex.Message);
        }
    }

    private void Build()
    {
        AddThemeStyleboxOverride("panel", Style("10262df2", "8bbbaa", 9));
        var column = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        column.AddThemeConstantOverride("separation", 6);
        AddChild(column);
        _head = AddButton(column, "Fold", "", () => { _folded = !_folded; _refresh = 0; });
        _body = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        _body.AddThemeConstantOverride("separation", 5);
        column.AddChild(_body);
        _stats = Caption(18, Cream);
        _body.AddChild(_stats);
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
        for (int i = 0; i < PageSize; ++i)
        {
            var row = Row();
            var aspect = Caption(17, Colors.White);
            aspect.CustomMinimumSize = new Vector2(84, 24);
            aspect.SizeFlagsHorizontal = SizeFlags.Fill;
            var title = Caption(18, Cream);
            title.HorizontalAlignment = HorizontalAlignment.Left;
            title.MouseFilter = MouseFilterEnum.Pass;
            row.AddChild(aspect);
            row.AddChild(title);
            _cards.Add((row, aspect, title));
        }
        _pages = Row();
        AddButton(_pages, "Previous", Text("PREVIOUS"), () => { --_page; _refresh = 0; });
        _pageNo = Caption(17, Cream);
        _pages.AddChild(_pageNo);
        AddButton(_pages, "Next", Text("NEXT"), () => { ++_page; _refresh = 0; });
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
        var header = Line(_folded ? "OPEN" : "FOLD");
        header.Add("Count", QiSea.Count(_player));
        _head.Caption.Text = header.GetFormattedText();
        _body.Visible = !_folded;
        if (!_folded) UpdateBody();

        // Keep clear of the relic bar and hand. Use the combat canvas, not desktop pixels.
        var bounds = GetParent<CanvasItem>().GetGlobalTransformWithCanvas().AffineInverse() * GetViewportRect();
        Place(bounds);
    }

    private static float PanelScale(Vector2 size) => Mathf.Min(1.1f, Mathf.Min(size.X / 1600f, size.Y / 1000f));

    // Reserve the open panel's lane even while selecting cards or folding the HUD.
    internal static Rect2 OpenLane(Rect2 bounds) => new(bounds.Position,
        new Vector2((LeftMargin + OpenWidth) * PanelScale(bounds.Size), bounds.Size.Y));

    private void Place(Rect2 bounds)
    {
        CustomMinimumSize = new Vector2(_folded ? 226 : OpenWidth, 0);
        ResetSize();
        Scale = Vector2.One * Mathf.Min(PanelScale(bounds.Size), bounds.Size.Y * .51f / Mathf.Max(1, Size.Y));
        Position = (bounds.Position + new Vector2(LeftMargin * Scale.X, bounds.Size.Y * .18f)).Round();
    }

#if COMBAT_CHECK
    // The isolated battle has no NRun. Exercise the actual controls under a
    // plain canvas; test the action queue separately from the local input gate.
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
            panel.Build();
            panel.Refresh();
            foreach (var area in new[] { host.Size, new Vector2(800, 450), new Vector2(1920, 1080) })
            {
                var bounds = new Rect2(Vector2.Zero, area);
                panel.Place(bounds);
                await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
                await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
                Check(bounds.Encloses(panel.GetGlobalRect()) && panel.GetGlobalRect().End.Y < area.Y * .72f,
                    $"out of bounds: {area}, {panel.GetGlobalRect()}");
                Check(panel._stats.Size.X > 0 && !panel._stats.Text.Contains('{') && !panel._stats.Text.Contains("GZR_KZB"), "stats");
            }
            Check(panel._pages.Visible && panel._cards.All(row => row.Row.Visible) &&
                panel._absorb.Node.Visible && panel._vent.Node.IsEnabled && panel._split.Node.IsEnabled &&
                panel._split.Node.Visible, "seven-card HUD");
            panel.FindChildren("Next", owned:false).OfType<NButton>().Single().ForceClick();
            panel.Refresh();
            Check(panel._page == 1 && panel._cards[0].Name.Text == QiSea.Held(player)[3].Title, "next page");
            panel._head.Node.ForceClick();
            panel.Refresh();
            Check(!panel._body.Visible, "fold");
            panel._head.Node.ForceClick();
            panel.Refresh();
            Check(panel._body.Visible, "unfold");
            GD.Print("[CombatCheck] Qi HUD: attached hook, native buttons, fold, page, 800/1600/1920 layout passed");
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
            panel.Build();
            panel.Refresh();
            QiAvatarView.CheckPortrait(player, host, panel);
            if (panel._plot.Visible || panel._arts.Count != 6 || panel._arts.Any(pair =>
                pair.Value.Node.Visible != QiAction.Available(player, pair.Key) ||
                pair.Value.Node.TooltipText.Contains("GZR_KZB") || pair.Value.Caption.Text.Contains("GZR_KZB")))
                throw new InvalidOperationException("Qi avatar actions: wrong branch, availability, or localization");

            // Force maximal occupancy without granting the player any powers or relics.
            panel._artsGrid.Visible = true;
            panel._artsGrid.Columns = 3;
            foreach (var key in panel._arts.Values) key.Node.Visible = true;
            panel._keepButton.Node.Visible = panel._pages.Visible = true;
            panel._split.Node.GetParent<HBoxContainer>().Visible = panel._split.Node.Visible = panel._absorb.Node.Visible = true;
            foreach (var card in panel._cards) card.Row.Visible = true;
            foreach (var size in new[] { new Vector2(800, 450), new Vector2(1440, 1080), new Vector2(2560, 1080) })
            {
                var bounds = new Rect2(Vector2.Zero, size);
                panel.Place(bounds);
                await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
                panel.Place(bounds);
                await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
                var rect = panel.GetGlobalRect();
                if (!bounds.Encloses(rect) || rect.End.Y > size.Y * .71f || panel._arts.Values.Any(key =>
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
        var line = Line("STATS");
        line.Add("Depth", QiSea.Depth(_player));
        line.Add("Charges", QiSea.Charges(_player));
        line.Add("Damage", QiSea.VentDamage(_player));
        _stats.Text = line.GetFormattedText();
        var held = QiSea.Held(_player);
        int pages = Math.Max(1, (held.Count + PageSize - 1) / PageSize);
        _page = (_page % pages + pages) % pages;
        _pages.Visible = pages > 1;
        _pageNo.Text = $"{_page + 1} / {pages}";
        for (int i = 0; i < PageSize; ++i)
        {
            var (row, aspect, title) = _cards[i];
            int index = _page * PageSize + i;
            row.Visible = index < held.Count;
            if (!row.Visible) continue;
            var card = held[index];
            var (key, color) = QiSea.Flavor(card) switch
            {
                "剑气" => ("BLADE", "ffac94"), "罡气" => ("AEGIS", "a9d6ff"),
                "风气" => ("WIND", "90efea"), "生气" => ("VITAL", "aff3a2"),
                "浊气" => ("TAINTED", "d6b4ff"), _ => ("PRIMAL", "ffe19c")
            };
            aspect.Text = Text(key);
            aspect.Modulate = new Color(color);
            title.Text = title.TooltipText = card.Title;
        }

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

    private async Task Use(QiCommand command)
    {
        if (_choosing || !ReadyForInput || !Active() || NTargetManager.Instance.IsInSelection) return;
        _choosing = true;
        try
        {
            Creature? target = null;
            bool exhale = command is QiCommand.Vent or QiCommand.Split;
            bool keep = exhale && _keep;
            if (exhale)
            {
                bool Available() => command == QiCommand.Split ? QiSea.CanSplit(_player) : QiSea.CanVent(_player);
                if (!Available()) return;
                target = await QiPicker.Choose(_player, command == QiCommand.Split ? _split.Node : _vent.Node,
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

    private static KeyButton AddButton(Control host, string name, string text, Action click)
    {
        var node = new NButton
        {
            Name = name, FocusMode = FocusModeEnum.All, MouseFilter = MouseFilterEnum.Stop,
            SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(0, 38),
            MouseDefaultCursorShape = CursorShape.PointingHand
        };
        var face = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore };
        var normal = Style("204349", "648e88", 3);
        var focus = Style("375d5e", "ffe19c", 3);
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
