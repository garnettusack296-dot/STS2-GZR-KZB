using System.Reflection;
using GuZhenRen.Tags;
using MegaCrit.Sts2.Core.Entities.Cards;
using STS2RitsuLib.CardTags;
using STS2RitsuLib.Content;
using STS2RitsuLib.Interop.AutoRegistration;

namespace GZR_KZB.Cards;

[RegisterOwnedCardTag("LianDao")]
[RegisterOwnedCardTag("RenDao")]
public sealed class ExpansionDaoTags
{
    public static readonly CardTag LianDao = Resolve("LianDao");
    public static readonly CardTag RenDao = Resolve("RenDao");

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
        }
        else Core.Entry.Logger.Warn("Workshop DaoTags unavailable; using card tags only.");
    }
}
