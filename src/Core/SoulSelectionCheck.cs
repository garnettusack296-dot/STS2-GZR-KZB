#if COMBAT_CHECK
using Godot;
using GZR_KZB.Recipes;
using GZR_KZB.Relics;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.Core.Nodes.Screens.CardSelection;
using MegaCrit.Sts2.Core.Nodes.Screens.Overlays;
using MegaCrit.Sts2.Core.TestSupport;

namespace GZR_KZB.Core;

// The mock battle has no NRun. Supply an overlay host, not a card selector:
// the real grid must initialize during combat and complete via its own signals.
internal static class SoulSelectionCheck
{
    private static NOverlayStack _host = null!;
    private static NSimpleCardSelectScreen? _screen;

    private static bool Host(ref NOverlayStack __result) { __result = _host; return false; }

    private static bool Attach(IOverlayScreen screen)
    {
        _screen = (NSimpleCardSelectScreen)screen;
        TestMode.IsOn = false;
        ((SceneTree)Engine.GetMainLoop()).Root.AddChild(_screen);
        screen.AfterOverlayOpened();
        screen.AfterOverlayShown();
        return false;
    }

    private static bool Detach(IOverlayScreen screen)
    {
        TestMode.IsOn = true;
        screen.AfterOverlayClosed();
        _screen = null;
        return false;
    }

    internal static async Task Run(Player player, CombatState combat)
    {
        var ledger = await RelicCmd.Obtain<SoulLedger>(player);
        ledger.Sessions = 6;
        player.SyncWithSerializedPlayer(player.ToSerializable());
        ledger = player.GetRelic<SoulLedger>()!;
        if (ledger.Sessions != 6 || ledger.Inherited) throw new InvalidOperationException("Expected pre-inheritance save");
        var patch = new Harmony("GZR_KZB.Test.SoulUI");
        _host = new NOverlayStack();
        try
        {
            var stack = typeof(NOverlayStack);
            patch.Patch(AccessTools.PropertyGetter(stack, "Instance"), prefix: new HarmonyMethod(typeof(SoulSelectionCheck), nameof(Host)));
            patch.Patch(AccessTools.Method(stack, "Push"), prefix: new HarmonyMethod(typeof(SoulSelectionCheck), nameof(Attach)));
            patch.Patch(AccessTools.Method(stack, "Remove"), prefix: new HarmonyMethod(typeof(SoulSelectionCheck), nameof(Detach)));
            foreach (var (level, count) in new[] { (6, 7), (10, 3), (15, 2) })
            foreach (var defer in new[] { true, false })
            {
                ledger.Sessions = level;
                var task = ledger.AfterPlayerTurnStartLate(new BlockingPlayerChoiceContext(), player);
                for (var i = 0; i < 40 && !task.IsCompleted && (_screen == null ||
                         !_screen.GetNode<NCardGrid>("%CardGrid").CurrentlyDisplayedCardHolders.Any()); i++) await Task.Delay(25);
                if (task.IsFaulted) await task;
                var screen = _screen ?? throw new InvalidOperationException($"Soul {level}: no grid opened");
                var label = screen.GetNode<RichTextLabel>("%BottomLabel").Text;
                var grid = screen.GetNode<NCardGrid>("%CardGrid");
                var holders = grid.CurrentlyDisplayedCardHolders.ToList();
                var confirm = screen.GetNode<NConfirmButton>("%Confirm");
                GD.Print($"[CombatCheck] Soul {level}: {holders.Count} cards, label={label}, defer={defer}");
                if (!label.Contains("下回合") || holders.Count != count || !confirm.IsVisibleInTree())
                    throw new InvalidOperationException($"Soul {level}: uninitialized grid/placeholder prompt");
                var cards = holders.Select(h => h.CardModel!).ToArray();
                if (cards.Any(c => c.Owner != player || !combat.ContainsCard(c) || c.Pile != null))
                    throw new InvalidOperationException("Preview not bound to the local combat");
                if (!defer) grid.EmitSignal(NCardGrid.SignalName.HolderPressed, holders[0]);
                if (!confirm.IsEnabled) throw new InvalidOperationException($"Soul {level}: confirm unavailable");
                TestMode.IsOn = true;
                confirm.EmitSignal(NClickableControl.SignalName.Released, confirm);
                await task.WaitAsync(TimeSpan.FromSeconds(2));
                if (_screen != null || cards.Any(c => combat.ContainsCard(c) || player.Deck.Cards.Contains(c)))
                    throw new InvalidOperationException($"Soul {level}: grid or previews leaked");
                if (defer)
                {
                    if ((level == 6 && (ledger.Inherited || player.GetRelic<YouHunZhenChuan>() != null)) ||
                        (level == 10 && ledger.Legacy != 0) || (level == 15 && ledger.SoulForm != 0))
                        throw new InvalidOperationException($"Soul {level}: defer consumed the choice");
                    continue;
                }
                if (!ledger.Inherited || player.Relics.OfType<ExtensionRecipeRelicBase>().Count() != 1 ||
                    (level >= 10 && ledger.Legacy == 0) || (level == 15 && ledger.SoulForm == 0))
                    throw new InvalidOperationException($"Soul {level}: confirm did not resolve the choice");
            }
        }
        finally
        {
            TestMode.IsOn = true;
            patch.UnpatchAll(patch.Id);
            _host.Free();
        }
    }
}
#endif
