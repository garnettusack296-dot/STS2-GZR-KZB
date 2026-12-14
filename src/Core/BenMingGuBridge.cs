using System.Reflection;
using GuZhenRen.Cards;
using GuZhenRen.Tags;
using GZR_KZB.Cards;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Extensions;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Random;

namespace GZR_KZB.Core;

/// <summary>
/// Extend both the opening draft and the workshop's managed-selection validation.
/// </summary>
public static class BenMingGuBridge
{
    private static bool _initialized;

    public static void Initialize()
    {
        if (_initialized)
        {
            return;
        }

        _initialized = true;
        var coordinatorType = typeof(AbstractBenMingGuCard).Assembly.GetType("GuZhenRen.Systems.BenMingGuSelectionCoordinator");
        if (coordinatorType == null)
        {
            Entry.Logger.Warn("BenMingGuBridge: BenMingGuSelectionCoordinator not found.");
            return;
        }

        var harmony = new Harmony($"{Entry.ModId}.BenMingGuBridge");

        var getChoices = coordinatorType.GetMethod("GetChoices", BindingFlags.Static | BindingFlags.NonPublic);
        if (getChoices != null)
        {
            harmony.Patch(
                getChoices,
                postfix: new HarmonyMethod(typeof(BenMingGuBridge), nameof(GetChoicesPostfix)));
        }

        var isInitialChoice = coordinatorType.GetMethod("IsInitialChoice", BindingFlags.Static | BindingFlags.NonPublic);
        if (isInitialChoice != null)
        {
            harmony.Patch(
                isInitialChoice,
                postfix: new HarmonyMethod(typeof(BenMingGuBridge), nameof(IsInitialChoicePostfix)));
        }
    }

    private static void GetChoicesPostfix(Player player, ref List<CardModel> __result)
    {
        var rng = new Rng(player.RunState.Rng.Seed, $"guzhenren_ben_ming_gu_ext_{player.NetId}");
        // Never let machine-local preferences affect a multiplayer draft.
        var preferred = player.RunState.Players.Count == 1 ? ModSettingsPage.PreferredTag() : null;
        __result = Draft(rng, preferred);
    }

    internal static List<CardModel> Draft(Rng rng, CardTag? preferred)
    {
        var all = new List<CardModel>
        {
            ModelDb.Card<BianXing>(),
            ModelDb.Card<HuoGu>(),
            ModelDb.Card<LiLiangGu>(),
            ModelDb.Card<RenGu>(),
            ModelDb.Card<ShaGu>(),
            ModelDb.Card<XinXue>(),
            ModelDb.Card<ZhiHuiGu>(),
            ModelDb.Card<GuangYinGu>(),
            ModelDb.Card<FengRenGu>(),
            ModelDb.Card<GuangYuanGu>(),
            ModelDb.Card<GuRouTuanYuanGu>(),
            ModelDb.Card<DianJinGu>(),
            ModelDb.Card<GongPingGu>(),
            ModelDb.Card<TianYuanBaoHuangLian>(),
            ModelDb.Card<QiXiangJiuChong>(),
            ModelDb.Card<DiLiGu>(),
            ModelDb.Card<QieXiGu>(),
            ModelDb.Card<HongYunGu>(),
            ModelDb.Card<XiWangGu>()
        };

        all.StableShuffle(rng);
        if (preferred is { } tag)
        {
            int index = all.FindIndex(card => GuZhenRenTagRules.HasEffectiveTag(card, tag));
            // Preserve an already valid roll, otherwise keep the first two random picks.
            if (index >= 3) all[2] = all[index];
        }
        return all.Take(3).ToList();
    }

    private static void IsInitialChoicePostfix(CardModel? card, ref bool __result)
    {
        if (card is GuangYinGu or PathVitalGu)
        {
            __result = true;
        }
    }
}
