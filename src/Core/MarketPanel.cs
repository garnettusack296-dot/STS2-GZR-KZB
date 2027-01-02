using Godot;
using GZR_KZB.Assets;
using HarmonyLib;
using MegaCrit.Sts2.Core.ControllerInput;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Merchant;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.Fonts;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.Core.Nodes.HoverTips;
using MegaCrit.Sts2.Core.Nodes.Relics;
using MegaCrit.Sts2.Core.Nodes.Screens.Map;
using MegaCrit.Sts2.Core.Nodes.Screens.ScreenContext;
using MegaCrit.Sts2.Core.Nodes.Screens.Shops;
using MegaCrit.Sts2.Core.Runs;

namespace GZR_KZB.Core;

// A second face of the merchant rug, NOT an IScreenContext. Never create a
// MerchantEntry for a preview: even the constructor can roll the shop RNG.
internal sealed partial class MarketPanel : Control
{
    private const string Face = "GzrHeaven", MarkName = "GzrRumorMark";
    private static readonly Color Gold = new("ffd984"), Cream = new("fff0d4");
    private static readonly Vector2 Canvas = new(1920, 1080);
    private enum Side { Merchant, Heaven, Scales, Purse, Offer }
    private Side _side;
    private MerchantInventory _stock = null!;
    private Player OwnerPlayer => _stock.Player;
    private Func<bool> _active = null!;
    private NMerchantInventory? _shop;
    private Control[] _shelves = [];
    private Control? _layer;
    private readonly List<NButton> _buttons = [];
    private readonly List<Control> _restore = [];
    private NButton? _hovered;
    private RelicModel? _selected;
    private int _offset;
    private bool _busy;
    private Texture2D? _coin;
    private Font? _priceFont;
    private string? _focus;
    private bool Live => !_busy && IsInsideTree() && IsVisibleInTree() && _active() && NModalContainer.Instance?.OpenModal == null;
    private static LocString Key(string key) => new("card_selection", "GZR_KZB_MARKET_" + key);
    private static string Text(string key) => Key(key).GetFormattedText();
    private static Texture2D Art(string image) => ResourceLoader.Load<Texture2D>($"{ModAssetPaths.ResourcePrefix}images/market/{image}.png");

    internal static void Initialize()
    {
        var harmony = new Harmony(Entry.ModId + ".MarketPanel");
        void Hook(Type type, string method, string callback, bool prefix = false)
        {
            try
            {
                var hook = new HarmonyMethod(typeof(MarketPanel), callback);
                harmony.Patch(AccessTools.DeclaredMethod(type, method), prefix: prefix ? hook : null, postfix: prefix ? null : hook);
            }
            catch (Exception ex) { Entry.Logger.Warn($"Market: {method} unavailable: {ex.Message}"); }
        }
        Hook(typeof(NMerchantInventory), nameof(NMerchantInventory.Open), nameof(OnOpened));
        Hook(typeof(NMerchantInventory), "UpdateNavigation", nameof(LinkStock));
        Hook(typeof(NMerchantInventory), "get_DefaultFocusedControl", nameof(RugFocus));
        Hook(typeof(NMerchantInventory), nameof(NMerchantInventory.Close), nameof(OnBack), prefix: true);
        Hook(typeof(NMapScreen), nameof(NMapScreen.Open), nameof(OnMapOpened));
    }

    private static void OnOpened(NMerchantInventory __instance)
    {
        var shop = __instance;
        try
        {
            if (shop.Inventory is not { IsBlitzShop: false } stock || !YellowMarket.Ready || !MarketRumors.Visible(stock.Player)) return;
            var face = shop.GetNodeOrNull<MarketPanel>(Face);
            if (face == null)
            {
                var shelves = new[] { "%CharacterCards", "%ColorlessCards", "%Relics", "%Potions", "%MerchantCardRemoval" }
                    .Select(path => shop.GetNodeOrNull<Control>(path)).OfType<Control>().ToArray();
                if (shelves.Length != 5) return; // leave nonstandard and other mods' shops intact
                face = Attach(shop, stock, () => shop.IsOpen && ActiveScreenContext.Instance.IsCurrent(shop) &&
                    !Blocked(shop), shelves);
                if (shop.GetNodeOrNull<Control>("%InputBlocker") is { } blocker && blocker.GetParent() == shop)
                    shop.MoveChild(face, blocker.GetIndex());
                shop.InventoryClosed += face.CloseFace;
            }
            face.Show();
            LinkStock(shop);
        }
        catch (Exception ex) { Entry.Logger.Warn($"Market: cannot attach to shop: {ex.Message}"); }
    }

    // v0.115 keeps this Control visible, switching only its mouse filter.
    internal static bool Blocked(NMerchantInventory shop) =>
        shop.GetNodeOrNull<Control>("%InputBlocker")?.MouseFilter == MouseFilterEnum.Stop;

    // The ordinary page keeps its own focus graph. Extend only its bottom edges.
    private static void LinkStock(NMerchantInventory __instance)
    {
        if (__instance.GetNodeOrNull<MarketPanel>(Face) is not { _side: Side.Merchant, Visible: true } page ||
            page._buttons.FirstOrDefault() is not { } portal) return;
        foreach (var slot in __instance.GetAllSlots().Where(s => s.Visible && s.Entry?.IsStocked == true))
        {
            if (slot.FocusNeighborBottom != slot.GetPath() && slot.FocusNeighborBottom != portal.GetPath()) continue;
            slot.FocusNeighborBottom = portal.GetPath();
            portal.FocusNeighborTop = slot.GetPath();
        }
    }

    private static void RugFocus(NMerchantInventory __instance, ref Control? __result)
    {
        if (__instance.GetNodeOrNull<MarketPanel>(Face) is { _side: not Side.Merchant, Visible: true } face &&
            __result != __instance.GetNodeOrNull<Control>("%InputBlocker")) __result = face.CurrentButton();
    }

    private static bool OnBack(NMerchantInventory __instance)
    {
        if (__instance.GetNodeOrNull<MarketPanel>(Face) is not { _side: not Side.Merchant, Visible: true } page) return true;
        if (page.Live) page.Back();
        return false;
    }

    internal static MarketPanel Attach(Control host, MerchantInventory stock, Func<bool> active, Control[] shelves)
    {
        var face = new MarketPanel { Name = Face, MouseFilter = MouseFilterEnum.Ignore, Size = Canvas,
            _stock = stock, _active = active, _shop = host as NMerchantInventory, _shelves = shelves };
        host.AddChild(face);
        void Fit()
        {
            float zoom = Mathf.Min(host.Size.X / Canvas.X, host.Size.Y / Canvas.Y);
            face.Scale = Vector2.One * (zoom > 0 ? zoom : 1);
            face.Position = (host.Size - Canvas * face.Scale) / 2;
        }
        Fit();
        host.Resized += Fit;
        face.TreeExiting += () => { host.Resized -= Fit; face.ClearTip(); face.RestoreShelves(); };
        if (face._shop?.GetAllSlots().FirstOrDefault() is { } slot)
        {
            face._priceFont = slot.GetNodeOrNull<Label>("%CostLabel")?.GetThemeFont("font");
            face._coin = slot.FindChildren("*", "TextureRect", owned: false).OfType<TextureRect>()
                .FirstOrDefault(n => n.Texture != null && (n.Name.ToString() + n.Texture.ResourcePath).Contains("gold", StringComparison.OrdinalIgnoreCase))?.Texture;
        }
        face.Turn(Side.Merchant);
        return face;
    }

    private void ClearTip()
    {
        if (_hovered == null) return;
        if (IsInstanceValid(_hovered)) NHoverTipSet.Remove(_hovered);
        _hovered = null;
        _shop?.MerchantHand.StopPointing(0f);
    }

    private void RestoreShelves()
    {
        foreach (var node in _restore) if (IsInstanceValid(node)) node.Show();
        _restore.Clear();
    }

    private void CloseFace()
    {
        Hide();
        ClearTip();
        RestoreShelves();
        if (_side != Side.Merchant && IsInsideTree() && !IsQueuedForDeletion() && GetParent()?.IsInsideTree() == true)
            Turn(Side.Merchant);
    }

    private void Back() => Turn(_side switch { Side.Offer => Side.Scales, Side.Scales or Side.Purse => Side.Heaven, _ => Side.Merchant });

    private void Turn(Side side, string? focus = null, bool failed = false)
    {
        ClearTip();
        if (_layer != null)
        {
            _layer.Hide();
            RemoveChild(_layer);
            _layer.QueueFree();
        }
        _buttons.Clear();
        _focus = focus;
        var earlier = _side;
        _side = side;
        _layer = new Control { Name = "Wares", Size = Canvas, MouseFilter = MouseFilterEnum.Ignore };
        AddChild(_layer);
        if (side == Side.Merchant)
        {
            RestoreShelves();
            _offset = 0;
            var portal = Action("Portal", new(1726, 882), new(246, 172), () =>
            {
                if (!_stock.TryBeginPurchase()) return;
                try { Turn(Side.Heaven); }
                finally { _stock.EndPurchase(); }
            }, () => [new HoverTip(Key("ENTRY"), Key("OPEN"))]);
            Image(portal, Art("Portal"), new(123, 64), new(132, 132));
            Write(portal, "‹  " + Text("ENTRY"), new(123, 147), 28, Gold);
            if (_shop != null) LinkStock(_shop);
        }
        else
        {
            if (earlier == Side.Merchant)
                foreach (var shelf in _shelves.Where(s => s.Visible)) { _restore.Add(shelf); shelf.Hide(); }
            Image(_layer, Art("Aether"), Canvas / 2, Canvas);
            Write(_layer, Text(side switch { Side.Purse => "PURSE", Side.Scales => "SCALE", Side.Offer => "CONFIRM", _ => "TITLE" }),
                new(946, 155), 42, Gold);
            Write(_layer, $"{Text("CASH")}  {OwnerPlayer.Gold}     ·     {Text("PURSE")}  {YellowMarket.Balance(OwnerPlayer)}", new(958, 910), 30, Cream);
            if (failed) Write(_layer, Text("PAY_FAIL"), new(958, 965), 25, new Color("ffb190"));
            switch (side)
            {
                case Side.Heaven: Display(); break;
                case Side.Purse: Purse(); break;
                case Side.Scales: Weigh(); break;
                case Side.Offer: Confirm(); break;
            }
            var back = Action("Back", new(1726, 882), new(246, 172), Back);
            Image(back, Art("Portal"), new(123, 64), new(128, 128));
            Write(back, Text(side == Side.Heaven ? "BACK" : side == Side.Offer ? "CANCEL" : "RETURN") + "  ›", new(123, 147), 28, Gold);
            Navigate();
            if (side != earlier) _layer.CreateTween().TweenProperty(_layer, "modulate:a", 1f, 0.18).From(0.2f);
        }
        if (IsVisibleInTree() && (earlier != Side.Merchant || side != Side.Merchant) &&
            NControllerManager.Instance?.IsUsingDirectionalNavigation == true) CurrentButton()?.GrabFocus();
    }

    private void Display()
    {
        foreach (var goods in YellowMarket.Stock(OwnerPlayer))
        {
            int i = goods.Slot;
            var pos = new Vector2(416 + 264 * (i % 5), 364 + 345 * (i / 5));
            if (goods.Sold) { Write(_layer!, Text("GONE"), pos, 27, new Color("d9b97b99")); continue; }
            bool valid = YellowMarket.CanBuy(OwnerPlayer, goods);
            var name = "Ware" + i;
            var button = Action(name, pos, new(228, 306), () =>
            {
                if (YellowMarket.CanBuy(OwnerPlayer, goods)) Transact(() => YellowMarket.Buy(OwnerPlayer, goods), Side.Heaven, name);
            }, () => goods.Card?.HoverTips ?? goods.Relic?.HoverTips ?? [new HoverTip(Key("MAP"), Key("MAP_DETAIL"))]);
            Preview(button, goods.Card, goods.Relic);
            if (!valid)
            {
                button.Modulate = new Color("d3ccbf");
                if (OwnerPlayer.Gold + (long)YellowMarket.Balance(OwnerPlayer) >= goods.Price)
                {
                    Write(button, Text("BLOCKED"), new(114, 286), 24, new Color("ffb19a"));
                    continue;
                }
            }
            Price(button, goods.Price, valid);
        }
        Prop("Scales", "Scale", "SCALE", "EXPLAIN", 370, () => Turn(Side.Scales));
        Prop("Wallet", "Purse", "PURSE", "PAY", 618, () => Turn(Side.Purse));
    }

    private void Prop(string name, string art, string caption, string hint, float y, Action click)
    {
        var item = Action(name, new(1726, y), new(232, 196), click, () => [new HoverTip(Key(caption), Key(hint))]);
        Image(item, Art(art), new(116, 76), new(156, 156));
        Write(item, Text(caption) + (caption == "PURSE" ? "  " + YellowMarket.Balance(OwnerPlayer) : ""), new(116, 173), 28, Gold);
    }

    private void Weigh()
    {
        var items = YellowMarket.Sellable(OwnerPlayer);
        _offset = Math.Min(_offset, Math.Max(0, (items.Count - 1) / 10 * 10));
        if (items.Count == 0)
        {
            Image(_layer!, Art("Scale"), new(954, 452), new(312, 312));
            Write(_layer!, Text("NONE"), new(954, 682), 30, Cream);
        }
        for (int i = 0; i < 10 && i + _offset < items.Count; i++)
        {
            var relic = items[i + _offset];
            var pos = new Vector2(416 + 264 * (i % 5), 334 + 308 * (i / 5));
            var button = Action("Item" + i, pos, new(228, 300), () =>
            {
                _selected = relic;
                Turn(Side.Offer, "Back"); // don't confirm an unspent recipe on a double click
            }, () => relic.HoverTips);
            Preview(button, null, relic);
            Price(button, YellowMarket.SellPrice(relic), true);
        }
        if (_offset > 0) Link("Previous", "‹", new(272, 495), () => { _offset -= 10; Turn(Side.Scales); }, 80);
        if (_offset + 10 < items.Count) Link("Next", "›", new(1652, 495), () => { _offset += 10; Turn(Side.Scales); }, 80);
        if (items.Count > 0) Write(_layer!, Text("EXPLAIN"), new(952, 832), 25, Cream, 1210);
    }

    private void Confirm()
    {
        var relic = _selected!;
        Image(_layer!, Art("Scale"), new(774, 379), new(300, 300));
        var item = Action("Scroll", new(1100, 386), new(228, 310), () => Inspect(null, relic), () => relic.HoverTips);
        Preview(item, null, relic);
        Price(item, YellowMarket.SellPrice(relic), true);
        Write(_layer!, Text(relic.IsUsedUp ? "SELL_USED" : "SELL_NEW"), new(956, 620), 29, Cream);
        // Both targets sit below every item hitbox, even in a full ten-scroll bag.
        Link("Cash", Text("TAKE"), new(745, 849), () => Transact(() => YellowMarket.Sell(OwnerPlayer, relic, false), Side.Scales));
        Link("Keep", Text("KEEP"), new(1165, 849), () => Transact(() => YellowMarket.Sell(OwnerPlayer, relic, true), Side.Scales));
    }

    private void Purse()
    {
        Image(_layer!, Art("Purse"), new(952, 340), new(248, 248));
        Write(_layer!, Text("PAY"), new(952, 503), 26, Cream, 1280);
        foreach (bool deposit in new[] { true, false })
        {
            int y = deposit ? 633 : 759;
            Write(_layer!, Text(deposit ? "STORE" : "FETCH"), new(486, y), 32, Gold);
            int wallet = deposit ? OwnerPlayer.Gold : YellowMarket.Balance(OwnerPlayer);
            int i = 0;
            foreach (int n in new[] { 10, 50, 100, 0 })
            {
                int amount = n == 0 ? wallet : n;
                string name = (deposit ? "Store" : "Fetch") + n;
                var button = Link(name, n == 0 ? Text("ALL") : n.ToString(), new(720 + 222 * i++, y),
                    () => Transact(() => YellowMarket.Transfer(OwnerPlayer, amount, deposit), Side.Purse, name), 182);
                if (amount <= 0 || amount > wallet) { button.Disable(); button.Modulate = new Color("988677"); }
            }
        }
    }

    private async void Transact(Func<Task<bool>> perform, Side after, string? focus = null)
    {
        if (!Live || !_stock.TryBeginPurchase()) return;
        _busy = true;
        ClearTip();
        var old = _layer;
        bool ok = false;
        try { ok = await perform(); }
        catch (Exception ex) { Entry.Logger.Error($"Market transaction: {ex}"); }
        finally { _stock.EndPurchase(); _busy = false; }
        if (IsInstanceValid(this) && IsInsideTree() && _layer == old && Visible)
            Safely(() => Turn(after, focus, !ok));
    }

    private void Safely(Action action)
    {
        try { action(); }
        catch (Exception ex)
        {
            Entry.Logger.Error($"Market rug: {ex}");
            ClearTip();
            RestoreShelves();
            _side = Side.Merchant;
            Hide();
        }
    }

    private NButton Link(string name, string label, Vector2 center, Action click, int width = 306)
    {
        var button = Action(name, center, new(width, 90), click);
        Image(button, Art("Brush"), button.Size / 2, button.Size);
        Write(button, label, button.Size / 2, width == 80 ? 60 : 34, Cream);
        return button;
    }

    private NButton Action(string name, Vector2 center, Vector2 size, Action click, Func<IEnumerable<IHoverTip>>? tips = null)
    {
        var button = new NButton { Name = name, Size = size, Position = center - size / 2, PivotOffset = size / 2,
            MouseFilter = MouseFilterEnum.Stop, FocusMode = FocusModeEnum.All, MouseDefaultCursorShape = CursorShape.PointingHand };
        _layer!.AddChild(button);
        _buttons.Add(button);
        button.Released += _ =>
        {
            if (button.IsEnabled && button.GetParent() == _layer && Live) Safely(click);
        };
        button.Focused += _ =>
        {
            if (!button.IsEnabled || button.GetParent() != _layer || !Live) return;
            ClearTip();
            _focus = name;
            _hovered = button;
            button.Scale = Vector2.One * 1.11f;
            button.ZIndex = 1;
            button.SelfModulate = Gold;
            if (_side != Side.Merchant) _shop?.MerchantHand.PointAtTarget(button, size * Scale * 0.44f);
            if (tips != null)
            {
                var tip = NHoverTipSet.CreateAndShow(button, tips());
                tip?.SetAlignment(button.GetGlobalRect(), HoverTip.GetHoverTipAlignment(button));
                tip?.SetFollowOwner();
            }
        };
        button.Unfocused += _ =>
        {
            if (_hovered == button) ClearTip();
            button.Scale = Vector2.One;
            button.ZIndex = 0;
            button.SelfModulate = Colors.White;
        };
        return button;
    }

    private static void Inspect(CardModel? card, RelicModel? relic)
    {
        if (card != null) NGame.Instance?.GetInspectCardScreen().Open([card], 0);
        else if (relic != null) NGame.Instance?.GetInspectRelicScreen().Open([relic], relic);
    }

    private void Preview(NButton slot, CardModel? card, RelicModel? relic)
    {
        var center = new Vector2(114, 133);
        if (card != null && NCard.Create(card) is { } node)
        {
            slot.AddChild(node);
            node.UpdateVisuals(PileType.None, CardPreviewMode.Normal);
            node.Scale = Vector2.One * 0.65f;
            node.Position = center - node.PivotOffset;
            node.MouseFilter = MouseFilterEnum.Ignore;
        }
        else if (relic != null && NRelic.Create(relic, NRelic.IconSize.Large) is { } icon)
        {
            slot.AddChild(icon);
            icon.Size = Vector2.One * 128;
            icon.Position = center - new Vector2(64, 84);
            icon.MouseFilter = MouseFilterEnum.Ignore;
            Write(slot, relic.Title.GetFormattedText(), new(114, 220), 23, Cream, 250);
        }
        else
        {
            Image(slot, Art("Map"), new(114, 110), new(162, 162));
            Write(slot, Text("MAP"), new(114, 220), 24, Cream, 248);
        }
        foreach (var ctrl in slot.FindChildren("*", "Control", owned: false).OfType<Control>()) ctrl.MouseFilter = MouseFilterEnum.Ignore;
        slot.GuiInput += input =>
        {
            if (!Live || card == null && relic == null ||
                input is not InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true } && !input.IsActionPressed(MegaInput.confirm)) return;
            slot.AcceptEvent();
            ClearTip();
            Inspect(card, relic);
        };
    }

    private void Price(Control button, int amount, bool available)
    {
        Image(button, _coin ?? Art("Cash"), new(78, 286), new(42, 42));
        var label = Write(button, amount.ToString(), new(137, 286), 34, available ? Cream : new Color("ff8472"));
        if (_priceFont != null) label.AddThemeFontOverride("font", _priceFont);
    }

    private static void Image(Control parent, Texture2D texture, Vector2 center, Vector2 size) =>
        parent.AddChild(new TextureRect { Texture = texture, MouseFilter = MouseFilterEnum.Ignore,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.Scale,
            Size = size, Position = center - size / 2 });

    private static Label Write(Control parent, string text, Vector2 center, int size, Color color, int width = 0)
    {
        var label = new Label { Text = text, MouseFilter = MouseFilterEnum.Ignore, HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center, AutowrapMode = width == 0 ? TextServer.AutowrapMode.Off : TextServer.AutowrapMode.WordSmart };
        label.ApplyLocaleFontSubstitution(FontType.Bold, "font");
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", color);
        label.AddThemeColorOverride("font_outline_color", new Color("1b0e1c"));
        label.AddThemeConstantOverride("outline_size", 6);
        parent.AddChild(label);
        label.Size = width == 0 ? label.GetCombinedMinimumSize() : new Vector2(width, 100);
        label.Position = center - label.Size / 2;
        return label;
    }

    private NButton? CurrentButton() => _buttons.FirstOrDefault(b => b.IsEnabled && b.Name.ToString() == _focus) ?? _buttons.FirstOrDefault(b => b.IsEnabled);

    // Keep focus on the visible face; an empty or sold-out row must not return
    // focus to invisible stock when a picker or the deck overlay closes.
    private void Navigate()
    {
        var all = _buttons.Where(b => b.IsEnabled).ToArray();
        static Vector2 Mid(Control b) => b.Position + b.Size / 2;
        foreach (var button in all)
        {
            NodePath Next(Vector2 direction)
            {
                var choices = all.Select(b => (b, d: Mid(b) - Mid(button))).Where(c => c.d.Dot(direction) > 20);
                var target = choices.OrderBy(c => c.d.Length() + 2.4f * Mathf.Abs(c.d.Cross(direction))).Select(c => c.b).FirstOrDefault();
                return (target ?? button).GetPath();
            }
            button.FocusNeighborLeft = Next(Vector2.Left);
            button.FocusNeighborRight = Next(Vector2.Right);
            button.FocusNeighborTop = Next(Vector2.Up);
            button.FocusNeighborBottom = Next(Vector2.Down);
        }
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

    internal static void SetMark(Control node, bool marked)
    {
        var ring = node.GetNodeOrNull<Panel>(MarkName);
        if (!marked) { ring?.Hide(); return; }
        if (ring == null)
        {
            ring = new Panel { Name = MarkName, MouseFilter = MouseFilterEnum.Ignore };
            var style = new StyleBoxFlat { DrawCenter = false, BorderColor = new Color("ffc74b"), ShadowColor = new Color("552705aa"), ShadowSize = 5 };
            style.SetBorderWidthAll(4);
            style.SetCornerRadiusAll(60);
            ring.AddThemeStyleboxOverride("panel", style);
            node.AddChild(ring);
            ring.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        }
        ring.Show();
    }
}
