using Godot;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Modding;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Screens.ScreenContext;

namespace GZR_KZB;

// The game loads each component via its own manifest, after both this entry
// and its character. Opt out of our unused component before the game resolves
// its base classes. Never load code ourselves or edit the player's mod settings.
[ModInitializer(nameof(Init))]
public static class Bootstrap
{
    private const string ModId = "GZR_KZB";
    private static bool _noticeQueued;

    public static void Init()
    {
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
                ActiveScreenContext.Instance.Updated += QueueConflictNotice;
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
        var chinese = language is "zhs" or "zht";
        var popup = NErrorPopup.Create(
            chinese ? "蛊真人扩展包未生效" : "Gu Zhen Ren Expansion inactive",
            chinese
                ? "你同时启用了原版「蛊真人」和 Kai 版「蛊真人 (MyGuZhenRen)」。\n\n请在模组列表中只启用一个本体，两个「适配（自动）」都保持勾选，然后重启游戏。无需退订。"
                : "Both GuZhenRen and MyGuZhenRen (Kai) are enabled.\n\nIn the Mods list, disable one of them. Keep both auto adapters enabled, then restart the game. No need to unsubscribe.",
            showReportBugButton: false);
        if (popup == null) return;
        modals.Add(popup);
        if (modals.OpenModal == popup && popup.IsInsideTree())
            Log.Info($"[{ModId}] Parent conflict popup shown ({language}).");
    }
}
