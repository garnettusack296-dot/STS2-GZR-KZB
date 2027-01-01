using GZR_KZB.Cards;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;

namespace GZR_KZB.Core;

internal static class RefiningWaiver
{
    internal static void Initialize()
    {
#if !MY_GUZHENREN
        // Kai already checks the cost with its own waiver suppressed.
        try
        {
            var after = AccessTools.DeclaredMethod(typeof(Parent.Relics.AbstractKongQiaoRelic),
                nameof(Parent.Relics.AbstractKongQiaoRelic.AfterCardPlayed), [typeof(PlayerChoiceContext), typeof(CardPlay)]);
            if (after is not { IsStatic: false } || after.ReturnType != typeof(Task))
            {
                Entry.Logger.Warn("Aperture waiver hook changed; keeping the parent rules.");
                return;
            }
            new Harmony(Entry.ModId + ".RefiningWaiver").Patch(after,
                prefix: new HarmonyMethod(typeof(RefiningWaiver), nameof(KeepWaiver)));
        }
        catch (Exception ex)
        {
            Entry.Logger.Warn($"Aperture waiver hook unavailable: {ex.Message}");
        }
#endif
    }

#if !MY_GUZHENREN
    // The original relic only spends the charge and flashes in this callback.
    // Do not use GetResolved(): the waiver itself makes positive costs look free.
    private static bool KeepWaiver(Parent.Relics.AbstractKongQiaoRelic __instance, CardPlay __1, ref Task __result)
    {
        if (__1.Card is not GuZhenRenCardTemplate card ||
            card is not (RefiningCard or ShengLianGu or DiLiGu or ShaKengGu or ShiQiaoGu or StartPit or GuZhuGu or StartBamboo or TongPiGu or
                StartFortune or HongYunGu or DiZangHuaGu or DouShuaiHua or TianYuanBaoHuangLian or
                QiXiangJiuChong or StartBrew or JiuChong or ChaGu or GuangYuanGu or
                XiaoJiaZiQiGu or QiCard or
                XiWangGu or StartRelic or QingTongSheLiGu or ChiTieSheLiGu) ||
            __1.IsAutoPlay || !__1.IsFirstInSeries || __1.PlayCount != 1 || card.IsClone || card.IsDupe ||
            __instance.Rank is < 2 or > 5 || card.Rank < 1 || card.Rank >= __instance.Rank ||
            card.Owner != __1.Player || __instance.Owner != __1.Player || __1.Resources.EnergySpent != 0 ||
            card.EnergyCost.CostsX || card.EnergyCost.Canonical != 0 || card.EnergyCost.GetWithModifiers(CostModifiers.Local) != 0)
            return true;

        __result = Task.CompletedTask;
        return false;
    }
#endif
}
