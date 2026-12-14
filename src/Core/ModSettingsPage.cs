using GuZhenRen.Tags;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Localization;
using STS2RitsuLib;
using STS2RitsuLib.Data;
using STS2RitsuLib.Settings;
using STS2RitsuLib.Utils.Persistence;

namespace GZR_KZB.Core;

public sealed class GzrKzbSettings
{
    public string ResonancePath { get; set; } = "auto";
    public bool FilterHeirlooms { get; set; } = true;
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

    // Delay reading the workshop's tag fields until the first reward, after registration.
    private static readonly (string Id, string Zh, string En, Func<CardTag?> Tag)[] Paths =
    [
        ("auto", "跟随本命蛊", "Vital Gu", () => null),
        ("kill", "杀道", "Killing", () => GuZhenRenTags.ShaDao),
        ("wind", "风道", "Wind", () => GuZhenRenTags.FengDao),
        ("theft", "偷道", "Theft", () => GuZhenRenTags.TouDao),
        ("food", "食道", "Food", () => GuZhenRenTags.ShiDao),
        ("gu", "蛊虫组", "Gu Worm Group", () => GuZhenRenTags.GuChongDao),
        ("luck", "运道", "Luck", () => GuZhenRenTags.YunDao),
        ("rule", "律道", "Rule", () => GuZhenRenTags.LuDao),
        ("metal", "金道", "Metal", () => GuZhenRenTags.JinDao),
        ("wood", "木道", "Wood", () => GuZhenRenTags.MuDao),
        ("earth", "土道", "Earth", () => GuZhenRenTags.TuDao),
        ("bone", "骨道", "Bone", () => GuZhenRenTags.GuDao),
        ("light", "光道", "Light", () => GuZhenRenTags.GuangDao),
        ("time", "宙道", "Time", () => GuZhenRenTags.ZhouDao),
        ("change", "变化道", "Transformation", () => GuZhenRenTags.BianHuaDao),
        ("wisdom", "智道", "Wisdom", () => GuZhenRenTags.ZhiDao),
        ("strength", "力道", "Strength", () => GuZhenRenTags.LiDao),
        ("blood", "血道", "Blood", () => GuZhenRenTags.XueDao),
        ("fire", "炎道", "Fire", () => GuZhenRenTags.YanDao),
        ("sword", "剑道", "Sword", () => GuZhenRenTags.JianDao)
    ];

    private static string SelectedPath()
    {
        try
        {
            var id = ModDataStore.For(Entry.ModId).Get<GzrKzbSettings>(DataKey).ResonancePath;
            return Paths.Any(p => p.Id == id) ? id : "auto";
        }
        catch (InvalidOperationException) { return "auto"; }
    }

    internal static CardTag? PreferredTag()
    {
        var id = SelectedPath();
        return Paths.First(p => p.Id == id).Tag();
    }

    private static readonly ModSettingsCallbackValueBinding<string> PathBinding = new(
        Entry.ModId, DataKey, SaveScope.Global, SelectedPath,
        value => ModDataStore.For(Entry.ModId).Modify<GzrKzbSettings>(DataKey, s => { s.ResonancePath = value; }), Save);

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

    internal static bool FilterHeirlooms
    {
        get
        {
            try { return ModDataStore.For(Entry.ModId).Get<GzrKzbSettings>(DataKey).FilterHeirlooms; }
            catch (InvalidOperationException) { return false; }
        }
    }

    private static readonly ModSettingsCallbackValueBinding<bool> HeirloomBinding = new(
        Entry.ModId, DataKey, SaveScope.Global, () => FilterHeirlooms,
        value => ModDataStore.For(Entry.ModId).Modify<GzrKzbSettings>(DataKey, s => { s.FilterHeirlooms = value; }), Save);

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
                        .AddChoice("resonance_path",
                            ModSettingsText.Dynamic(() => IsChinese ? "共鸣流派（单人）" : "Resonance path (solo)"),
                            PathBinding,
                            Paths.Select(p => new ModSettingsChoiceOption<string>(p.Id,
                                ModSettingsText.Dynamic(() => IsChinese ? p.Zh : p.En))),
                            ModSettingsText.Dynamic(() => IsChinese
                                ? "开局三选一包含指定流派的本命蛊，不强制选择。战斗、商店和蛊方共鸣由下方开关控制。联机随机开局，共鸣跟随本命蛊。"
                                : "Include this path in the opening draft. Toggles below control rewards and recipes. Multiplayer keeps random picks and follows your Vital Gu."))
                        .AddToggle(
                            "enable_main_dao_card_resonance",
                            ModSettingsText.Dynamic(GetCardResonanceLabel),
                            CardResonanceBinding,
                            ModSettingsText.Dynamic(GetCardResonanceDescription))
                        .AddToggle(
                            "enable_main_dao_recipe_priority",
                            ModSettingsText.Dynamic(GetRecipePriorityLabel),
                            RecipePriorityBinding,
                            ModSettingsText.Dynamic(GetRecipePriorityDescription))
                        .AddToggle("filter_heirlooms",
                            ModSettingsText.Dynamic(() => IsChinese ? "流派遗物筛选（单人）" : "Filter path relics (solo)"),
                            HeirloomBinding,
                            ModSettingsText.Dynamic(() => IsChinese
                                ? "选定本命蛊后，常规掉落和商店只从共鸣流派、本命蛊或牌组中非初始牌涉及的流派挑选新版专属遗物。其他遗物不受影响。"
                                : "After choosing a Vital Gu, allow new path relics in normal rewards and shops only for your selected path, Vital Gu or non-Basic deck paths."));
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
        IsChinese ? "主修道卡牌共鸣（单人）" : "Main Path Card Resonance (solo)";

    private static string GetCardResonanceDescription() =>
        IsChinese
            ? "战斗奖励尽量出现至少 1 张共鸣流派牌，商店刷牌有 40% 概率尝试替换为同稀有度的共鸣牌。"
            : "Favors at least one card of your chosen path in combat rewards. Shops have a 40% chance to try a matching replacement.";

    private static string GetRecipePriorityLabel() =>
        IsChinese ? "主修道杀招遗物优先（单人）" : "Main Path Killer Move Recipe Priority (solo)";

    private static string GetRecipePriorityDescription() =>
        IsChinese
            ? "优先获得共鸣流派的蛊方，集齐后再掉落其他流派。"
            : "Prioritize recipes matching the resonance path until all are owned.";
}
