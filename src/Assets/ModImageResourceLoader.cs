using System.Reflection;
using Godot;
using GZR_KZB.Core;

namespace GZR_KZB.Assets;

/// <summary>
/// Unified res:// path helpers for GZR_KZB art assets.
/// Dropping a PNG into assets/images/cards/{Name}.png allows resolving "res://GZR_KZB/images/cards/{Name}.png"
/// automatically without Godot .pck packaging.
/// </summary>
public static class ModAssetPaths
{
    public const string ResourcePrefix = "res://GZR_KZB/";

    public static string CardArt(string fileName) => $"{ResourcePrefix}images/cards/{EnsurePng(fileName)}";
    public static string RelicIcon(string fileName) => $"{ResourcePrefix}images/relics/{EnsurePng(fileName)}";
    public static string RelicOutline(string fileName) => $"{ResourcePrefix}images/relics/outline/{EnsurePng(fileName)}";
    public static string PowerIcon(string fileName) => $"{ResourcePrefix}images/powers/{EnsurePng(fileName)}";

    /// <summary>
    /// Returns the res:// path if the PNG exists on disk or in embedded resources; otherwise returns null
    /// so cards gracefully fall back to RitsuLib's built-in placeholder art.
    /// </summary>
    public static string? CardArtOrPlaceholder(string fileName)
    {
        var path = CardArt(fileName);
        return ModImageResourceLoader.HasAsset(path) ? path : null;
    }

    private static string EnsurePng(string fileName) =>
        fileName.EndsWith(".png", StringComparison.OrdinalIgnoreCase)
            ? fileName
            : $"{fileName}.png";
}

/// <summary>
/// PCK-free Godot ResourceFormatLoader for res://GZR_KZB/**/*.png.
/// Loads PNG textures directly from mods/GZR_KZB/assets/... (or embedded assembly resources).
/// </summary>
internal sealed partial class ModImageResourceLoader : ResourceFormatLoader
{
    private static readonly Lock RegistrationLock = new();
    private static readonly StringName Texture2DType = new("Texture2D");
    private static readonly StringName ResourceType = new("Resource");

    private static ModImageResourceLoader? _instance;
    private static string _assetsRoot = string.Empty;
    private static Assembly? _resourceAssembly;

    public static void EnsureRegistered(string modDirectory, Assembly assembly)
    {
        lock (RegistrationLock)
        {
            if (_instance is not null)
            {
                return;
            }

            _assetsRoot = Path.Combine(modDirectory, "assets");
            _resourceAssembly = assembly;

            var loader = new ModImageResourceLoader();
            ResourceLoader.AddResourceFormatLoader(loader, atFront: false);
            _instance = loader;

            Entry.Logger.Info($"PNG resource loader registered (root: {_assetsRoot}).");
        }
    }

    public static bool HasAsset(string resourcePath)
    {
        if (!TryExtractRelativePath(resourcePath, out var relativePath))
        {
            return false;
        }

        var diskPath = ResolveDiskPath(relativePath);
        if (diskPath is not null && File.Exists(diskPath))
        {
            return true;
        }

        return FindEmbeddedResourceName(relativePath) is not null;
    }

    public override string[] _GetRecognizedExtensions() => ["png"];

    public override bool _HandlesType(StringName type) =>
        type == Texture2DType || type == ResourceType;

    public override string _GetResourceType(string path) =>
        HasAsset(path) ? "Texture2D" : string.Empty;

    public override bool _RecognizePath(string path, StringName type) =>
        HasAsset(path);

    public override bool _Exists(string path) =>
        HasAsset(path);

    public override Variant _Load(string path, string originalPath, bool useSubThreads, int cacheMode)
    {
        if (!TryExtractRelativePath(path, out var relativePath))
        {
            return Variant.From(Error.FileNotFound);
        }

        var bytes = ReadAssetBytes(relativePath);
        if (bytes is null || bytes.Length == 0)
        {
            return Variant.From(Error.FileNotFound);
        }

        try
        {
            var image = new Image();
            var error = image.LoadPngFromBuffer(bytes);
            if (error == Error.Ok)
            {
                return ImageTexture.CreateFromImage(image);
            }

            Entry.Logger.Warn($"Failed to decode PNG '{path}': {error}");
            return default;
        }
        catch (Exception ex)
        {
            Entry.Logger.Warn($"Exception while loading PNG '{path}': {ex.Message}");
            return default;
        }
    }

    private static bool TryExtractRelativePath(string? resourcePath, out string relativePath)
    {
        relativePath = string.Empty;
        if (string.IsNullOrWhiteSpace(resourcePath)
            || !resourcePath.StartsWith(ModAssetPaths.ResourcePrefix, StringComparison.OrdinalIgnoreCase)
            || !resourcePath.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        relativePath = resourcePath[ModAssetPaths.ResourcePrefix.Length..].TrimStart('/');
        return !string.IsNullOrWhiteSpace(relativePath) && !relativePath.Contains("..", StringComparison.Ordinal);
    }

    private static string? ResolveDiskPath(string relativePath)
    {
        if (string.IsNullOrWhiteSpace(_assetsRoot))
        {
            return null;
        }

        var normalized = relativePath.Replace('/', Path.DirectorySeparatorChar);
        return Path.Combine(_assetsRoot, normalized);
    }

    private static string? FindEmbeddedResourceName(string relativePath)
    {
        if (_resourceAssembly is null)
        {
            return null;
        }

        var suffix = ".assets." + relativePath.Replace('/', '.');
        return _resourceAssembly
            .GetManifestResourceNames()
            .FirstOrDefault(name => name.EndsWith(suffix, StringComparison.OrdinalIgnoreCase));
    }

    private static byte[]? ReadAssetBytes(string relativePath)
    {
        var diskPath = ResolveDiskPath(relativePath);
        if (diskPath is not null && File.Exists(diskPath))
        {
            return File.ReadAllBytes(diskPath);
        }

        var embeddedName = FindEmbeddedResourceName(relativePath);
        if (embeddedName is null || _resourceAssembly is null)
        {
            return null;
        }

        using var stream = _resourceAssembly.GetManifestResourceStream(embeddedName);
        if (stream is null)
        {
            return null;
        }

        using var ms = new MemoryStream();
        stream.CopyTo(ms);
        return ms.ToArray();
    }
}
