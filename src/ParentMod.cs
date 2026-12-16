// One content source, two compile-time bindings. Never reference both character
// assemblies from one DLL: even GetTypes() needs the selected card base class.
#if MY_GUZHENREN
global using Parent = MyGuZhenRen;
global using Gu = MyGuZhenRen.Cards;
global using MyGuZhenRen.Cards;
global using MyGuZhenRen.Powers;
global using MyGuZhenRen.Systems;
global using GuZhenRenCardPool = MyGuZhenRen.CardPools.MyGuZhenRenCardPool;
global using GuZhenRenRelicPool = MyGuZhenRen.CardPools.MyGuZhenRenRelicPool;
global using GuZhenRenCardTemplate = MyGuZhenRen.Cards.MyGuZhenRenCardTemplate;
global using GuZhenRenTagRules = MyGuZhenRen.Tags.MyGuZhenRenTagRules;
global using GuZhenRenTags = MyGuZhenRen.Tags.MyGuZhenRenTags;
global using GuZhenRenKeywords = MyGuZhenRen.Keywords.MyGuZhenRenKeywords;
global using FangYuanCharacter = MyGuZhenRen.Characters.MyCharacter;
global using ConvertedWisdom = MyGuZhenRen.Powers.LinShiZhiDaoDaoHenPower;
#else
global using Parent = GuZhenRen;
global using Gu = GuZhenRen.Cards;
global using ConvertedWisdom = GuZhenRen.Powers.ZhiDaoDaoHenPower;
global using GuZhenRen.CardPools;
global using GuZhenRen.Cards;
global using GuZhenRen.Characters;
global using GuZhenRen.Keywords;
global using GuZhenRen.Powers;
global using GuZhenRen.Systems;
global using GuZhenRen.Tags;
#endif

namespace GZR_KZB;

internal static class ParentMod
{
    internal const string Id = Parent.Entry.ModId;
    internal const string Images = "res://" + Id + "/images/";
    internal const string OriginalKeyword = "GU_ZHEN_REN_KEYWORD_";
#if MY_GUZHENREN
    internal const string Keyword = "MY_" + OriginalKeyword;
#else
    internal const string Keyword = OriginalKeyword;
#endif

    internal static Type? FindType(string name) => typeof(Parent.Entry).Assembly.GetType($"{Id}.{name}");
}
