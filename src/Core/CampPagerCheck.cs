#if COMBAT_CHECK
using Godot;
using GZR_KZB.Recipes;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.RestSite;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.RestSite;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.TestSupport;

namespace GZR_KZB.Core;

internal static class CampPagerCheck
{
    private static void Check(bool ok, string detail)
    {
        if (!ok) throw new InvalidOperationException("Camp pager: " + detail);
    }

    // SetUpTest has no NRun. Mount the shipped ChoicesScreen subtree, not the
    // surrounding room's multiplayer, map, fire animation and save machinery.
    internal static async Task Run(Player player)
    {
        Check(Harmony.GetPatchInfo(AccessTools.DeclaredMethod(typeof(NRestSiteRoom), nameof(NRestSiteRoom._Ready)))?
            .Postfixes.Any(p => p.PatchMethod.DeclaringType == typeof(CampPager)) == true, "room hook missing");
        var original = TestMode.IsOn;
        var tree = (SceneTree)Engine.GetMainLoop();
        var host = new Control { Size = new Vector2(1920, 1080) };
        var source = GD.Load<PackedScene>("res://scenes/rooms/rest_site_room.tscn").Instantiate<NRestSiteRoom>();
        var screen = source.GetNode<Control>("%ChoicesScreen");
        var row = source.GetNode<HBoxContainer>("%ChoicesContainer");
        source.RemoveChild(screen);
        source.Free();
        host.AddChild(screen);
        var packed = GD.Load<PackedScene>("res://scenes/rest_site/rest_site_button.tscn");
        var active = true;
        Control? remembered = null;
        async Task Settle()
        {
            await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
            await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
        }
        NRestSiteButton[] Rebuild(IEnumerable<RestSiteOption> options)
        {
            foreach (var child in row.GetChildren()) { row.RemoveChild(child); child.QueueFree(); }
            return options.Select(o =>
            {
                var b = packed.Instantiate<NRestSiteButton>();
                b.Option = o;
                row.AddChild(b);
                return b;
            }).ToArray();
        }
        try
        {
            TestMode.IsOn = false;
            tree.Root.AddChild(host);
            CampPager.Attach(screen, row, () => active, b => remembered = b);
            var pager = screen.GetNode<CampPager>(CampPager.NodeName);
            foreach (var count in new[] { 5, 6, 9, 12 })
            {
                var options = Enumerable.Range(0, count).Select(i => i == count - 1
                    ? (RestSiteOption)new SmithRestSiteOption(player) : new HealRestSiteOption(player)).ToList();
                var buttons = Rebuild(options);
                await Settle();
                var pages = (count + 4) / 5;
                Check(pager.Visible == (pages > 1) && buttons.Count(b => b.Visible) == 5, $"{count} initial page");
                if (pages == 1) continue;
                var prev = pager.GetNode<NGoldArrowButton>("Previous");
                var next = pager.GetNode<NGoldArrowButton>("Next");
                var number = pager.GetNode<Label>("Number");
                active = false;
                next.ForceClick();
                Check(buttons[0].Visible, "inactive room changed pages");
                active = true;
                for (var page = 0; page < pages; ++page)
                {
                    var visible = buttons.Where(b => b.Visible).ToArray();
                    Check(visible.SequenceEqual(buttons.Skip(page * 5).Take(5)) && number.Text == $"{page + 1} / {pages}",
                        $"{count} options, wrong page {page + 1}");
                    Check(row.GetChildren().SequenceEqual(buttons) && visible.All(b => host.GetGlobalRect().Encloses(b.GetGlobalRect())) &&
                        host.GetGlobalRect().Encloses(prev.GetGlobalRect()) && host.GetGlobalRect().Encloses(next.GetGlobalRect()) &&
                        prev.GetGlobalRect().End.X <= visible[0].GlobalPosition.X && next.GlobalPosition.X >= visible[^1].GetGlobalRect().End.X,
                        $"{count} options moved or out of view at page {page + 1}: {row.GetGlobalRect()}");
                    Check(visible[0].GetNode(visible[0].FocusNeighborLeft) == prev &&
                        visible[^1].GetNode(visible[^1].FocusNeighborRight) == next, "arrows not reachable");
                    if (page + 1 == pages) break;
                    next.GrabFocus();
                    next.ForceClick();
                    await Settle();
                    Check(buttons[5 * (page + 1)].HasFocus(), "focus left on a hidden page");
                }
                // The game uses Options.IndexOf(button.Option), not the on-screen column.
                Check(buttons[^1].Visible && options.IndexOf(buttons[^1].Option) == count - 1, "last option remapped");
                buttons[^1].GrabFocus();
                buttons = Rebuild(options);
                await Settle();
                Check(remembered == buttons[^1] && buttons[^1].Visible, "lost focus target on cancellation/rebuild");
                prev.ForceClick();
                await Settle();
                Check(buttons[(pages - 1) * 5 - 1].Visible, "previous arrow failed");
                if (count == 12)
                {
                    host.Size = new Vector2(1280, 720);
                    await Settle();
                    Check(buttons.Count(b => b.Visible) == 3 && buttons.Where(b => b.Visible)
                        .All(b => host.GetGlobalRect().Encloses(b.GetGlobalRect())), "narrow viewport did not reflow");
                    host.Size = new Vector2(1920, 1080);
                }
                // Model Kai's final post-action prune, leaving only the last two buttons.
                foreach (var b in buttons[..^2]) { row.RemoveChild(b); b.QueueFree(); }
                await Settle();
                Check(!pager.Visible && buttons[^1].Visible && buttons[^2].Visible &&
                    remembered is NRestSiteButton target && target.IsVisibleInTree(), "stale page after prune");
            }
            GD.Print("[CombatCheck] Camp pager: 5/6/9/12, original indices, focus, resize and pruning passed");
        }
        finally { host.QueueFree(); TestMode.IsOn = original; }
    }
}
#endif
