using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.ControllerInput;
using MegaCrit.Sts2.Core.Entities.Merchant;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.Fonts;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.Core.Nodes.Screens.Map;
using MegaCrit.Sts2.Core.Nodes.Screens.ScreenContext;
using MegaCrit.Sts2.Core.Nodes.Screens.Shops;
using MegaCrit.Sts2.Core.Runs;

namespace GZR_KZB.Core;

// The entry belongs to the rug, not the room or a global HUD. The dialog lives
// in the game's modal layer so the shop, map and pause hotkeys stay underneath.
internal sealed partial class MarketPanel : Control, IScreenContext
{
    private const string EntryName = "GzrRumorEntry";
    private const string MarkName = "GzrRumorMark";
    private static readonly Color Gold = new("f6d487"), Cream = new("ffefd2");
    private NButton _entry = null!;
    private PanelContainer _sheet = null!;
    private VBoxContainer _messages = null!;
    private readonly List<BoxContainer> _offerLines = [];
    public Control DefaultFocusedControl { get; private set; } = null!;

    internal static void Initialize()
    {
        var harmony = new Harmony(Entry.ModId + ".MarketPanel");
        void Hook(Type type, string method, string callback)
        {
            try
            {
                harmony.Patch(AccessTools.DeclaredMethod(type, method),
                    postfix: new HarmonyMethod(typeof(MarketPanel), callback));
            }
            catch (Exception ex) { Entry.Logger.Warn($"Market: {method} unavailable: {ex.Message}"); }
        }
        Hook(typeof(NMerchantInventory), nameof(NMerchantInventory.Open), nameof(OnOpened));
        Hook(typeof(NMerchantInventory), "UpdateNavigation", nameof(LinkStock));
        Hook(typeof(NMapScreen), nameof(NMapScreen.Open), nameof(OnMapOpened));
    }

    private static string Text(string key) => new LocString("card_selection", "GZR_KZB_MARKET_" + key).GetFormattedText();

    private static void OnOpened(NMerchantInventory __instance)
    {
        try
        {
            var shop = __instance;
            if (shop.Inventory is not { IsBlitzShop: false } stock || !MarketRumors.Visible(stock.Player)) return;
            if (shop.GetNodeOrNull<NButton>(EntryName) == null)
            {
                var entry = AddEntry(shop, stock, () => shop.IsOpen && ActiveScreenContext.Instance.IsCurrent(shop));
                if (shop.GetNodeOrNull<Control>("%InputBlocker") is { } blocker && blocker.GetParent() == shop)
                    shop.MoveChild(entry, blocker.GetIndex());
                shop.InventoryClosed += () => { DismissFor(entry); entry.Hide(); };
            }
            shop.GetNode<NButton>(EntryName).Show();
            LinkStock(shop);
        }
        catch (Exception ex) { Entry.Logger.Warn($"Market: cannot attach to shop: {ex.Message}"); }
    }

    // The stock rebuilds these links after each sale. Only extend dead ends;
    // leave all existing paths between cards, relics and card removal intact.
    private static void LinkStock(NMerchantInventory __instance)
    {
        if (__instance.GetNodeOrNull<NButton>(EntryName) is not { Visible: true } entry) return;
        var path = entry.GetPath();
        foreach (var slot in __instance.GetAllSlots().Where(s => s.Visible && s.Entry?.IsStocked == true))
        {
            if (slot.FocusNeighborBottom != slot.GetPath() && slot.FocusNeighborBottom != path) continue;
            slot.FocusNeighborBottom = path;
            entry.FocusNeighborTop = slot.GetPath();
        }
    }

    internal static NButton AddEntry(Control host, MerchantInventory stock, Func<bool> active)
    {
        var entry = Button(EntryName, Text("ENTRY"));
        host.AddChild(entry);
        entry.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomRight);
        entry.OffsetLeft = -264;
        entry.OffsetTop = -92;
        entry.OffsetRight = -32;
        entry.OffsetBottom = -24;
        entry.TreeExiting += () => DismissFor(entry);
        entry.Released += _ =>
        {
            if (!entry.IsEnabled || !entry.IsVisibleInTree() || !active() ||
                NModalContainer.Instance is not { OpenModal: null } modal) return;
            var panel = new MarketPanel { _entry = entry };
            try
            {
                panel.Build(stock);
                modal.Add(panel);
                if (NControllerManager.Instance?.IsUsingDirectionalNavigation == true)
                    panel.DefaultFocusedControl.GrabFocus();
            }
            catch (Exception ex)
            {
                if (modal.OpenModal == panel) modal.ClearIfOpen(panel);
                else panel.QueueFree();
                Entry.Logger.Warn($"Market: cannot display offers: {ex.Message}");
            }
        };
        return entry;
    }

    private static void DismissFor(NButton entry)
    {
        if (NModalContainer.Instance?.OpenModal is MarketPanel panel && panel._entry == entry) panel.Dismiss();
    }

    private void Dismiss()
    {
        if (!IsInstanceValid(this) || NModalContainer.Instance is not { } modal || modal.OpenModal != this) return;
        Hide();
        modal.ClearIfOpen(this);
    }

    private void BackToShop()
    {
        if (NModalContainer.Instance?.OpenModal != this) return;
        Dismiss();
        if (NControllerManager.Instance?.IsUsingDirectionalNavigation == true &&
            IsInstanceValid(_entry) && _entry.IsVisibleInTree()) _entry.GrabFocus();
    }

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        Resized += Arrange;
        _sheet.MinimumSizeChanged += Arrange;
        _messages.MinimumSizeChanged += Arrange;
        Arrange();
        foreach (var key in new[] { MegaInput.cancel, MegaInput.pauseAndBack, MegaInput.back })
            NHotkeyManager.Instance?.PushHotkeyReleasedBinding(key, this, BackToShop);
    }

    public override void _ExitTree()
    {
        foreach (var key in new[] { MegaInput.cancel, MegaInput.pauseAndBack, MegaInput.back })
            NHotkeyManager.Instance?.RemoveHotkeyReleasedBinding(key, this, BackToShop);
    }

    private void Arrange()
    {
        if (Size.X <= 0 || Size.Y <= 0) return;
        // Wrapped labels can report a huge height before their first horizontal
        // layout. Give them a real width and remeasure, never scale that height to fit.
        var bounds = (Size * 0.94f).Floor();
        var width = Mathf.Min(1040f, bounds.X);
        foreach (var line in _offerLines) line.Vertical = width < 760;
        // The scroll viewport keeps the message height out of the sheet minimum.
        var height = _sheet.GetCombinedMinimumSize().Y + _messages.GetCombinedMinimumSize().Y;
        _sheet.Size = new Vector2(width, Mathf.Min(bounds.Y, height));
        _sheet.Position = ((Size - _sheet.Size) * 0.5f).Floor();
    }

    private void Build(MerchantInventory stock)
    {
        Player player = stock.Player;
        _sheet = new PanelContainer { Name = "Sheet" };
        _sheet.AddThemeStyleboxOverride("panel", Paper("18252a", "d09e56", 30));
        AddChild(_sheet);
        var list = new VBoxContainer();
        list.AddThemeConstantOverride("separation", 16);
        _sheet.AddChild(list);
        var header = new HBoxContainer();
        list.AddChild(header);
        header.AddChild(Caption(Text("TITLE"), 40, Gold, wrap: true));
        var wallet = Caption($"{player.Gold} {Text("GOLD")}", 26, Gold, right: true);
        wallet.SizeFlagsHorizontal = SizeFlags.ShrinkEnd;
        header.AddChild(wallet);
        var scroll = new ScrollContainer
        {
            Name = "Messages", SizeFlagsVertical = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            VerticalScrollMode = ScrollContainer.ScrollMode.Reserve
        };
        list.AddChild(scroll);
        _messages = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _messages.AddThemeConstantOverride("separation", 16);
        scroll.AddChild(_messages);
        var status = MarketRumors.Status(player);
        if (!string.IsNullOrWhiteSpace(status)) _messages.AddChild(Caption(status, 25, Cream, wrap: true));
        var buttons = new List<NButton>();
        foreach (var offer in MarketRumors.Offers(player))
        {
            var row = new PanelContainer { Name = "Offer" + offer.Kind };
            row.AddThemeStyleboxOverride("panel", Paper("26383b", "647267", 16));
            _messages.AddChild(row);
            var line = new BoxContainer();
            _offerLines.Add(line);
            line.AddThemeConstantOverride("separation", 20);
            row.AddChild(line);
            var details = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            line.AddChild(details);
            details.AddChild(Caption(offer.Title, 30, Gold, wrap: true));
            details.AddChild(Caption(offer.Description, 24, Cream, wrap: true));
            var buy = Button("Buy", $"{Text("BUY")}  ·  {offer.Cost} {Text("GOLD")}");
            buy.SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
            line.AddChild(buy);
            if (!offer.Available)
            {
                buy.Disable();
                buy.MouseDefaultCursorShape = CursorShape.Arrow;
                buy.Modulate = new Color("cf9b93");
                continue;
            }
            buttons.Add(buy);
            // Show the description too, not just the focused button, whenever it fits.
            buy.FocusEntered += () => scroll.EnsureControlVisible(row.Size.Y <= scroll.Size.Y ? row : buy);
            buy.Released += _ =>
            {
                if (NModalContainer.Instance?.OpenModal != this || !_entry.IsEnabled || !stock.TryBeginPurchase()) return;
                TaskHelper.RunSafely(Purchase(stock, offer));
            };
        }
        var back = Button("Back", Text("BACK"));
        back.SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
        back.Released += _ => BackToShop();
        buttons.Add(back);
        list.AddChild(back);
        DefaultFocusedControl = buttons[0];
        for (var i = 0; i < buttons.Count; i++)
        {
            var button = buttons[i];
            button.FocusPrevious = button.FocusNeighborTop = button.GetPathTo(buttons[(i + buttons.Count - 1) % buttons.Count]);
            button.FocusNext = button.FocusNeighborBottom = button.GetPathTo(buttons[(i + 1) % buttons.Count]);
            button.FocusNeighborLeft = button.FocusNeighborRight = new NodePath(".");
        }
    }

    private async Task Purchase(MerchantInventory stock, MarketOffer offer)
    {
        // FromSimpleGrid uses the overlay stack *below* NModalContainer. Clear
        // the modal and its hotkey block before opening the native picker.
        var entry = _entry;
        try
        {
            entry.Disable();
            Dismiss();
            await MarketRumors.Buy(stock.Player, offer);
        }
        finally
        {
            stock.EndPurchase();
            if (IsInstanceValid(entry) && entry.IsInsideTree()) entry.Enable();
        }
    }

    private static Label Caption(string text, int size, Color color, bool wrap = false, bool right = false)
    {
        var label = new Label
        {
            Text = text, MouseFilter = MouseFilterEnum.Ignore, SizeFlagsHorizontal = SizeFlags.ExpandFill,
            HorizontalAlignment = right ? HorizontalAlignment.Right : HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center,
            AutowrapMode = wrap ? TextServer.AutowrapMode.WordSmart : TextServer.AutowrapMode.Off
        };
        label.ApplyLocaleFontSubstitution(size >= 30 ? FontType.Bold : FontType.Regular, "font");
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", color);
        return label;
    }

    private static StyleBoxFlat Paper(string fill, string border, int margin)
    {
        var style = new StyleBoxFlat { BgColor = new Color(fill), BorderColor = new Color(border) };
        style.SetCornerRadiusAll(12);
        style.SetBorderWidthAll(2);
        style.SetContentMarginAll(margin);
        return style;
    }

    private static NButton Button(string name, string text)
    {
        var button = new NButton
        {
            Name = name, FocusMode = FocusModeEnum.All, MouseFilter = MouseFilterEnum.Stop,
            CustomMinimumSize = new Vector2(232, 68), SizeFlagsVertical = SizeFlags.ShrinkCenter,
            MouseDefaultCursorShape = CursorShape.PointingHand
        };
        var idle = Paper("603622", "d6a45c", 6);
        var hover = Paper("894721", "fff4a9", 6);
        var face = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore };
        face.AddThemeStyleboxOverride("panel", idle);
        button.AddChild(face);
        face.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var label = Caption(text, 24, Cream);
        label.HorizontalAlignment = HorizontalAlignment.Center;
        face.AddChild(label);
        button.Focused += _ => face.AddThemeStyleboxOverride("panel", hover);
        button.Unfocused += _ => face.AddThemeStyleboxOverride("panel", idle);
        return button;
    }

    private static void OnMapOpened(NMapScreen __instance, RunState ____runState, Control ____points)
    {
        try
        {
            if (!__instance.IsOpen || ____runState?.Players is not [var player]) return;
            foreach (var node in ____points.GetChildren().OfType<NMapPoint>())
                SetMark(node, node.Point.PointType == MapPointType.Unknown && MarketRumors.Mark(player, node.Point));
        }
        catch (Exception ex) { Entry.Logger.Warn($"Market: map mark skipped: {ex.Message}"); }
    }

    // A separate, click-through ring: never change quest flags, node color,
    // selection/hover state, or the player's map drawings.
    internal static void SetMark(Control node, bool marked)
    {
        var ring = node.GetNodeOrNull<Panel>(MarkName);
        if (!marked)
        {
            ring?.Hide();
            return;
        }
        if (ring == null)
        {
            ring = new Panel { Name = MarkName, MouseFilter = MouseFilterEnum.Ignore };
            var style = Paper("00000000", "ffc74b", 0);
            style.DrawCenter = false;
            style.SetBorderWidthAll(4);
            style.SetCornerRadiusAll(60);
            style.ShadowColor = new Color("552705aa");
            style.ShadowSize = 5;
            ring.AddThemeStyleboxOverride("panel", style);
            node.AddChild(ring);
            ring.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        }
        ring.Show();
    }
}
