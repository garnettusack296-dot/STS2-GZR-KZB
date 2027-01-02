using Godot;
using GZR_KZB.Core;
using HarmonyLib;
using MegaCrit.Sts2.Core.Nodes.Combat;

namespace GZR_KZB.Assets;

// Both parents create a fresh scene for each Long Gong. Change only the
// sprite on that instance, never the packed scene or a shared texture.
internal static class DukePortrait
{
    internal const string Art = ModAssetPaths.ResourcePrefix + "images/monsters/LongGong.png";

    internal static void Initialize()
    {
        try
        {
            var factory = AccessTools.DeclaredMethod(typeof(Parent.Monsters.LongGong), "TryCreateCreatureVisuals", Type.EmptyTypes);
            if (factory?.ReturnType != typeof(NCreatureVisuals)) throw new MissingMethodException("LongGong.TryCreateCreatureVisuals");
            new Harmony(Entry.ModId + ".DukePortrait").Patch(factory,
                postfix: new HarmonyMethod(typeof(DukePortrait), nameof(Replace)));
        }
        catch (Exception e) { Entry.Logger.Warn($"Keeping original Long Gong visuals: {e.Message}"); }
    }

    private static void Replace(NCreatureVisuals? __result)
    {
        try
        {
            if (__result?.GetNodeOrNull<Sprite2D>("Visuals") is not { Texture: { } original, Hframes: 1, Vframes: 1,
                    RegionEnabled: false } sprite || original.GetWidth() != 1340 || original.GetHeight() != 1019 ||
                !ModImageResourceLoader.HasAsset(Art)) return;
            var texture = ResourceLoader.Load<Texture2D>(Art);
            if (texture != null && texture.GetSize() == original.GetSize()) sprite.Texture = texture;
        }
        catch (Exception e) { Entry.Logger.Warn($"Keeping original Long Gong portrait: {e.Message}"); }
    }
}
