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
    // The source painting's trailing robe and tail require a wider canvas.
    // Chest x≈980 maps to x≈28 in scene space, between the original markers.
    private static readonly Vector2 PaintedSize = new(1752, 1019);
    private static readonly Vector2 PaintedOffset = new(-228, 0);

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
            if (__result?.GetNodeOrNull<Sprite2D>("Visuals") is not { Texture: { } original, Hframes: 1, Vframes: 1, Centered: true,
                    RegionEnabled: false } sprite || original.GetWidth() != 1340 || original.GetHeight() != 1019 ||
                !ModImageResourceLoader.HasAsset(Art)) return;
            var texture = ResourceLoader.Load<Texture2D>(Art);
            if (texture == null || texture.GetSize() != PaintedSize) return;
            sprite.Texture = texture;
            sprite.Offset += PaintedOffset;
        }
        catch (Exception e) { Entry.Logger.Warn($"Keeping original Long Gong portrait: {e.Message}"); }
    }
}
