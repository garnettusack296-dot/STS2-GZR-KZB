#if COMBAT_CHECK
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.ControllerInput;
using MegaCrit.Sts2.Core.Entities.CardRewardAlternatives;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Merchant;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.Core.Nodes.Screens.Map;
using MegaCrit.Sts2.Core.Nodes.Screens.Shops;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.TestSupport;

namespace GZR_KZB.Core;

internal static class MarketPanelCheck
{
    // Keep the grid pending for one interaction, rather than auto-cancelling
    // synchronously and missing a modal left on top of the real picker.
    private sealed class CancelPicker : ICardSelector
    {
        internal readonly TaskCompletionSource<IEnumerable<CardModel>> Choice = new();
        internal int Calls;

        public Task<IEnumerable<CardModel>> GetSelectedCards(IEnumerable<CardModel> options, int minSelect, int maxSelect)
        {
            if (minSelect == 0 && maxSelect == 1 && options.Any()) Calls++;
            return Choice.Task;
        }

        public CardRewardSelection GetSelectedCardReward(IReadOnlyList<CardCreationResult> options,
            IReadOnlyList<CardRewardAlternative> alternatives) => throw new NotSupportedException();
    }

    internal static async Task Run(Player player)
    {
        static void Check(bool ok, string detail)
        {
            if (!ok) throw new InvalidOperationException("Market panel: " + detail);
        }
        foreach (var type in new[] { typeof(NMerchantInventory), typeof(NMapScreen) })
            Check(Harmony.GetPatchInfo(AccessTools.DeclaredMethod(type, "Open"))?.Postfixes
                .Any(p => p.PatchMethod.DeclaringType == typeof(MarketPanel)) == true, type.Name + " hook");

        // SetUpTest has a merchant model but no NRun. Supply just the rug's
        // parent Control; use actual game buttons, modal, hotkeys and selector.
        Check(TestMode.IsOn && DisplayServer.GetName() == "headless" && NRun.Instance == null, "requires isolated test run");
        var tree = (SceneTree)Engine.GetMainLoop();
        var native = NModalContainer.Instance ?? throw new InvalidOperationException("No native modal container");
        var startup = native.OpenModal;
        var eligible = MarketRumors.Visible(player);
        GD.Print($"[CombatCheck] Market context: eligible={eligible}, startup={startup?.GetType().Name ?? "none"}, " +
            $"visibleInTree={(startup is CanvasItem item && GodotObject.IsInstanceValid(item) && item.IsVisibleInTree())}");
        Check(eligible, "merchant not eligible");
        var modal = native;
        var setHost = AccessTools.PropertySetter(typeof(NModalContainer), nameof(NModalContainer.Instance));
        var host = new Control { Size = new Vector2(1600, 900) };
        var stock = new MerchantInventory(player);
        var gold = player.Gold;
        var previous = TestMode.IsOn;
        try
        {
            player.Gold = 0;
            tree.Root.AddChild(host);
            var active = startup != null;
            var entry = MarketPanel.AddEntry(host, stock, () => active);
            if (startup != null)
            {
                // The menu can already own a startup prompt. Verify the real
                // gate, then borrow a separate native host without clearing it.
                entry.ForceClick();
                Check(native.OpenModal == startup, "replaced startup modal");
                modal = new NModalContainer { Size = host.Size };
                modal.AddChild(new ColorRect { Name = "Backstop", Size = host.Size });
                setHost.Invoke(null, [null]); // _Ready installs the singleton itself.
                tree.Root.AddChild(modal);
                Check(NModalContainer.Instance == modal && modal.OpenModal == null, "isolated host not ready");
            }
            TestMode.IsOn = false;
            active = false;
            entry.ForceClick();
            Check(modal.OpenModal == null, "inactive rug accepted a click");
            active = true;
            MarketPanel Open()
            {
                entry.ForceClick();
                var panel = modal.OpenModal as MarketPanel ?? throw new InvalidOperationException("Market did not open");
                entry.ForceClick();
                Check(panel == modal.OpenModal && panel.IsVisibleInTree(), "duplicate or invisible modal");
                return panel;
            }
            async Task Settle()
            {
                // Let the containers assign widths, then let wrapped labels report heights.
                await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
                await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
            }
            var poor = Open();
            poor.Size = host.Size;
            await Settle();
            var buys = poor.FindChildren("Buy", owned: false).OfType<NButton>().ToArray();
            var labels = poor.FindChildren("*", "Label", owned: false).OfType<Label>().Select(l => l.Text).ToList();
            var offers = MarketRumors.Offers(player);
            Check(offers.Count == buys.Length && offers.All(o => labels.Contains(o.Title) && labels.Contains(o.Description)
                && labels.Any(s => s.Contains(o.Cost.ToString()))) && labels.All(s => !s.Contains("GZR_KZB_MARKET_")),
                "missing offer, description, price or translation");
            Check(buys.Length > 0 && buys.All(b => !b.IsEnabled) && poor.DefaultFocusedControl.Name == "Back",
                "empty wallet did not leave an accessible exit");
            ScrollContainer CheckLayout(MarketPanel dialog, Vector2 area)
            {
                var sheet = dialog.GetNode<Control>("Sheet");
                Check(dialog.Size.IsEqualApprox(area) && sheet.Scale.IsEqualApprox(Vector2.One) &&
                    sheet.Size.X >= Mathf.Min(1000f, area.X * 0.9f) && new Rect2(Vector2.Zero, area).Encloses(sheet.GetRect()),
                    $"sheet at {area}: host={dialog.Size}, rect={sheet.GetRect()}, scale={sheet.Scale}");
                var scroll = sheet.FindChildren("Messages", owned: false).OfType<ScrollContainer>().Single();
                var back = sheet.FindChildren("Back", owned: false).OfType<NButton>().Single();
                Check(scroll.Size.Y >= 150 && !scroll.GetHScrollBar().Visible &&
                    sheet.GetGlobalRect().Encloses(back.GetGlobalRect()) && back.GlobalPosition.Y >= scroll.GetGlobalRect().End.Y,
                    $"clipped list or exit at {area}: list={scroll.GetGlobalRect()}, back={back.GetGlobalRect()}");
                var descriptions = scroll.FindChildren("*", "Label", owned: false).OfType<Label>()
                    .Where(l => offers.Any(o => o.Description == l.Text)).ToArray();
                Check(descriptions.Length == 3, "expected all three descriptions in the scrolling list");
                foreach (var label in descriptions)
                {
                    var fontSize = label.GetThemeFontSize("font_size") * label.GetGlobalTransform().Scale.Y;
                    var lines = label.GetLineCount();
                    Check(fontSize >= 22 && label.Size.X >= sheet.Size.X * 0.5f && lines is >= 1 and <= 5 &&
                        label.GetVisibleLineCount() == lines && label.Size.Y <= 240,
                        $"unreadable at {area}: font={fontSize}, size={label.Size}, lines={label.GetVisibleLineCount()}/{lines}");
                }
                GD.Print($"[CombatCheck] Market layout: host={area}, sheet={sheet.Size}, list={scroll.Size}, " +
                    $"text={descriptions[0].Size}, lines={descriptions.Max(l => l.GetLineCount())}, scroll={scroll.GetVScrollBar().Visible}");
                return scroll;
            }
            CheckLayout(poor, host.Size);
            var cancel = NHotkeyManager.Instance?.GetFiringReleasedBinding(MegaInput.cancel);
            Check(cancel != null, "missing native back action");
            cancel!();
            Check(modal.OpenModal == null && player.Gold == 0, "back action changed gold or blocked the shop");

            player.Gold = 150;
            var panel = Open();
            var first = (NButton)panel.DefaultFocusedControl;
            Check(first.IsEnabled && first.Name == "Buy" && first.GetParent().GetParent().Name == "Offer" + MarketRumors.GuLead,
                "first offer unavailable after reopening");
            var last = panel.FindChildren("Buy", owned: false).OfType<NButton>().Last();
            var backButton = first.GetNode<NButton>(first.FocusNeighborTop);
            Check(backButton.Name == "Back" && last.GetNode<NButton>(last.FocusNeighborBottom) == backButton,
                "exit is not reachable from the offer list");
            foreach (var area in new[] { new Vector2(960, 540), new Vector2(800, 450) })
            {
                panel.Size = area;
                await Settle();
                var scroll = CheckLayout(panel, area);
                Check(scroll.GetVScrollBar().Visible, $"no overflow scrollbar at {area}");
                var fixedExit = backButton.GlobalPosition;
                last.GrabFocus();
                await Settle();
                var bottom = scroll.ScrollVertical;
                Check(bottom > 0 && scroll.GetGlobalRect().Grow(1).Encloses(last.GetGlobalRect()),
                    $"last offer out of view at {area}: offset={bottom}");
                first.GrabFocus();
                await Settle();
                Check(scroll.ScrollVertical < bottom && scroll.GetGlobalRect().Grow(1).Encloses(first.GetGlobalRect()) &&
                    backButton.GlobalPosition.IsEqualApprox(fixedExit), $"focus did not scroll back or exit moved at {area}");
            }
            panel.Size = host.Size;
            await Settle();
            CheckLayout(panel, host.Size);
            var picker = new CancelPicker();
            using (RunManager.Instance.CardSelectorStack.PushSelector(player, picker))
            {
                try
                {
                    first.ForceClick();
                    Check(picker.Calls == 1 && modal.OpenModal == null && !entry.IsEnabled && !stock.TryBeginPurchase(),
                        "picker covered or inventory unlocked");
                    entry.ForceClick();
                    Check(modal.OpenModal == null, "reentrant purchase");
                }
                finally { picker.Choice.TrySetResult([]); }
                for (var i = 0; i < 12 && !entry.IsEnabled; i++) await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
            }
            Check(player.Gold == 150 && entry.IsEnabled && stock.TryBeginPurchase(), "picker cancel charged or retained lock");
            stock.EndPurchase();
            var again = Open();
            again.FindChildren("Back", owned: false).OfType<NButton>().Single().ForceClick();
            Check(modal.OpenModal == null && entry.IsEnabled, "back button did not restore shopping");
            var point = new Control { Size = new Vector2(80, 80) };
            host.AddChild(point);
            MarketPanel.SetMark(point, true);
            MarketPanel.SetMark(point, true);
            var ring = point.GetChildren().OfType<Panel>().Single();
            Check(ring.Visible && ring.MouseFilter == Control.MouseFilterEnum.Ignore, "map mark steals clicks");
            MarketPanel.SetMark(point, false);
            Check(!ring.Visible && point.Modulate == Colors.White, "stale mark or changed map color");
            Open();
            tree.Root.RemoveChild(host);
            Check(modal.OpenModal == null, "left a modal on room exit");
            GD.Print($"[CombatCheck] Market panel: {buys.Length} offers, wallet, modal, hotkey, picker cancel, lock, map ring, room exit");
        }
        finally
        {
            try { host.Free(); }
            finally
            {
                TestMode.IsOn = previous;
                if (modal != native)
                {
                    setHost.Invoke(null, [native]);
                    modal.Free();
                }
                player.Gold = gold;
                Check(NModalContainer.Instance == native && native.OpenModal == startup, "startup modal not preserved");
            }
        }
    }
}
#endif
