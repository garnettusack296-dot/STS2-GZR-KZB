using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Modding;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Saves.Managers;
using STS2RitsuLib.Settings;

namespace GZR_KZB;

// Compiled into the entry and both adapters. Exactly one settings page owns the
// picker. The native list is the only preference, including after manual changes.
internal static class ParentPicker
{
    internal const string Original = "GuZhenRen", Kai = "MyGuZhenRen";
    internal static bool Zh => LocManager.Instance?.Language is "zhs" or "zht";
    internal static string Label(string id) => id == Original
        ? (Zh ? "原版 · GuZhenRen" : "Original · GuZhenRen")
        : (Zh ? "Kai 版 · MyGuZhenRen" : "Kai · MyGuZhenRen");

    private static bool Installed(string id) => ModManager.Mods.Any(m => m.manifest?.id == id &&
        m.state is ModLoadState.None or ModLoadState.Loaded or ModLoadState.Disabled);

    private static bool AtMenu => NGame.Instance?.MainMenu is { } menu && menu.IsInsideTree() && NRun.Instance == null;

    private static string? ExactlyOne(bool original, bool kai) => original == kai ? null : original ? Original : Kai;

    private static string? Current => ExactlyOne(Loaded(Original), Loaded(Kai));
    private static bool Loaded(string id) => ModManager.Mods.Any(m => m.manifest?.id == id && m.state == ModLoadState.Loaded);

    private static string? Next
    {
        get
        {
            var list = SaveManager.Instance.SettingsSave.ModSettings?.ModList;
            return ExactlyOne(list?.Any(m => m.Id == Original && m.IsEnabled) == true,
                              list?.Any(m => m.Id == Kai && m.IsEnabled) == true);
        }
    }

    private static string Status()
    {
        var current = Current is { } id ? Label(id) : (Zh ? "未生效" : "inactive");
        var next = Next is { } saved ? Label(saved) : (Zh ? "未选择" : "not set");
        return Zh ? $"当前：{current}　重启后：{next}" : $"Now: {current}  /  After restart: {next}";
    }

    internal static void AddSettings(ModSettingsPageBuilder page)
    {
        if (!Installed(Original) || !Installed(Kai)) return;
        page.AddSection("parent_picker", section =>
        {
            section.WithVisibleOnHostSurfaces(ModSettingsHostSurface.MainMenu)
                .WithTitle(ModSettingsText.Dynamic(() => Zh ? "蛊真人本体选择" : "Character mod"))
                .AddParagraph("parent_status", ModSettingsText.Dynamic(Status));
            foreach (var id in new[] { Original, Kai })
            {
                section.AddButton(id, ModSettingsText.Dynamic(() => Label(id)),
                    ModSettingsText.Dynamic(() => id == Next ? (Zh ? "已选择" : "Selected") : (Zh ? "切换到此版" : "Switch to this")),
                    host => Choose(id, host));
            }
            section.AddParagraph("parent_help", ModSettingsText.Dynamic(() => Zh
                ? "只更改两个本体的勾选，重启生效。继续旧局请选开局时的版本，联机请全队统一。"
                : "Only these two mods change. Restart to apply. Keep the same version for an existing run or multiplayer party."));
        });
    }

    internal static void Choose(string id, IModSettingsUiActionHost? host = null)
    {
        if (!AtMenu || id is not (Original or Kai)) return;
        var game = NGame.Instance!;
        var settings = SaveManager.Instance.SettingsSave.ModSettings;
        var rows = settings?.ModList.Where(m => m.Id is Original or Kai).ToArray() ?? [];
        if (settings?.PlayerAgreedToModLoading != true || !Installed(Original) || !Installed(Kai) ||
            !rows.Any(m => m.Id == Original) || !rows.Any(m => m.Id == Kai) ||
            !ModManager.Mods.Any(m => m.manifest?.id == "STS2-RitsuLib" && m.state == ModLoadState.Loaded && !settings.IsModDisabled(m)) ||
            !ModManager.Mods.Any(root => root.manifest?.id == "GZR_KZB" && root.state == ModLoadState.Loaded &&
                !settings.IsModDisabled(root) && ModManager.Mods.Any(m => m.manifest?.id == "GZR_KZB." + id &&
                    m.modSource == root.modSource && m.state is ModLoadState.Loaded or ModLoadState.Disabled && !settings.IsModDisabled(m))))
        {
            Notice(Zh ? "请检查两个本体是否安装，RitsuLib、扩展包及两个自动适配是否勾选。未更改设置。"
                      : "Check both installations, RitsuLib, the expansion and its auto adapters in Mods. No changes made.");
            return;
        }

        var previous = rows.Select(m => m.IsEnabled).ToArray();
        try
        {
            // SaveManager.SaveSettings swallows write errors. Use its own settings
            // writer so a failed save never offers a restart or leaves toggles changed.
            if (AccessTools.Field(typeof(SaveManager), "_settingsSaveManager")?.GetValue(SaveManager.Instance)
                is not SettingsSaveManager writer || writer.Settings.ModSettings != settings)
                throw new InvalidOperationException("Settings writer unavailable");
            foreach (var row in rows) row.IsEnabled = row.Id == id;
            writer.SaveSettings();
        }
        catch (Exception e)
        {
            for (int i = 0; i < rows.Length; ++i) rows[i].IsEnabled = previous[i];
            Log.Warn($"[GZR_KZB] Parent selection not saved: {e.GetType().Name}");
            Notice(Zh ? "保存失败，已恢复原勾选。请在模组列表手动切换。" : "Could not save. Previous choices restored. Please use Mods.");
            return;
        }

        Log.Info($"[GZR_KZB] Saved parent: {id}. Current: {Current ?? "inactive"}.");
        host?.RequestRefresh();
        if (Current == id)
        {
            Notice(Zh ? $"已保留{Label(id)}，无需重启。" : $"Keeping {Label(id)}. No restart needed.");
            return;
        }
#if GZR_LOCAL_RESTART
        if (CanRestart())
        {
            ModSettingsUiFactory.ShowStyledConfirm(game, Zh ? "本体选择已保存" : "Character mod saved",
                Zh ? $"重启后启用{Label(id)}。\n继续旧局请使用开局时的版本。" : $"After restart: {Label(id)}. Keep the same mod for an existing run.",
                Zh ? "稍后" : "Later", Zh ? "立即重启" : "Restart now", false,
                () => Callable.From(() => Restart(id)).CallDeferred());
            return;
        }
#endif
        Notice(Zh ? $"已保存。请退出并重新启动游戏，启用{Label(id)}。" : $"Saved. Quit and restart the game to enable {Label(id)}.");
    }

    private static void Notice(string text) => ModSettingsUiFactory.ShowStyledNotice(NGame.Instance!,
        Zh ? "蛊真人扩展包" : "Reverend Insanity Expansion", text, Zh ? "知道了" : "OK");

#if GZR_LOCAL_RESTART
    // Developer desktop build only. No external launcher or process management.
    private static bool CanRestart() => AtMenu && OS.HasFeature("windows") && !OS.HasFeature("editor") &&
        !OS.IsRestartOnExitSet() && ModManager.Mods.Any(m => m.manifest?.id == "GZR_KZB" &&
            m.modSource == ModSource.ModsDirectory && m.state == ModLoadState.Loaded);

    private static void Restart(string id)
    {
        if (!CanRestart() || Next != id || Current == id) return;
        try
        {
            OS.SetRestartOnExit(true, OS.GetCmdlineArgs());
            if (!OS.IsRestartOnExitSet()) throw new InvalidOperationException("Restart unavailable");
            NGame.Instance!.Quit();
        }
        catch (Exception e)
        {
            OS.SetRestartOnExit(false);
            Log.Warn($"[GZR_KZB] Restart not scheduled: {e.GetType().Name}");
            Notice(Zh ? "选择已保存，请手动重启游戏。" : "Saved. Please restart the game manually.");
        }
    }
#endif
}
