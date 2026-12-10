using System.Reflection;
using GuZhenRen.Cards;
using GZR_KZB.Cards;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Extensions;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Random;

namespace GZR_KZB.Core;

/// <summary>
/// Harmony bridge that adds GZR_KZB's Vital Gu (e.g. GuangYinGu) into GuZhenRen's hardcoded
/// opening BenMingGuSelectionCoordinator (GetChoices + IsInitialChoice).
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
        var all = new List<CardModel>
        {
            ModelDb.Card<BianXing>(),
            ModelDb.Card<HuoGu>(),
            ModelDb.Card<LiLiangGu>(),
            ModelDb.Card<RenGu>(),
            ModelDb.Card<ShaGu>(),
            ModelDb.Card<XinXue>(),
            ModelDb.Card<ZhiHuiGu>(),
            ModelDb.Card<GuangYinGu>()
        };

        var rng = new Rng(player.RunState.Rng.Seed, $"guzhenren_ben_ming_gu_ext_{player.NetId}");
        all.StableShuffle(rng);
        __result = all.Take(3).ToList();
    }

    private static void IsInitialChoicePostfix(CardModel? card, ref bool __result)
    {
        if (card is GuangYinGu)
        {
            __result = true;
        }
    }
}
