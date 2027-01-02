using System.Reflection;
using System.Text.Json;
using GZR_KZB.Core;
using MegaCrit.Sts2.Core.Localization;
using STS2RitsuLib;
using STS2RitsuLib.Patching.Core;
using STS2RitsuLib.Patching.Models;

namespace GZR_KZB.Localization;

/// <summary>
/// PCK-free localization injector.
/// Reads JSON tables from mods/GZR_KZB/localization/{lang}/{table}.json (with fallback to zhs/eng)
/// and merges them into STS2's LocTable whenever LocManager loads or switches languages.
/// </summary>
public static class ModLocalizationLoader
{
    private const string DefaultFallbackLanguage = "zhs";

    private static string _localizationRoot = string.Empty;
    private static Assembly? _resourceAssembly;
    private static bool _initialized;

    public static void Initialize(string modDirectory, Assembly assembly)
    {
        if (_initialized)
        {
            return;
        }

        _initialized = true;
        _localizationRoot = Path.Combine(modDirectory, "localization");
        _resourceAssembly = assembly;

        var patcher = RitsuLibFramework.CreatePatcher(Entry.ModId, "localization-loader");
        patcher.RegisterPatch<LocManagerLoadTablesPatch>();
        patcher.PatchAll();
        ExpansionDaoHeaders.Initialize();

        Entry.Logger.Info($"Localization loader registered (root: {_localizationRoot}).");
    }

    internal static void MergeIntoTables(string language, Dictionary<string, LocTable> tables)
    {
        if (tables.Count == 0)
        {
            return;
        }

        var normalizedLang = string.IsNullOrWhiteSpace(language) ? DefaultFallbackLanguage : language.Trim().ToLowerInvariant();
        var mergedCount = 0;

        foreach (var (tableName, locTable) in tables)
        {
            var entries = LoadTableEntries(normalizedLang, tableName);
            if (tableName == "cards")
            {
                const string wolf = "GZR_KZB_CARD_LANG_HUN_GU.description";
#if MY_GUZHENREN
                const string love = "MY_GU_ZHEN_REN_CARD_AI_QING_GU.description";
#else
                const string love = "GU_ZHEN_REN_CARD_AI_QING_GU.description";
#endif
                if (locTable.HasEntry(love) && normalizedLang is "zhs" or "eng")
                {
                    var original = locTable.GetRawText(love);
                    var rule = normalizedLang == "zhs" ? "仅抽到时触发。直接回到手牌不触发，也不自动消耗。"
                        : "Only triggers when drawn. Returning it directly to your hand does not trigger or Exhaust it.";
                    if (!original.Contains(rule, StringComparison.Ordinal)) entries[love] = original + "\n" + rule;
                }
#if MY_GUZHENREN
                if (entries.TryGetValue(wolf + (ParentMod.FindType("Powers.NuYiPower") == null ? ".legacy" : ".kai"), out var text))
                    entries[wolf] = text;
#else
                const string sword = "GU_ZHEN_REN_CARD_WU_ZHI_QUAN_XIN_JIAN.description";
                if (FiveFingerSword.Active && locTable.HasEntry(sword) && normalizedLang is "zhs" or "eng")
                {
                    var original = locTable.GetRawText(sword);
                    var rule = normalizedLang == "zhs" ? "次数未尽时，打出后随机放回抽牌堆。"
                        : "If uses remain, return this card to a random position in your draw pile.";
                    if (!original.Contains(rule, StringComparison.Ordinal)) entries[sword] = original + "\n" + rule;
                }
#endif
                entries.Remove(wolf + ".kai");
                entries.Remove(wolf + ".legacy");
            }
            if (tableName == "relics" && normalizedLang is "zhs" or "eng")
            {
#if MY_GUZHENREN
                const string prefix = "MY_GU_ZHEN_REN_RELIC_";
#else
                const string prefix = "GU_ZHEN_REN_RELIC_";
#endif
                // Append to the parent's translation; keep its live ExtraSmith variable.
                void Explain(string id, string zh, string en)
                {
                    var key = prefix + id + ".description";
                    if (!locTable.HasEntry(key)) return;
                    var original = locTable.GetRawText(key);
                    var rule = normalizedLang == "zhs" ? zh : en;
                    if (!original.Contains(rule, StringComparison.Ordinal)) entries[key] = original + "\n" + rule;
                }
                Explain("XIAN_GU_CAN_HAI", "牌组中重复的仙蛊因唯一性被销毁时，每只补充1次。",
                    "Gain 1 charge for each duplicate Immortal Gu destroyed by the uniqueness rule in your deck.");
                Explain("CUN_GUANG_YIN", "在同一次锻造中选两张牌，一起确认。仅剩一张可升级时选一张。",
                    "Select both cards in the same Smith action. If only one can be upgraded, select it alone.");
            }
            if (tableName == "card_keywords")
            {
                // CardRankDescriptionPatch prepends the active parent's keyword namespace.
                foreach (var key in entries.Keys.Where(k => k.StartsWith(ExpansionDaoHeaders.Prefix, StringComparison.Ordinal)).ToArray())
                    entries[ParentMod.Keyword + key] = entries[key];

                // Preserve real flavor text from the workshop or another translation.
                foreach (var source in entries.Keys.Where(k => k.StartsWith(ParentMod.OriginalKeyword, StringComparison.Ordinal) && k.EndsWith("_DAO.description", StringComparison.Ordinal)).ToArray())
                {
                    var key = ParentMod.Keyword + source[ParentMod.OriginalKeyword.Length..];
                    if (key != source)
                    {
                        entries[key] = entries[source];
                        entries.Remove(source);
                    }
                    if (!locTable.HasEntry(key)) continue;
                    var current = locTable.GetRawText(key).Trim();
                    var titleKey = key[..^"description".Length] + "title";
                    var title = locTable.HasEntry(titleKey) ? locTable.GetRawText(titleKey) : "";
                    if (current.Length != 0 && current != title + "流派。" && current != "The " + title + "." &&
                        !(source == "GU_ZHEN_REN_KEYWORD_GU_DAO.description" && current == "蛊道流派。"))
                        entries.Remove(key);
                }
            }
            if (entries.Count == 0)
            {
                continue;
            }

            locTable.MergeWith(entries);
            mergedCount += entries.Count;
        }

        if (mergedCount > 0)
        {
            Entry.Logger.Info($"Merged {mergedCount} localization entries for language '{normalizedLang}'.");
        }
    }

    private static Dictionary<string, string> LoadTableEntries(string language, string tableName)
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);

        // Load fallback first (zhs), then eng if different, then requested language so exact locale wins.
        foreach (var candidateLang in BuildFallbackChain(language))
        {
            MergeFromEmbeddedResource(result, candidateLang, tableName);
            MergeFromDiskFile(result, candidateLang, tableName);
        }

        return result;
    }

    private static IEnumerable<string> BuildFallbackChain(string language)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        if (seen.Add(DefaultFallbackLanguage))
        {
            yield return DefaultFallbackLanguage;
        }

        if (language != DefaultFallbackLanguage && seen.Add("eng"))
        {
            yield return "eng";
        }

        if (seen.Add(language))
        {
            yield return language;
        }
    }

    private static void MergeFromDiskFile(Dictionary<string, string> target, string language, string tableName)
    {
        if (string.IsNullOrWhiteSpace(_localizationRoot))
        {
            return;
        }

        var filePath = Path.Combine(_localizationRoot, language, $"{tableName}.json");
        if (!File.Exists(filePath))
        {
            return;
        }

        try
        {
            var json = File.ReadAllText(filePath);
            MergeJsonInto(target, json, filePath);
        }
        catch (Exception ex)
        {
            Entry.Logger.Warn($"Failed to read localization file '{filePath}': {ex.Message}");
        }
    }

    private static void MergeFromEmbeddedResource(Dictionary<string, string> target, string language, string tableName)
    {
        if (_resourceAssembly is null)
        {
            return;
        }

        var suffix = $".localization.{language}.{tableName}.json";
        var resourceName = _resourceAssembly
            .GetManifestResourceNames()
            .FirstOrDefault(name => name.EndsWith(suffix, StringComparison.OrdinalIgnoreCase));
        if (resourceName is null)
        {
            return;
        }

        try
        {
            using var stream = _resourceAssembly.GetManifestResourceStream(resourceName);
            if (stream is null)
            {
                return;
            }

            using var reader = new StreamReader(stream);
            MergeJsonInto(target, reader.ReadToEnd(), resourceName);
        }
        catch (Exception ex)
        {
            Entry.Logger.Warn($"Failed to read embedded localization '{resourceName}': {ex.Message}");
        }
    }

    private static void MergeJsonInto(Dictionary<string, string> target, string json, string sourceLabel)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return;
        }

        var parsed = JsonSerializer.Deserialize<Dictionary<string, string>>(json);
        if (parsed is null || parsed.Count == 0)
        {
            return;
        }

        foreach (var (key, value) in parsed)
        {
            if (!string.IsNullOrWhiteSpace(key) && value is not null)
            {
                target[key] = value;
            }
        }
    }
}

internal sealed class LocManagerLoadTablesPatch : IPatchMethod
{
    public static string PatchId => "gzr_kzb_loc_manager_load_tables";
    public static string Description => "Merge GZR_KZB PCK-free localization JSON files into STS2 LocTables";
    public static bool IsCritical => false;

    public static ModPatchTarget[] GetTargets() =>
    [
        new(
            typeof(LocManager),
            "SetLanguageInternal",
            [
                typeof(string),
                typeof(Dictionary<string, LocTable>),
                typeof(bool),
                typeof(List<LocValidationError>)
            ])
    ];

    public static void Prefix(string language, Dictionary<string, LocTable> tables)
    {
        ModLocalizationLoader.MergeIntoTables(language, tables);
    }
}
