using Godot;
using GZR_KZB.Core;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Screens.CardSelection;
using MegaCrit.Sts2.Core.Nodes.Screens.Overlays;
using STS2RitsuLib;
using STS2RitsuLib.Patching.Core;
using STS2RitsuLib.Patching.Models;

namespace GZR_KZB.Recipes;

// Unlike NDeckCardSelectScreen, the simple grid has no Close button even when
// Cancelable is true. Only opt in these prompts, never a mandatory combat choice.
internal sealed class CampSelection : IPatchMethod
{
    internal const string ButtonName = "GzrCampBack";
    public static string PatchId => "gzr_kzb_camp_selection_back";
    public static string Description => "Restore Back on refinement and recipe grids";
    public static bool IsCritical => false;
    public static ModPatchTarget[] GetTargets() =>
        [PatchTarget.Method<NSimpleCardSelectScreen>(nameof(NSimpleCardSelectScreen._Ready))];

    internal static CardSelectorPrefs Prefs(LocString prompt) =>
        new(prompt, 1) { Cancelable = true, RequireManualConfirmation = true };

    public static void Postfix(NSimpleCardSelectScreen __instance, CardSelectorPrefs ____prefs,
        TaskCompletionSource<IEnumerable<CardModel>> ____completionSource)
    {
        GridExclusions.Attach(__instance);

        if (!____prefs.Cancelable || !____prefs.RequireManualConfirmation ||
            ____prefs.Prompt is not { LocTable: "card_selection", LocEntryKey:
                "GZR_KZB_REFINE_RESULT" or "GZR_KZB_FURNACE_PATH" or "GZR_KZB_FURNACE_TARGET" or
                "GZR_KZB_FORGE_TARGET" or
                "GZR_KZB_FURNACE_CONFIRM" or "GZR_KZB_ASSEMBLE_CHOOSE_RECIPE" or
                "GU_ZHEN_REN_ASSEMBLE_CHOOSE_RECIPE" or "MY_GU_ZHEN_REN_ASSEMBLE_CHOOSE_RECIPE" }) return;

        var screen = __instance;
        var back = GD.Load<PackedScene>("res://scenes/ui/back_button.tscn").Instantiate<NBackButton>();
        back.Name = ButtonName;
        screen.AddChild(back);
        void UpdateButton()
        {
            if (screen.IsVisibleInTree() && !____completionSource.Task.IsCompleted) back.Enable();
            else back.Disable();
        }
        screen.VisibilityChanged += UpdateButton;
        back.Released += _ =>
        {
            // Match the deck screen's Close, not Confirm: a highlighted card
            // must never be submitted, even on the final furnace page.
            var stack = NOverlayStack.Instance;
            if (!back.IsEnabled || !screen.IsVisibleInTree() || stack?.Peek() != screen) return;
            if (____completionSource.TrySetResult([])) stack.Remove(screen);
        };
        UpdateButton();
    }
}
