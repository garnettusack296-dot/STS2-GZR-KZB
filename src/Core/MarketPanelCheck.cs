#if COMBAT_CHECK
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Merchant;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.Core.Nodes.Relics;
using MegaCrit.Sts2.Core.Nodes.Screens.Map;
using MegaCrit.Sts2.Core.Nodes.Screens.Shops;
using MegaCrit.Sts2.Core.TestSupport;

namespace GZR_KZB.Core;

internal static class MarketPanelCheck
{
    internal static async Task Run(Player player)
    {
        static void Check(bool ok, string detail)
        {
            if (!ok) throw new InvalidOperationException("Market rug: " + detail);
        }
        foreach (var type in new[] { typeof(NMerchantInventory), typeof(NMapScreen) })
            Check(Harmony.GetPatchInfo(AccessTools.DeclaredMethod(type, "Open"))?.Postfixes
                .Any(p => p.PatchMethod.DeclaringType == typeof(MarketPanel)) == true, type.Name + " hook");
        Check(Harmony.GetPatchInfo(AccessTools.DeclaredMethod(typeof(NMerchantInventory), "Close"))?.Prefixes
            .Any(p => p.PatchMethod.DeclaringType == typeof(MarketPanel)) == true, "merchant back binding");
        Check(TestMode.IsOn && DisplayServer.GetName() == "headless" && NRun.Instance == null, "requires isolated test run");
        // Inspect the installed PackedScene, not a reconstruction of node names.
        // Do not enter the room: its _Ready needs a live NRun and runs a tutorial.
        var original = ResourceLoader.Load<PackedScene>(MegaCrit.Sts2.Core.Nodes.Rooms.NStandardMerchantRoom.AssetPaths.Single()).Instantiate();
        try
        {
            var rug = original.GetNode<NMerchantInventory>("%Inventory");
            foreach (var key in new[] { "%CharacterCards", "%ColorlessCards", "%Relics", "%Potions", "%MerchantCardRemoval", "%InputBlocker" })
                Check(rug.GetNodeOrNull<Control>(key) != null, "missing actual shelf " + key);
            var blocker = rug.GetNode<Control>("%InputBlocker");
            var firstCard = rug.GetNode<Control>("%CharacterCards").GetChild<NMerchantCard>(0);
            var removal = rug.GetNode<Control>("%MerchantCardRemoval");
            var slots = rug.GetNode<Control>("%SlotsContainer");
            rug.Size = new Vector2(1920, 1080);
            slots.Position = new Vector2(slots.Position.X, 80);
            GD.Print($"[MarketRug] Layout: slots={slots.Position}, removal={removal.GetGlobalRect()}, " +
                string.Join(';', removal.FindChildren("*", "Control", owned:false).OfType<Control>()
                    .Where(t => t.MouseFilter == Control.MouseFilterEnum.Stop).Select(t => t.Name + "=" + t.GetGlobalRect())));
            Check(!MarketPanel.Blocked(rug), "installed default blocked");
            GD.Print($"[MarketRug] Scene: size={rug.Size}, blocker={blocker.MouseFilter}, visible={blocker.Visible}, " +
                $"slots={rug.GetNode<Control>("%SlotsContainer").Size}, first card={firstCard.Position}, " +
                $"removal={rug.GetNode<Control>("%MerchantCardRemoval").Position}, " +
                string.Join(';', firstCard.FindChildren("*", "TextureRect", owned:false).OfType<TextureRect>().Select(t => t.Name + "=" + t.Texture?.ResourcePath)));
            blocker.MouseFilter = Control.MouseFilterEnum.Stop;
            Check(MarketPanel.Blocked(rug), "blocked merchant enabled");
            blocker.MouseFilter = Control.MouseFilterEnum.Ignore;
            Check(!MarketPanel.Blocked(rug), "ordinary merchant blocked");
        }
        finally { original.Free(); }
        var tree = (SceneTree)Engine.GetMainLoop();
        var native = NModalContainer.Instance ?? throw new InvalidOperationException("No native modal container");
        var startup = native.OpenModal;
        var modal = native;
        var setHost = AccessTools.PropertySetter(typeof(NModalContainer), nameof(NModalContainer.Instance));
        var host = new Control { Size = new Vector2(1600, 900) };
        var stock = new MerchantInventory(player);
        var gold = player.Gold;
        var balance = YellowMarket.Balance(player);
        var previous = TestMode.IsOn;
        try
        {
            Check(MarketRumors.Visible(player) && YellowMarket.Ready, "merchant not eligible");
            tree.Root.AddChild(host);
            var shelves = Enumerable.Range(0, 5).Select(i => new Control { Name = "Shelf" + i, Visible = i != 4 }).ToArray();
            foreach (var node in shelves) host.AddChild(node);
            var active = true;
            var face = MarketPanel.Attach(host, stock, () => active, shelves);
            NButton Button(string name) => face.GetNode<NButton>("Wares/" + name);
            if (startup != null)
            {
                Button("Portal").ForceClick();
                Check(native.OpenModal == startup && shelves[0].Visible, "replaced startup modal");
                modal = new NModalContainer { Size = host.Size };
                modal.AddChild(new ColorRect { Name = "Backstop", Size = host.Size });
                setHost.Invoke(null, [null]);
                tree.Root.AddChild(modal);
            }
            TestMode.IsOn = false;
            active = false;
            Button("Portal").ForceClick();
            Check(shelves[0].Visible, "inactive rug opened");
            active = true;
            Check(stock.TryBeginPurchase(), "could not take purchase lock");
            Button("Portal").ForceClick();
            Check(shelves[0].Visible, "opened while paying");
            stock.EndPurchase();
            var goods = YellowMarket.Stock(player);
            Check(goods.Count == 10, "not ten wares");
            Button("Portal").ForceClick();
            Check(shelves.All(s => !s.Visible) && modal.OpenModal == null && face.IsVisibleInTree(), "not on merchant rug");
            Check(face.FindChildren("*", owned: false).OfType<NCard>().Count() == goods.Count(g => g.Card != null) &&
                face.FindChildren("*", owned: false).OfType<NRelic>().Count() == goods.Count(g => g.Relic != null), "native wares missing");
            var card = face.FindChildren("*", owned: false).OfType<NCard>().First();
            GD.Print($"[MarketRug] Card: root={card.Size}, pivot={card.PivotOffset}, pos={card.Position}, body={card.Body.Position} size={card.Body.Size}");
            foreach (var size in new Vector2[] { new(1600,900), new(960,540), new(800,600), new(1920,1080) })
            {
                host.Size = size;
                await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
                var cells = face.FindChildren("*", owned: false).OfType<NButton>().ToList();
                Check(cells.Count == 13 && cells.All(b => host.GetGlobalRect().Encloses(b.GetGlobalRect())), "hitbox bounds " + size);
                foreach (var b in cells)
                {
                    Check(cells.All(c => c == b || !c.GetGlobalRect().Intersects(b.GetGlobalRect())), "overlap " + b.Name);
                    foreach (var neighbor in new[] { b.FocusNeighborLeft, b.FocusNeighborRight, b.FocusNeighborTop, b.FocusNeighborBottom })
                        Check(cells.Contains(b.GetNode<NButton>(neighbor)), "stale directional link");
                }
            }
            Button("Scales").ForceClick();
            Button("Item0").ForceClick();
            Check(Button("Keep").IsEnabled && Button("Cash").IsEnabled, "no actionable quote");
            Button("Back").ForceClick();
            Check(Button("Item0").IsEnabled && YellowMarket.Sellable(player).Count > 0, "back sold the recipe");
            Button("Back").ForceClick();
            Button("Wallet").ForceClick();
            Check(Button("Store10").IsEnabled && !Button("Fetch10").IsEnabled, "wallet availability");
            Button("Store10").ForceClick();
            Check(player.Gold == gold - 10 && YellowMarket.Balance(player) == balance + 10, "wallet deposit");
            Button("Fetch0").ForceClick();
            Check(player.Gold == gold && YellowMarket.Balance(player) == balance, "wallet withdrawal");
            Button("Back").ForceClick();
            Button("Back").ForceClick();
            Check(shelves.Take(4).All(s => s.Visible) && !shelves[4].Visible && modal.OpenModal == null, "merchant state lost");
            Check(YellowMarket.Stock(player).SequenceEqual(goods) && stock.TryBeginPurchase(), "stale lock or reroll");
            stock.EndPurchase();
            var point = new Control { Size = new Vector2(80, 80) };
            host.AddChild(point);
            MarketPanel.SetMark(point, true);
            MarketPanel.SetMark(point, true);
            var ring = point.GetChildren().OfType<Panel>().Single();
            Check(ring.Visible && ring.MouseFilter == Control.MouseFilterEnum.Ignore, "map mark steals clicks");
            MarketPanel.SetMark(point, false);
            Check(!ring.Visible && point.Modulate == Colors.White, "stale mark or changed map color");
            Button("Portal").ForceClick();
            tree.Root.RemoveChild(host);
            Check(modal.OpenModal == null && shelves[0].Visible, "room exit did not clean up");
            GD.Print($"[MarketRug] Native cards={goods.Count(g => g.Card != null)}, relics={goods.Count(g => g.Relic != null)}, four sizes, controller links, cancel, deposit, return, room exit");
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
