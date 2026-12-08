using GZR_KZB.Assets;
using STS2RitsuLib.Scaffolding.Content;

namespace GZR_KZB.Relics;

/// <summary>
/// Reusable base class for all GZR_KZB relics.
/// Automatically loads res://GZR_KZB/images/relics/{ClassName}.png when dropped into assets/,
/// otherwise safely reuses a fallback icon already packaged in GuZhenRen.pck.
/// </summary>
public abstract class ExtensionRelicBase : ModRelicTemplate
{
    private const string DefaultFallbackIcon = "res://GuZhenRen/images/relics/LiDaoDaoHen.png";
    private const string DefaultFallbackOutline = "res://GuZhenRen/images/relics/outline/LiDaoDaoHen.png";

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
