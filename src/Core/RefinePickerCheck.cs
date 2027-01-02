#if COMBAT_CHECK
using Godot;
using GZR_KZB.Cards;
using GZR_KZB.Recipes;
using HarmonyLib;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.Core.Nodes.Screens.CardSelection;
using MegaCrit.Sts2.Core.Nodes.Screens.Overlays;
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
        Rect2 nativeBack;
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
            await Task.Delay(500); // Let the native slide-in finish before measuring its hit area.
            nativeBack = close.GetGlobalRect();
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
        await CheckGrids(player, cards.First(c => c is Gu.YueGuangGu), nativeBack);
        await CampPagerCheck.Run(player);
    }

    // No NRun in this test. Supply the missing overlay stack, not a selector:
    // use the real scene, its native button signals and CardsSelected task.
    private static NOverlayStack _host = null!;
    private static bool Host(ref NOverlayStack __result) { __result = _host; return false; }
    private static bool Close(IOverlayScreen screen, List<IOverlayScreen> ____overlays)
    {
        ____overlays.Remove(screen);
        screen.AfterOverlayHidden();
        screen.AfterOverlayClosed();
        return false;
    }

    private static async Task CheckGrids(Player player, CardModel core, Rect2 nativeBack)
    {
        var original = TestMode.IsOn;
        var patch = new Harmony(Entry.ModId + ".Test.CampPicker");
        var stack = typeof(NOverlayStack);
        _host = new NOverlayStack();
        var trial = player.RunState.CreateCard(ModelDb.Card<FurnaceTrial>(), player);
        var disabled = player.RunState.CreateCard(ModelDb.Card<FurnaceTrial>(), player);
        var parent = ParentMod.Id == "GuZhenRen" ? "GU_ZHEN_REN" : "MY_GU_ZHEN_REN";
        try
        {
            var screens = (List<IOverlayScreen>)AccessTools.Field(stack, "_overlays").GetValue(_host)!;
            patch.Patch(AccessTools.PropertyGetter(stack, "Instance"), prefix: new HarmonyMethod(typeof(RefinePickerCheck), nameof(Host)));
            patch.Patch(AccessTools.Method(stack, "Remove"), prefix: new HarmonyMethod(typeof(RefinePickerCheck), nameof(Close)));
            TestMode.IsOn = false;
            foreach (var prefs in new[] {
                CampSelection.Prefs(CardSelectorPrefs.UpgradeSelectionPrompt),
                new CardSelectorPrefs(new LocString("card_selection", "GZR_KZB_FURNACE_PATH"), 1)
                    { Cancelable = false, RequireManualConfirmation = true } })
            {
                var other = NSimpleCardSelectScreen.Create([trial], prefs);
                ((SceneTree)Engine.GetMainLoop()).Root.AddChild(other);
                if (other.HasNode(CampSelection.ButtonName)) throw new InvalidOperationException("Camp Back on unrelated or forced choice");
                other.AfterOverlayClosed();
            }
            foreach (var key in new[] { "GZR_KZB_REFINE_RESULT", "GZR_KZB_FURNACE_PATH", "GZR_KZB_FURNACE_TARGET",
                         "GZR_KZB_FURNACE_CONFIRM", "GZR_KZB_ASSEMBLE_CHOOSE_RECIPE", parent + "_ASSEMBLE_CHOOSE_RECIPE",
                         "GZR_KZB_FORGE_TARGET" })
            {
                var prompt = new LocString("card_selection", key);
                if (key == "GZR_KZB_FORGE_TARGET") prompt.Add("Left", 1);
                prompt.Add("Source", core.Title);
                prompt.Add("Target", core.Title);
                prompt.Add("Hit", 60); prompt.Add("Miss", 25); prompt.Add("Fail", 15);
                bool forge = key == "GZR_KZB_FORGE_TARGET";
                if (forge)
                {
                    GridExclusions.Register(trial, true);
                    GridExclusions.Register(disabled, false);
                }
                var screen = NSimpleCardSelectScreen.Create(forge ? [trial, disabled] : [trial], CampSelection.Prefs(prompt));
                screens.Add(screen);
                ((SceneTree)Engine.GetMainLoop()).Root.AddChild(screen);
                screen.AfterOverlayOpened();
                screen.AfterOverlayShown();
                var result = screen.CardsSelected();
                var back = screen.GetNodeOrNull<NBackButton>(CampSelection.ButtonName);
                var confirm = screen.GetNode<NConfirmButton>("%Confirm");
                if (back == null || !back.IsVisibleInTree() || !back.IsEnabled || confirm.IsEnabled)
                    throw new InvalidOperationException($"Camp grid {key}: missing Back or empty Confirm enabled");
                if (forge)
                {
                    var grid = screen.GetNode<NCardGrid>("%CardGrid");
                    for (var i = 0; i < 40 && grid.CurrentlyDisplayedCardHolders.Count() < 2; i++) await Task.Delay(25);
                    var ordinary = grid.CurrentlyDisplayedCardHolders.Single(h => ReferenceEquals(h.CardModel, trial));
                    var grey = grid.CurrentlyDisplayedCardHolders.Single(h => ReferenceEquals(h.CardModel, disabled));
                    if (ordinary.Modulate.R <= 0 || grey.Modulate.R >= ordinary.Modulate.R * 0.5f)
                        throw new InvalidOperationException($"Forge grid: same-name previews not distinguished: {ordinary.Modulate}, {grey.Modulate}");
                }
                screen.AfterOverlayHidden();
                back.EmitSignal(NClickableControl.SignalName.Released, back);
                if (back.IsEnabled || result.IsCompleted) throw new InvalidOperationException($"Camp grid {key}: hidden Back active");
                screen.AfterOverlayShown();
                if (key == "GZR_KZB_FURNACE_CONFIRM")
                {
                    await Task.Delay(500);
                    var hitArea = back.GetGlobalRect();
                    GD.Print($"[CombatCheck] Back hit area: deck={nativeBack}, furnace={hitArea}");
                    if (!hitArea.IsEqualApprox(nativeBack) || !hitArea.HasArea() || back.MouseFilter == Control.MouseFilterEnum.Ignore)
                        throw new InvalidOperationException($"Camp grid: Back hit area {hitArea} differs from deck {nativeBack}");
                    var grid = screen.GetNode<NCardGrid>("%CardGrid");
                    for (var i = 0; i < 40 && !grid.CurrentlyDisplayedCardHolders.Any(); i++) await Task.Delay(25);
                    grid.EmitSignal(NCardGrid.SignalName.HolderPressed, grid.CurrentlyDisplayedCardHolders.Single());
                    if (!confirm.IsEnabled) throw new InvalidOperationException("Camp grid: trial not selected");
                }
                back.EmitSignal(NClickableControl.SignalName.Released, back);
                if ((await result.WaitAsync(TimeSpan.FromSeconds(2))).Any() || _host.ScreenCount != 0)
                    throw new InvalidOperationException($"Camp grid {key}: Back submitted a selection or left screen open");
            }
            GD.Print("[CombatCheck] Camp Back: six native grids plus Forge target, hidden controls, highlighted trial and empty result passed");
        }
        finally
        {
            TestMode.IsOn = original;
            patch.UnpatchAll(patch.Id);
            if (_host.Peek() is Node node) node.QueueFree();
            _host.Free();
            GridExclusions.Release(trial);
            GridExclusions.Release(disabled);
            player.RunState.RemoveCard(disabled);
            player.RunState.RemoveCard(trial);
        }
    }
}
#endif
