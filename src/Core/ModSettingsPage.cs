using GZR_KZB.Assets;
using GZR_KZB.Cards;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Localization;
using STS2RitsuLib;
using STS2RitsuLib.Data;
using STS2RitsuLib.Settings;
using STS2RitsuLib.Utils.Persistence;

namespace GZR_KZB.Core;

public sealed class GzrKzbSettings
{
    private string _resonancePath = "auto";

    // Migrate the old choice on load, without writing a settings file just to read it.
    public string ResonancePath
    {
        get => _resonancePath;
        set => _resonancePath = value == "gu" ? "human" : value;
    }

    public bool FilterHeirlooms { get; set; } = true;
    public bool EnableMainDaoCardResonance { get; set; } = true;
    public bool EnableMainDaoRecipePriority { get; set; } = true;
    public bool EnableTimeMaterials { get; set; } = true;
    public bool EnableRankNineVoice { get; set; } = true;
    public bool UseCustomDukePortrait { get; set; } = true;
    public bool EnableStealLifeDuke { get; set; } = true;
    public string CourtDifficulty { get; set; } = "normal";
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
        ("human", "人道", "Human Path", () => ExpansionDaoTags.RenDao),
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
        ("sword", "剑道", "Sword", () => GuZhenRenTags.JianDao),
        ("soul", "魂道", "Soul", () => ExpansionDaoTags.HunDao),
        ("qi", "气道", "Qi", () => ExpansionDaoTags.QiDao),
        ("refine", "炼道", "Refinement", () => ExpansionDaoTags.LianDao),
#if !MY_GUZHENREN
        ("enslavement", "奴道", "Enslavement", () => ExpansionDaoTags.NuDao),
#endif
    ];

#if MY_GUZHENREN
    static ModSettingsPage()
    {
        // Older Kai builds use the same version number. Check capabilities, not the manifest.
        if (ParentMod.FindType("Cards.NuLiGu") != null && typeof(GuZhenRenTags).GetField("NuDao") is { } tag)
            Paths = [.. Paths, ("enslavement", "奴道", "Enslavement", () => (CardTag?)tag.GetValue(null))];
    }
#endif

    private static string SelectedPath()
    {
        try
        {
            var id = ModDataStore.For(Entry.ModId).Get<GzrKzbSettings>(DataKey).ResonancePath;
            return Paths.Any(p => p.Id == id) ? id : "auto";
        }
        catch (InvalidOperationException) { return "auto"; }
    }

    internal static CardTag? PreferredTag() => ResolvePath(SelectedPath());

    // The refinement atlas still distinguishes miscellaneous Gu from Human materials.
    internal static CardTag? ResolvePath(string id) => id == "gu" ? GuZhenRenTags.GuChongDao
        : Paths.FirstOrDefault(p => p.Id == id).Tag?.Invoke();

    // The draft and both in-run pickers must agree about this installed parent.
    internal static IEnumerable<(string Id, CardTag Tag)> PlayablePaths()
    {
        foreach (var path in Paths)
            if (path.Id != "kill" && path.Tag() is { } tag) yield return (path.Id, tag);
    }

    internal static string PathName(string id)
    {
        var path = Paths.FirstOrDefault(p => p.Id == id);
        return (IsChinese ? path.Zh : path.En) ?? "";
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

    internal static bool EnableRankNineVoice
    {
        get
        {
            try { return ModDataStore.For(Entry.ModId).Get<GzrKzbSettings>(DataKey).EnableRankNineVoice; }
            catch (InvalidOperationException) { return true; }
        }
    }

    private static readonly ModSettingsCallbackValueBinding<bool> RankNineVoiceBinding = new(
        Entry.ModId, DataKey, SaveScope.Global, () => EnableRankNineVoice,
        value => ModDataStore.For(Entry.ModId).Modify<GzrKzbSettings>(DataKey, s => { s.EnableRankNineVoice = value; }), Save);

    internal static bool EnableTimeMaterials
    {
        get
        {
            try { return ModDataStore.For(Entry.ModId).Get<GzrKzbSettings>(DataKey).EnableTimeMaterials; }
            catch (InvalidOperationException) { return true; }
        }
    }

    private static readonly ModSettingsCallbackValueBinding<bool> TimeMaterialsBinding = new(
        Entry.ModId, DataKey, SaveScope.Global, () => EnableTimeMaterials,
        value => ModDataStore.For(Entry.ModId).Modify<GzrKzbSettings>(DataKey, s => { s.EnableTimeMaterials = value; }), Save);

    private static string SafeTier(string? id) => id is "guard" or "fate" ? id : "normal";

    internal static string CourtDifficulty()
    {
        try { return SafeTier(ModDataStore.For(Entry.ModId).Get<GzrKzbSettings>(DataKey).CourtDifficulty); }
        catch (InvalidOperationException) { return "normal"; }
    }

    private static readonly ModSettingsCallbackValueBinding<string> CourtBinding = new(
        Entry.ModId, DataKey, SaveScope.Global, CourtDifficulty,
        value => ModDataStore.For(Entry.ModId).Modify<GzrKzbSettings>(DataKey, s => { s.CourtDifficulty = SafeTier(value); }), Save);

    internal static bool UseCustomDukePortrait()
    {
        try { return ModDataStore.For(Entry.ModId).Get<GzrKzbSettings>(DataKey).UseCustomDukePortrait; }
        catch (InvalidOperationException) { return true; }
    }

    private static readonly ModSettingsCallbackValueBinding<bool> DukePortraitBinding = new(
        Entry.ModId, DataKey, SaveScope.Global, UseCustomDukePortrait, value =>
        {
            ModDataStore.For(Entry.ModId).Modify<GzrKzbSettings>(DataKey, s => s.UseCustomDukePortrait = value);
            DukePortrait.Refresh(value);
        }, Save);

    internal static bool EnableStealLifeDuke()
    {
        try { return ModDataStore.For(Entry.ModId).Get<GzrKzbSettings>(DataKey).EnableStealLifeDuke; }
        catch (InvalidOperationException) { return true; }
    }

    private static readonly ModSettingsCallbackValueBinding<bool> StealLifeDukeBinding = new(
        Entry.ModId, DataKey, SaveScope.Global, EnableStealLifeDuke,
        value => ModDataStore.For(Entry.ModId).Modify<GzrKzbSettings>(DataKey, s => { s.EnableStealLifeDuke = value; }), Save);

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
            ParentPicker.AddSettings(page);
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
                                ? "开局三选一包含指定流派的本命蛊。杀道只影响开局候选，不强推同道奖励；选中杀蛊后可改选其他流派共鸣。联机随机开局，共鸣跟随本命蛊。"
                                : "Include this path in the opening draft. Killing offers Kill Gu without favoring any path in rewards. Select another path to specialize. Multiplayer keeps random picks and follows your Vital Gu."))
                        .AddToggle(
                            "enable_main_dao_card_resonance",
                            ModSettingsText.Dynamic(GetCardResonanceLabel),
                            CardResonanceBinding,
                            ModSettingsText.Dynamic(GetCardResonanceDescription))
                        .AddToggle("time_materials",
                            ModSettingsText.Dynamic(() => IsChinese ? "宙道蛊方共鸣（单人）" : "Time recipe resonance (solo)"),
                            TimeMaterialsBinding,
                            ModSettingsText.Dynamic(() => IsChinese
                                ? "开启卡牌共鸣并主修宙道时，优先补缺少的蛊方主材、刻蛊和未持有牌。只替换同稀有度的牌，不增加金卡。关闭可恢复原权重。"
                                : "With card resonance on, favor missing Time ingredients, Moment Gu and unowned cards in matching rarity slots. Turn off for the original weights."))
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
                })
                .AddSection("heavenly_court", section =>
                {
                    section.WithTitle(ModSettingsText.Dynamic(() => IsChinese ? "天庭挑战" : "Heavenly Court"))
                        .AddChoice("court_difficulty",
                            ModSettingsText.Dynamic(() => IsChinese ? "龙公难度（单人）" : "Final battle (solo)"), CourtBinding,
                            new[]
                            {
                                new ModSettingsChoiceOption<string>("normal", ModSettingsText.Dynamic(() => IsChinese ? "一档 · 天庭龙公（原样）" : "I · Original")),
                                new ModSettingsChoiceOption<string>("guard", ModSettingsText.Dynamic(() => IsChinese ? "二档 · 龙御上宾" : "II · Breaking the Ward")),
                                new ModSettingsChoiceOption<string>("fate", ModSettingsText.Dynamic(() => IsChinese ? "三档 · 宿命之战" : "III · War of Fate")),
                            }, ModSettingsText.Dynamic(() => IsChinese
                                ? "下次进入龙公战生效，不开启天庭。二档每回合手打2张牌破阵，三档需3张并有宿命倒计时。联机维持本体规则。"
                                : "Applies on entering the battle. Does not unlock the act. Play 2 cards manually each turn in II, or 3 plus a countdown in III. Multiplayer unchanged."))
                        .AddToggle("enable_steal_life_duke",
                            ModSettingsText.Dynamic(() => IsChinese ? "偷生仙蛊 · 龙公寿尽" : "Steal Life Immortal Gu · Duke Long’s Last Breath"),
                            StealLifeDukeBinding,
                            ModSettingsText.Dynamic(() => IsChinese
                                ? "开启时，偷生仙蛊可令龙公直接寿尽，跳过转阶。关闭时，按牌面正常结算。联机以房主的设置为准。"
                                : "On: Steal Life Immortal Gu defeats Duke Long outright, skipping his phase change. Off: apply the normal card effects. In multiplayer, the host decides."))
                        .AddToggle("use_custom_duke_portrait",
                            ModSettingsText.Dynamic(() => IsChinese ? "使用扩展版龙公立绘" : "Use alternate Duke Long artwork"),
                            DukePortraitBinding,
                            ModSettingsText.Dynamic(() => IsChinese
                                ? "开启显示紫髯龙公，关闭恢复当前角色本体自带的立绘。仅改变本机画面，不影响难度和队友。"
                                : "On: the expansion’s purple-bearded Duke Long. Off: your character mod’s original artwork. Only changes your display, not difficulty or other players’ settings."));
                })
                .AddSection("voice", section =>
                {
                    section.WithTitle(ModSettingsText.Dynamic(() => IsChinese ? "语音" : "Voice"))
                        .AddToggle("enable_rank_nine_voice",
                            ModSettingsText.Dynamic(() => IsChinese ? "九转自动念诗" : "Recite the poem at Rank 9"),
                            RankNineVoiceBinding,
                            ModSettingsText.Dynamic(() => IsChinese
                                ? "升九转时在本机念诗。魂蛊和杀蛊播放幽魂魔尊，律道本命优先播放已导入的无极定场诗。关闭不影响其他音效。"
                                : "Recite locally at Rank 9. Soul Gu and Killing Gu use Spectral Soul. A Rule Vital Gu prefers your imported Wu Ji recording. Other sounds are unchanged."));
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
            ? "战斗奖励尽量出现 1 张同道牌，商店有 40% 概率尝试同稀有度替换。炼道优先补缺少的攻击、格挡和蛊方主材。没有合适的普通掉落牌就保留原结果，不用本命蛊补位。"
            : "Favors your path in combat rewards. Shops try a same-rarity swap 40% of the time. Refinement favors missing attacks, Block and recipe cores. No eligible card? Keep the original, never substitute a Vital Gu.";

    private static string GetRecipePriorityLabel() =>
        IsChinese ? "主修道杀招遗物优先（单人）" : "Main Path Killer Move Recipe Priority (solo)";

    private static string GetRecipePriorityDescription() =>
        IsChinese
            ? "优先获得共鸣流派的蛊方。气道杀招已有成品或缺少所需秘境时，对应蛊方不享受优先。没有可优先的蛊方时照常掉落。"
            : "Favor recipes matching your path. Qi recipes lose priority if you already own the move or lack its required domain. If none qualify, keep normal drops.";
}
