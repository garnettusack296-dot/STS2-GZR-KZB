using System.Reflection;
using MegaCrit.Sts2.Core.Entities.Cards;
using STS2RitsuLib.CardTags;
using STS2RitsuLib.Content;
using STS2RitsuLib.Interop.AutoRegistration;

namespace GZR_KZB.Cards;

[RegisterOwnedCardTag("LianDao")]
[RegisterOwnedCardTag("RenDao")]
[RegisterOwnedCardTag("HunDao")]
[RegisterOwnedCardTag("QiDao")]
#if !MY_GUZHENREN
[RegisterOwnedCardTag("NuDao")]
#endif
public sealed class ExpansionDaoTags
{
    public static readonly CardTag LianDao = Resolve("LianDao");
    public static readonly CardTag RenDao = Resolve("RenDao");
    public static readonly CardTag HunDao = Resolve("HunDao");
    public static readonly CardTag QiDao = Resolve("QiDao");
#if !MY_GUZHENREN
    public static readonly CardTag NuDao = Resolve("NuDao");
#endif

    private static CardTag Resolve(string name) => ModCardTagExtensions.GetModCardTag(
        ModContentRegistry.GetQualifiedCardTagId(Core.Entry.ModId, name));

    // Resolve on first card access, after auto-registration. Workshop 0.8.2 filters
    // effective paths through this set before applying petrification and sword overrides.
    static ExpansionDaoTags()
    {
        if (typeof(GuZhenRenTagRules).GetField("DaoTags", BindingFlags.NonPublic | BindingFlags.Static)
                ?.GetValue(null) is HashSet<CardTag> paths)
        {
            paths.Add(LianDao);
            paths.Add(RenDao);
            paths.Add(HunDao);
            paths.Add(QiDao);
#if !MY_GUZHENREN
            paths.Add(NuDao);
#endif
        }
        else Core.Entry.Logger.Warn("Workshop DaoTags unavailable; using card tags only.");
    }
}
