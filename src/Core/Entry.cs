using System.Reflection;
using GZR_KZB.Assets;
using GZR_KZB.Localization;
using GZR_KZB.Recipes;
using GZR_KZB.Relics;
using GZR_KZB.Shazhao;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Modding;
using STS2RitsuLib;
using STS2RitsuLib.Interop;

namespace GZR_KZB.Core;

[ModInitializer(nameof(Init))]
public static class Entry
{
    public const string ModId = "GZR_KZB";
    public const string Version = "0.39.2";

    public static readonly Logger Logger = RitsuLibFramework.CreateLogger(ModId);

    private static bool _initialized;

    public static string ModDirectory { get; private set; } = string.Empty;

    public static void Init()
    {
        if (_initialized)
        {
            return;
        }

        _initialized = true;
        var assembly = Assembly.GetExecutingAssembly();
        ModDirectory = Directory.GetParent(Path.GetDirectoryName(assembly.Location)!)!.FullName;
        Logger.Info($"Selected {ParentMod.Id} via game manifest.");

        // Register Godot script bindings (e.g. ResourceFormatLoader) and RitsuLib auto-discovery.
        RitsuLibFramework.EnsureGodotScriptsRegistered(assembly, Logger);
        QiSea.Initialize();
        ModTypeDiscoveryHub.RegisterModAssembly(ModId, assembly);

        // Initialize PCK-free localization injection and external/embedded PNG loader.
        ModLocalizationLoader.Initialize(ModDirectory, assembly);
        ModImageResourceLoader.EnsureRegistered(ModDirectory, assembly);
        DukePortrait.Initialize();

        // Initialize shared DaoHen conversion tracker and relic callbacks.
        DaoHenRestoration.Initialize();
        DaoHenConversionTracker.Initialize();
        DaoHenConversionTracker.RegisterListener(ShouPiGu.OnDaoHenConvertedAsync);
        DaoHenConversionTracker.RegisterListener(KuangManXuePi.OnDaoHenConvertedAsync);

        // Register in-game Mod settings page (RitsuLib).
        ModSettingsPage.Register();
        DukeLifeRule.Initialize();
        RankVoiceBridge.Initialize();
        HeavenRouteLog.Initialize();
        DreadCourt.Initialize();
        CourtChallenge.Initialize();
        QiDuke.Initialize();
        ThreeQiEffects.Initialize();
        TribulationBalance.Initialize();
        PeerPreviewGuard.Initialize();
        RuleIntent.Initialize();
        RulePricing.Initialize();
        TheftSpoils.Initialize();
        UnravelCast.Initialize();
        QiPanel.Initialize();
        WoodPreview.Initialize();
        NativeLuck.Initialize();
        LoveGuGuard.Initialize();
        BlockLoss.Install();
        Powers.AftertastePower.Initialize();

        // Initialize Three Beasts coordinator, BenMingGu bridge, MainDao resonance, LongLinGu patch and ShaZhao recipe drop/craft bridge.
        ThreeBeastsCoordinator.Initialize();
        BenMingGuBridge.Initialize();
        MainDaoResonanceSystem.Initialize();
        RefiningWaiver.Initialize();
#if MY_GUZHENREN
        KaiDominion.Initialize();
#endif
#if !MY_GUZHENREN
        RetinueHive.Initialize();
        // Kai's LongLinGu already upgrades Block by 1.
        LongLinGuPatch.Initialize();
        ParentCardBalance.Initialize();
        FiveFingerSword.Initialize();
#endif
        Cards.ExhaustingCopy.Initialize();
        ExtensionRecipeRegistry.Initialize();
        ExtensionRecipeRegistry.Register<RecipeBenLeiHuangNiaoBian>();
        ExtensionRecipeRegistry.Register<RecipeNeiXiLvYuBian>();
        ExtensionRecipeRegistry.Register<RecipeHuLunLanBaoBian>();
        ExtensionRecipeRegistry.Register<RecipeZiYouCanQueBian>();
        ExtensionRecipeRegistry.Register<RecipeShangGuJianJiaoBian>();
        ExtensionRecipeRegistry.Register<RecipeBuGuaGuiBianHua>();

        // ZhouDao (Time Path) recipes
        ExtensionRecipeRegistry.Register<RecipeDuRiRuNian>();
        ExtensionRecipeRegistry.Register<RecipeSanXiHouXian>();
        ExtensionRecipeRegistry.Register<RecipeHouHuanWuQiong>();
        ExtensionRecipeRegistry.Register<RecipeNianFuLiQiang>();
        ExtensionRecipeRegistry.Register<RecipeLiuNianBuLi>();
        ExtensionRecipeRegistry.Register<RecipeChunJian>();
        ExtensionRecipeRegistry.Register<RecipeXiaShan>();
        ExtensionRecipeRegistry.Register<RecipeQiuHao>();
        ExtensionRecipeRegistry.Register<RecipeDongQiu>();
        ExtensionRecipeRegistry.Register<RecipeShangGuNianShouBian>();
        ExtensionRecipeRegistry.Register<RecipeQiShaHongGuang>();
        ExtensionRecipeRegistry.Register<RecipeBaiHongLueYing>();
        ExtensionRecipeRegistry.Register<RecipeWanXiangLiuGuang>();
        ExtensionRecipeRegistry.Register<RecipeGangRouFengKui>();
        ExtensionRecipeRegistry.Register<RecipeImmortalGhostHand>();
        ExtensionRecipeRegistry.Register<RecipeTunShiTianDi>();
        ExtensionRecipeRegistry.Register<RecipeTianGuangLunZhuan>();
        ExtensionRecipeRegistry.Register<RecipeZhongWangSuoGui>();
        ExtensionRecipeRegistry.Register<RecipeRenZhongHaoJie>();
        ExtensionRecipeRegistry.Register<RecipeLiangBaiJuShang>();
        ExtensionRecipeRegistry.Register<RecipeJinDingNiuMao>();
        ExtensionRecipeRegistry.Register<RecipeXueYunJinDao>();
        ExtensionRecipeRegistry.Register<RecipeDaErHuaXiao>();
        ExtensionRecipeRegistry.Register<RecipeYiRuoShengQiang>();
        ExtensionRecipeRegistry.Register<RecipeQianJie>();
        ExtensionRecipeRegistry.Register<RecipeGuMuQiuLong>();
        ExtensionRecipeRegistry.Register<RecipeTianJiangSanShan>();
        ExtensionRecipeRegistry.Register<RecipeHuiXuanLongYa>();
        ExtensionRecipeRegistry.Register<RecipeJuLunGuang>();
        ExtensionRecipeRegistry.Register<RecipeHunYa>();
        ExtensionRecipeRegistry.Register<RecipeRanHunBaoYun>();
        ExtensionRecipeRegistry.Register<RecipeLuoPoYin>();
        ExtensionRecipeRegistry.Register<RecipeBaiBaShiNu>();
        ExtensionRecipeRegistry.Register<RecipeHunShouZhaoLai>();
        ExtensionRecipeRegistry.Register<RecipeHunShouZhanChang>();
        ExtensionRecipeRegistry.Register<RecipeYanDi>();
        ExtensionRecipeRegistry.Register<RecipeJingMianDianMang>();
        ExtensionRecipeRegistry.Register<RecipeLongXingBingXue>();
        ExtensionRecipeRegistry.Register<RecipeMenLeiShiGu>();
        ExtensionRecipeRegistry.Register<RecipeSiHaiJieZhun>();
        ExtensionRecipeRegistry.Register<RecipeYingXue>();
        ExtensionRecipeRegistry.Register<RecipeTuiYiBuHaiKuoTianKong>();
        ExtensionRecipeRegistry.Register<RecipeXinJinHuoChuan>();
        ExtensionRecipeRegistry.Register<RecipeTouDeGuangYin>();
        ExtensionRecipeRegistry.Register<RecipeQiWall>();
        ExtensionRecipeRegistry.Register<RecipeQiShear>();
        ExtensionRecipeRegistry.Register<RecipeYiQiDaQinNa>();
        ExtensionRecipeRegistry.Register<RecipeWuLiangQiHai>();
        ExtensionRecipeRegistry.Register<RecipeXiXi>();
        ExtensionRecipeRegistry.Register<RecipeHuAng>();
        ExtensionRecipeRegistry.Register<RecipeGuiHaiQiZong>();
        ExtensionRecipeRegistry.Register<RecipeShangQiBuJieXiaQi>();
        ExtensionRecipeRegistry.Register<RecipeSanQiGuiLai>();
        RefiningRestSite.Initialize();
        Events.RefinementEvents.Initialize();
        Ascension.Initialize();
        MarketRumors.Initialize();
        YellowMarket.Initialize();
        WildBHooks.Initialize();
        MarketPanel.Initialize();

        Logger.Info($"{ModId} v{Version} initialized (dir: {ModDirectory}).");
        CardSmokeCheck.ScheduleIfRequested();
    }
}
