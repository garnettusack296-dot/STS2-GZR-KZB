using System.Reflection;
using System.Runtime.Loader;
using MegaCrit.Sts2.Core.Debug;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Modding;

namespace GZR_KZB;

// Dependencies in a game manifest are AND, not OR. The loader must also work
// when the user's ordering puts this mod between RitsuLib and the character.
[ModInitializer(nameof(Init))]
public static class Bootstrap
{
    private const string ModId = "GZR_KZB";
    private static bool _started;

    public static void Init()
    {
        if (_started) return;
        _started = true;
        var candidates = ModManager.Mods.Where(m =>
            (m.manifest?.id is "GuZhenRen" or "MyGuZhenRen") &&
            (m.state is ModLoadState.None or ModLoadState.Loaded)).ToArray();
        if (candidates.Length != 1)
        {
            Log.Warn($"[{ModId}] 未加载扩展：请只启用一个蛊真人本体。Enable exactly one of GuZhenRen or MyGuZhenRen.");
            return;
        }

        var parent = candidates[0];
        if (parent.state == ModLoadState.Loaded) LoadContent(parent);
        else ModManager.OnModDetected += AfterParent;

        void AfterParent(Mod mod)
        {
            if (mod != parent) return;
            ModManager.OnModDetected -= AfterParent;
            LoadContent(mod);
        }
    }

    private static void LoadContent(Mod parent)
    {
        var id = parent.manifest!.id!;
        var minimum = id == "GuZhenRen" ? "0.8.2" : "0.1.0";
        if (parent.state != ModLoadState.Loaded || parent.errors is { Count: > 0 } ||
            parent.version == null || parent.version.CompareTo(SemanticVersion.FromString(minimum)) < 0)
        {
            Log.Warn($"[{ModId}] 未加载扩展：请确认 {id} >= {minimum} 已成功加载。Check parent version and startup errors.");
            return;
        }

        var loader = typeof(Bootstrap).Assembly;
        var root = Path.GetDirectoryName(loader.Location)!;
        var path = Path.Combine(root, "compat", $"{ModId}.{id}.dll");
        if (!File.Exists(path) || AssemblyName.GetAssemblyName(path).Version != loader.GetName().Version)
        {
            Log.Error($"[{ModId}] {id} 兼容组件缺失或版本不符，请重新安装完整扩展包（含 compat 目录）。Missing or outdated: {path}");
            return;
        }
        var context = AssemblyLoadContext.GetLoadContext(loader)!;
        var content = context.LoadFromAssemblyPath(path);
        var init = content.GetType("GZR_KZB.Core.Entry", throwOnError: true)!
            .GetMethod("Init", BindingFlags.Static | BindingFlags.Public)!.CreateDelegate<Action<string>>();
        ModManager.AssociateAssemblyWithMod(ModId, content);
        Log.Info($"[{ModId}] Selected {id} {parent.manifest.version}.");
        init(root);
    }
}
