using Godot;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Modding;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Screens.ScreenContext;
using STS2RitsuLib;
using STS2RitsuLib.Settings;

namespace GZR_KZB;

// The game loads each component via its own manifest, after both this entry
// and its character. Opt out of our unused component before the game resolves
// its base classes. Only an explicit player choice may change saved preferences.
[ModInitializer(nameof(Init))]
public static class Bootstrap
{
    private const string ModId = "GZR_KZB";
    private static bool _noticeQueued;

    public static void Init()
    {
#if GZR_PICKER_CHECK
        _ = ParentPickerCheck.Run();
#endif
        var candidates = ModManager.Mods.Where(m =>
            (m.manifest?.id is "GuZhenRen" or "MyGuZhenRen") &&
            (m.state is ModLoadState.None or ModLoadState.Loaded)).ToArray();
        var selected = candidates.Length == 1 ? candidates[0].manifest!.id : null;
        var directory = Path.Combine(Path.GetDirectoryName(typeof(Bootstrap).Assembly.Location)!, "compat");
        var enabled = false;
        foreach (var mod in ModManager.Mods)
        {
            if (mod.state != ModLoadState.None ||
                mod.manifest?.id is not ("GZR_KZB.GuZhenRen" or "GZR_KZB.MyGuZhenRen") ||
                !Path.TrimEndingDirectorySeparator(Path.GetFullPath(mod.path)).Equals(directory, StringComparison.OrdinalIgnoreCase))
                continue;
            if (mod.manifest.id == $"{ModId}.{selected}") enabled = true;
            else mod.state = ModLoadState.Disabled;
        }
        if (selected == null)
        {
            Log.Warn($"[{ModId}] 未加载扩展：请只启用一个蛊真人本体。Enable exactly one of GuZhenRen or MyGuZhenRen.");
            if (candidates.Select(m => m.manifest!.id).Distinct().Count() == 2)
            {
                ActiveScreenContext.Instance.Updated += QueueConflictNotice;
                // No adapter runs in this case. Keep the picker accessible after dismissal.
                RitsuLibFramework.RegisterModSettings(ModId, page =>
                {
                    var title = ModSettingsText.Dynamic(() => ParentPicker.Zh ? "蛊真人扩展包" : "Reverend Insanity Expansion");
                    page.WithTitle(title).WithModDisplayName(title).WithVisibleOnHostSurfaces(ModSettingsHostSurface.MainMenu);
                    ParentPicker.AddSettings(page);
                });
            }
        }
        else if (!enabled)
            Log.Warn($"[{ModId}] 请检查扩展包的 {selected} 适配组件已安装且已勾选。Missing or disabled component: {ModId}.{selected}");
    }

    // The menu updates its screen context before adding startup dialogs. Clear() also
    // updates it before hiding the backstop. Let both operations finish first.
    private static void QueueConflictNotice()
    {
        if (_noticeQueued) return;
        _noticeQueued = true;
        Callable.From(ShowConflictNotice).CallDeferred();
    }

    private static void ShowConflictNotice()
    {
        _noticeQueued = false;
        if (NGame.Instance?.MainMenu is not { } menu || !menu.IsNodeReady() ||
            NModalContainer.Instance is not { OpenModal: null } modals ||
            !ActiveScreenContext.Instance.IsCurrent(menu)) return;

        // Add() and closing the popup both raise Updated. Only warn once per launch.
        ActiveScreenContext.Instance.Updated -= QueueConflictNotice;
        var language = LocManager.Instance.Language;
        var chinese = ParentPicker.Zh;
        var popup = NErrorPopup.Create(
            chinese ? "请选择蛊真人本体" : "Choose a character mod",
            chinese
                ? "两个本体同时开启，扩展暂未生效。\n选择后只启用该版，重启生效。\n继续旧局请选开局时的版本。"
                : "Both mods are on. Choose one to enable the expansion after restart. For an existing run, pick the version you started with.",
            showReportBugButton: false);
        if (popup == null) return;
        modals.Add(popup);
        if (modals.OpenModal == popup && popup.IsInsideTree())
        {
            AddChoices(popup, modals);
            Log.Info($"[{ModId}] Parent conflict popup shown ({language}).");
        }
    }

    private static void AddChoices(NErrorPopup popup, NModalContainer modals)
    {
        var panel = popup.GetNode<NVerticalPopup>("VerticalPopup");
        var body = panel.GetNode<Control>("Description");
        panel.YesButton.SetText(ParentPicker.Zh ? "暂不选择" : "Not now");
        panel.YesButton.IsYes = false; // Back dismisses without saving.

        // Reserve the lower part of the native description rectangle, at any UI scale.
        var options = new VBoxContainer { Name = "ParentChoices" };
        panel.AddChild(options);
        options.AnchorLeft = body.AnchorLeft;
        options.AnchorRight = body.AnchorRight;
        options.AnchorTop = options.AnchorBottom = body.AnchorBottom;
        options.OffsetLeft = body.OffsetLeft;
        options.OffsetRight = body.OffsetRight;
        options.OffsetBottom = body.OffsetBottom - 10;
        options.OffsetTop = body.OffsetBottom - 134;
        body.OffsetBottom -= 144;
        options.AddThemeConstantOverride("separation", 8);
        foreach (var id in new[] { ParentPicker.Original, ParentPicker.Kai })
        {
            var button = new ModSettingsTextButton(ParentPicker.Label(id), ModSettingsButtonTone.Normal, () =>
            {
                if (modals.OpenModal != popup) return;
                modals.ClearIfOpen(popup);
                Callable.From(() => ParentPicker.Choose(id)).CallDeferred();
            }) { Name = id, CustomMinimumSize = new Vector2(0, 56), SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            options.AddChild(button);
        }
        var first = options.GetChild<Control>(0);
        var second = options.GetChild<Control>(1);
        first.FocusNeighborTop = first.FocusNeighborBottom = first.GetPathTo(second);
        second.FocusNeighborTop = second.FocusNeighborBottom = second.GetPathTo(first);
        void FocusChoices() { if (modals.OpenModal == popup) first.GrabFocus(); }
        if (NControllerManager.Instance is { } controller)
        {
            controller.ControllerDetected += FocusChoices;
            popup.TreeExiting += () => controller.ControllerDetected -= FocusChoices;
            if (controller.IsUsingDirectionalNavigation) Callable.From(FocusChoices).CallDeferred();
        }
    }
}
