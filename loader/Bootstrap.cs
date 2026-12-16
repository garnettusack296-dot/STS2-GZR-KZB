using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Modding;

namespace GZR_KZB;

// The game loads each component via its own manifest, after both this entry
// and its character. Opt out of our unused component before the game resolves
// its base classes. Never load code ourselves or edit the player's mod settings.
[ModInitializer(nameof(Init))]
public static class Bootstrap
{
    private const string ModId = "GZR_KZB";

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
            Log.Warn($"[{ModId}] 未加载扩展：请只启用一个蛊真人本体。Enable exactly one of GuZhenRen or MyGuZhenRen.");
        else if (!enabled)
            Log.Warn($"[{ModId}] 请检查扩展包的 {selected} 适配组件已安装且已勾选。Missing or disabled component: {ModId}.{selected}");
    }
}
