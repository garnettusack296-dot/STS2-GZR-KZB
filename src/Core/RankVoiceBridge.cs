using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Players;

namespace GZR_KZB.Core;

internal static class RankVoiceBridge
{
    internal static void Initialize()
    {
        try
        {
            var play = ParentMod.FindType("Systems.ApertureVoiceSystem")?.GetMethod(
                "PlayForRank", [typeof(Player), typeof(int)]);
            if (play is not { IsStatic: true } || play.ReturnType != typeof(void))
            {
                Entry.Logger.Warn("Rank-nine voice hook unavailable; keeping the parent audio settings.");
                return;
            }
            new Harmony(Entry.ModId + ".RankVoice").Patch(play,
                prefix: new HarmonyMethod(typeof(RankVoiceBridge), nameof(AllowPlayback)));
        }
        catch (Exception ex)
        {
            Entry.Logger.Warn($"Rank-nine voice hook unavailable: {ex.Message}");
        }
    }

    // Both parent mods choose the poem here, after the rank change. Leave all other ranks alone.
    private static bool AllowPlayback(int __1) => __1 != 9 || ModSettingsPage.EnableRankNineVoice;
}
