using System.Reflection;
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
    private static Func<List<CardModel>>? _nativePool;

    public static void Initialize()
    {
        if (_initialized)
        {
            return;
        }

        _initialized = true;
        var coordinatorType = ParentMod.FindType("Systems.BenMingGuSelectionCoordinator");
        if (coordinatorType == null)
        {
            Entry.Logger.Warn("BenMingGuBridge: BenMingGuSelectionCoordinator not found.");
            return;
        }

        var harmony = new Harmony($"{Entry.ModId}.BenMingGuBridge");
        OpeningDeckBridge.Initialize(coordinatorType);

        // Kai exposes the same pool to both the initial draft and the reroll.
        // The original parent builds its seven choices inline in GetChoices.
        var pool = coordinatorType.GetMethod("GetInitialPool", BindingFlags.Static | BindingFlags.NonPublic, Type.EmptyTypes);
        if (pool?.ReturnType == typeof(List<CardModel>))
            _nativePool = pool.CreateDelegate<Func<List<CardModel>>>();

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
        if (player.Character is not FangYuanCharacter) return;
        var rng = new Rng(player.RunState.Rng.Seed, $"guzhenren_ben_ming_gu_ext_{player.NetId}");
        // Never let machine-local preferences affect a multiplayer draft.
        var preferred = player.RunState.Players.Count == 1 ? ModSettingsPage.PreferredTag() : null;
        __result = Draft(rng, preferred);
    }

    internal static List<CardModel> Draft(Rng rng, CardTag? preferred)
    {
        List<CardModel> native = _nativePool?.Invoke() ??
        [
            ModelDb.Card<BianXing>(),
            ModelDb.Card<HuoGu>(),
            ModelDb.Card<LiLiangGu>(),
            ModelDb.Card<RenGu>(),
            ModelDb.Card<ShaGu>(),
            ModelDb.Card<XinXue>(),
            ModelDb.Card<ZhiHuiGu>()
        ];
        // Do not shuffle the parent's list or admit the same ID twice.
        var all = native.Concat([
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
            ModelDb.Card<XiWangGu>(),
            ModelDb.Card<HunGu>(),
            ModelDb.Card<XiaoJiaZiQiGu>(),
            ModelDb.Card<ShengLianGu>(),
#if !MY_GUZHENREN
            ModelDb.Card<YuLangGu>(),
#endif
        ]).DistinctBy(card => card.Id).ToList();

        all.StableShuffle(rng);
        if (preferred is { } tag)
        {
            int index = tag == ExpansionDaoTags.LianDao
                ? all.FindIndex(card => card is ShengLianGu)
                : all.FindIndex(card => GuZhenRenTagRules.HasEffectiveTag(card, tag));
            // Preserve an already valid roll, otherwise keep the first two random picks.
            if (index >= 3) (all[2], all[index]) = (all[index], all[2]);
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
