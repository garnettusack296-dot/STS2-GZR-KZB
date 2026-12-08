using GZR_KZB.Assets;
using STS2RitsuLib.Scaffolding.Content;

namespace GZR_KZB.Relics;

/// <summary>
/// Reusable base class for all GZR_KZB relics.
/// Automatically loads res://GZR_KZB/images/relics/{ClassName}.png when dropped into assets/,
/// otherwise uses GZR_KZB's own placeholder_relic.png (loaded via PCK-free ModImageResourceLoader).
/// </summary>
public abstract class ExtensionRelicBase : ModRelicTemplate
{
    private const string DefaultFallbackIcon = "res://GZR_KZB/images/relics/placeholder_relic.png";
    private const string DefaultFallbackOutline = "res://GZR_KZB/images/relics/outline/placeholder_relic.png";

    protected virtual string IconFileName => GetType().Name;
    protected virtual string FallbackIconPath => DefaultFallbackIcon;
    protected virtual string FallbackOutlinePath => DefaultFallbackOutline;

    public override RelicAssetProfile AssetProfile
    {
        get
        {
            var customIcon = ModAssetPaths.RelicIcon(IconFileName);
            var hasCustomIcon = ModImageResourceLoader.HasAsset(customIcon);
            var iconPath = hasCustomIcon ? customIcon : FallbackIconPath;

            var customOutline = ModAssetPaths.RelicOutline(IconFileName);
            var outlinePath = ModImageResourceLoader.HasAsset(customOutline)
                ? customOutline
                : (hasCustomIcon ? customIcon : FallbackOutlinePath);

            return new RelicAssetProfile(
                IconPath: iconPath,
                IconOutlinePath: outlinePath,
                BigIconPath: iconPath);
        }
    }
}
