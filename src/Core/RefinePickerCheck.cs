#if COMBAT_CHECK
using Godot;
using GZR_KZB.Cards;
using GZR_KZB.Recipes;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.Core.Nodes.Screens.CardSelection;
using MegaCrit.Sts2.Core.TestSupport;

namespace GZR_KZB.Core;

internal static class RefinePickerCheck
{
    // TestCardSelector bypasses the real preview/back buttons entirely. Exercise
    // them in the shipped Godot scene, without opening a window or writing a save.
    internal static async Task Run(Player player)
    {
        var cards = player.Deck.Cards.Where(c => PromotionSystem.Options(player, c).Any()).ToArray();
        var prefs = PromotionSystem.SourcePrefs;
        if (prefs.MinSelect != 1 || prefs.MaxSelect != 1 || !prefs.Cancelable || !prefs.RequireManualConfirmation)
            throw new InvalidOperationException("Refine picker: the deck grid must require one core and allow closing");
        var original = TestMode.IsOn;
        NDeckCardSelectScreen? screen = null;
        try
        {
            TestMode.IsOn = false;
            screen = NDeckCardSelectScreen.Create(cards, prefs);
            ((SceneTree)Engine.GetMainLoop()).Root.AddChild(screen);
            screen.AfterOverlayOpened();
            screen.AfterOverlayShown();
            var grid = screen.GetNode<NCardGrid>("%CardGrid");
            for (var i = 0; i < 40 && !grid.CurrentlyDisplayedCardHolders.Any(); i++) await Task.Delay(25);
            var button = screen.GetNode<NConfirmButton>("%Confirm");
            var preview = screen.GetNode<Control>("%PreviewContainer");
            var close = screen.GetNode<NBackButton>("%Close");
            var back = preview.GetNode<NBackButton>("%PreviewCancel");
            if (button.IsEnabled || !close.IsEnabled || !screen.GetNode<RichTextLabel>("%BottomLabel").Text.Contains("主材"))
                throw new InvalidOperationException("Refine picker: unsafe empty preview or missing exit");
            var holder = grid.CurrentlyDisplayedCardHolders.First(h => h.CardModel is Gu.YueGuangGu);
            grid.EmitSignal(NCardGrid.SignalName.HolderPressed, holder);
            if (!preview.Visible || !back.IsEnabled || close.IsEnabled || !preview.GetNode<NConfirmButton>("%PreviewConfirm").IsEnabled)
                throw new InvalidOperationException("Refine picker: invalid selected-core controls");
            back.EmitSignal(NClickableControl.SignalName.Released, back);
            if (preview.Visible || button.IsEnabled || !close.IsEnabled || !cards.All(c => c.Pile == player.Deck))
                throw new InvalidOperationException("Refine picker: lost exit or spent material after backing out");
            GD.Print("[CombatCheck] Refine picker: empty preview disabled, Moonlight preview, back and safe exit passed");
        }
        finally
        {
            TestMode.IsOn = original;
            screen?.QueueFree();
        }
    }
}
#endif
