using System.Runtime.CompilerServices;
using Godot;
using GZR_KZB.Cards;
using HarmonyLib;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Saves;

namespace GZR_KZB.Core;

using Aperture = Parent.Relics.AbstractKongQiaoRelic;
using Fetus = Parent.Relics.XianTaiGu;

internal static class RankVoiceBridge
{
    // No save flags or network actions. The native rank-nine aperture is a new
    // relic, while Sovereign Immortal Fetus Gu advances the same relic in place.
    private static readonly ConditionalWeakTable<Aperture, object> Played = new();
    private const int MaxBytes = 8 * 1024 * 1024;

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
            var harmony = new Harmony(Entry.ModId + ".RankVoice");
            HarmonyMethod Handler(string name) => new(typeof(RankVoiceBridge), name);
            harmony.Patch(play, prefix: Handler(nameof(AllowPlayback)));
            var victory = AccessTools.DeclaredMethod(typeof(Fetus), nameof(Fetus.AfterCombatVictory), [typeof(CombatRoom)]);
            if (victory?.ReturnType == typeof(Task))
                harmony.Patch(victory, prefix: Handler(nameof(BeforeVictory)), postfix: Handler(nameof(AfterVictory)));
        }
        catch (Exception ex)
        {
            Entry.Logger.Warn($"Rank-nine voice hook unavailable: {ex.Message}");
        }
    }

    private static bool AllowPlayback(Player __0, int __1) => __1 != 9 ||
        (ModSettingsPage.EnableRankNineVoice && !TryVitalVoice(__0));

    // The workshop's alternate route does not call PlayForRank. Never synthesize a
    // new rank event on load, while already rank nine, or for a different path.
    private static void BeforeVictory(Fetus __instance, out bool __state) =>
        __state = __instance is { Rank: 8, IsMelted: false };

    private static void AfterVictory(Fetus __instance, bool __state, ref Task __result)
    {
        if (__state) __result = AfterAdvance(__result, __instance);
    }

    private static async Task AfterAdvance(Task original, Fetus aperture)
    {
        await original;
        if (aperture.Rank == 9 && ModSettingsPage.EnableRankNineVoice && aperture.Owner is { } owner)
            TryVitalVoice(owner);
    }

    private static bool TryVitalVoice(Player player)
    {
        try
        {
            if (!LocalContext.IsMe(player) || player.GetRelic<Aperture>() is not { Rank: 9, IsMelted: false } aperture)
                return false;
            if (Played.TryGetValue(aperture, out _)) return true;
            // A resonance override and a secondary path do not change the player's Vital Gu.
            // Sha Gu already selects the same clip in the parent. Only extend its
            // selection to Hun Gu; never add a temporary Sha Gu to the deck.
            bool soul = player.Deck.Cards.Any(c => c is HunGu);
            if (!soul && !player.Deck.Cards.Any(c => c is AbstractBenMingGuCard &&
                GuZhenRenTagRules.HasEffectiveTag(c, GuZhenRenTags.LuDao))) return false;
            if (!PlayLocal(soul)) return false;
            Played.Add(aperture, new object());
            return true;
        }
        catch (Exception ex)
        {
            Entry.Logger.Warn($"Optional Vital Gu recitation skipped: {ex.GetType().Name}");
            return false;
        }
    }

    // Keep private recordings outside packaged assets. No downloads, including on load.
    internal static AudioStreamOggVorbis? LoadClip(string path)
    {
        if (!File.Exists(path)) return null;
        using var file = File.OpenRead(path);
        if (file.Length is < 64 or > MaxBytes) return null;
        var bytes = new byte[(int)file.Length];
        file.ReadExactly(bytes);
        if (!bytes.AsSpan().StartsWith("OggS"u8) || bytes.AsSpan(0, Math.Min(512, bytes.Length)).IndexOf("vorbis"u8) < 0)
            return null;
        var stream = AudioStreamOggVorbis.LoadFromBuffer(bytes);
        if (stream == null || stream.GetLength() is not (> 0 and <= 60))
        {
            stream?.Dispose();
            return null;
        }
        stream.Loop = false;
        return stream;
    }

    // Reference the active parent's mounted PCK; no copy or additional voice pack.
    internal static AudioStream? LoadSoulVoice() =>
        ResourceLoader.Load<AudioStream>($"res://{ParentMod.Id}/audio/sound/YouHunMoZun.ogg");

    private static bool PlayLocal(bool soul)
    {
        if (NRun.Instance is not { } run || !run.IsInsideTree()) return false;
        var clip = soul ? LoadSoulVoice() : LoadClip(Path.Combine(Entry.ModDirectory, "voices", "WuJiMoZun.ogg"));
        if (clip == null || clip.GetLength() <= 0) return false;
        var settings = SaveManager.Instance.SettingsSave;
        var volume = Math.Clamp(settings.VolumeMaster, 0f, 1f) * Math.Clamp(settings.VolumeSfx, 0f, 1f);
        if (volume <= 0)
        {
            if (!soul) clip.Dispose(); // The parent stream is cached and shared.
            return true; // Respect mute without falling through to the parent voice.
        }
        var audio = new AudioStreamPlayer
        {
            Stream = clip, VolumeLinear = volume, ProcessMode = Node.ProcessModeEnum.Always
        };
        bool started = false;
        try
        {
            audio.Finished += audio.QueueFree;
            run.AddChild(audio);
            audio.Play();
            started = audio.Playing;
            return started;
        }
        finally
        {
            if (!started) audio.QueueFree();
        }
    }
}
