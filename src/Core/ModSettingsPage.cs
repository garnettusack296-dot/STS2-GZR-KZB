using MegaCrit.Sts2.Core.Localization;
using STS2RitsuLib;
using STS2RitsuLib.Data;
using STS2RitsuLib.Settings;
using STS2RitsuLib.Utils.Persistence;

namespace GZR_KZB.Core;

public sealed class GzrKzbSettings
{
    public bool EnableMainDaoCardResonance { get; set; } = true;
    public bool EnableMainDaoRecipePriority { get; set; } = true;
}

/// <summary>
/// 蛊真人扩展包游戏内设置页（基于 RitsuLib ModSettings）。
/// </summary>
public static class ModSettingsPage
{
    private const string DataKey = "settings";
    private static bool _registered;

    private static readonly ModSettingsCallbackValueBinding<bool> CardResonanceBinding = new(
        Entry.ModId,
        DataKey,
        SaveScope.Global,
        ReadCardResonance,
        WriteCardResonance,
        Save);

    private static readonly ModSettingsCallbackValueBinding<bool> RecipePriorityBinding = new(
        Entry.ModId,
        DataKey,
        SaveScope.Global,
        ReadRecipePriority,
        WriteRecipePriority,
        Save);

    public static bool EnableMainDaoCardResonance => ReadCardResonance();
    public static bool EnableMainDaoRecipePriority => ReadRecipePriority();

    private static bool IsChinese =>
        string.Equals(LocManager.Instance?.Language, "zhs", StringComparison.Ordinal);

    public static void Register()
    {
        if (_registered)
        {
            return;
        }

        _registered = true;

        ModDataStore.For(Entry.ModId).Register(
            DataKey,
            "settings.json",
            SaveScope.Global,
            static () => new GzrKzbSettings(),
            true);

        RitsuLibFramework.RegisterModSettings(Entry.ModId, page =>
        {
            page
                .WithTitle(ModSettingsText.Dynamic(GetPageTitle))
                .WithModDisplayName(ModSettingsText.Dynamic(GetPageTitle))
                .WithVisibleOnHostSurfaces((ModSettingsHostSurface)3)
                .AddSection("main_dao_resonance", section =>
                {
                    section
                        .WithTitle(ModSettingsText.Dynamic(GetSectionTitle))
                        .AddToggle(
                            "enable_main_dao_card_resonance",
                            ModSettingsText.Dynamic(GetCardResonanceLabel),
                            CardResonanceBinding,
                            ModSettingsText.Dynamic(GetCardResonanceDescription))
                        .AddToggle(
                            "enable_main_dao_recipe_priority",
                            ModSettingsText.Dynamic(GetRecipePriorityLabel),
                            RecipePriorityBinding,
                            ModSettingsText.Dynamic(GetRecipePriorityDescription));
                });
        });
    }

    private static bool ReadCardResonance()
    {
        try
        {
            return ModDataStore.For(Entry.ModId).Get<GzrKzbSettings>(DataKey).EnableMainDaoCardResonance;
        }
        catch (InvalidOperationException)
        {
            return true;
        }
    }

    private static void WriteCardResonance(bool value)
    {
        ModDataStore.For(Entry.ModId).Modify<GzrKzbSettings>(DataKey, settings =>
        {
            settings.EnableMainDaoCardResonance = value;
        });
    }

    private static bool ReadRecipePriority()
    {
        try
        {
            return ModDataStore.For(Entry.ModId).Get<GzrKzbSettings>(DataKey).EnableMainDaoRecipePriority;
        }
        catch (InvalidOperationException)
        {
            return true;
        }
    }

    private static void WriteRecipePriority(bool value)
    {
        ModDataStore.For(Entry.ModId).Modify<GzrKzbSettings>(DataKey, settings =>
        {
            settings.EnableMainDaoRecipePriority = value;
        });
    }

    private static void Save()
    {
        ModDataStore.For(Entry.ModId).Save(DataKey);
    }

    private static string GetPageTitle() => IsChinese ? "蛊真人扩展包" : "Reverend Insanity Expansion";

    private static string GetSectionTitle() => IsChinese ? "主修道共鸣" : "Main Path Resonance";

    private static string GetCardResonanceLabel() =>
        IsChinese ? "主修道卡牌共鸣" : "Main Path Card Resonance";

    private static string GetCardResonanceDescription() =>
        IsChinese
            ? "以本命蛊流派为主修流派：战斗掉牌保底至少出现 1 张主修流派牌，商店刷牌有 40% 概率共鸣为主修流派牌。"
            : "Locks your Vital Gu's path as your main path: guarantees at least 1 main-path card in combat rewards and adds a 40% resonance chance in shops.";

    private static string GetRecipePriorityLabel() =>
        IsChinese ? "主修道杀招遗物优先" : "Main Path Killer Move Recipe Priority";

    private static string GetRecipePriorityDescription() =>
        IsChinese
            ? "获得杀招蛊方遗物时，优先出现本命蛊对应主修流派的杀招遗物（全部集齐后再掉落其他流派）。"
            : "When receiving Killer Move recipe relics, prioritizes recipes matching your Vital Gu's main path until all are owned.";
}
