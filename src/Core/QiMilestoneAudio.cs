using Godot;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;

namespace GZR_KZB.Core;

internal static class QiMilestoneAudio
{
#if COMBAT_CHECK
    internal static int Requests { get; private set; }
#endif

    internal static void OnPickup(Player player)
    {
        try
        {
            if (!LocalContext.IsMe(player) || RunManager.Instance.NetService?.Type == NetGameType.Replay) return;
#if COMBAT_CHECK
            // Never play a real clip in an automated combat.
            Requests++;
            return;
#else
            if (NRun.Instance is not { } run || !run.IsInsideTree()) return;
            var settings = SaveManager.Instance.SettingsSave;
            float volume = Gain(settings.VolumeMaster, settings.VolumeSfx);
            if (volume <= 0) return;
            // User clips are local only and separate from the distributable assets.
            var clip = LoadClip(Path.Combine(Entry.ModDirectory, "voices", "TwoMillionQi.mp3"));
            if (clip == null) return;
            Start(run, clip, volume);
#endif
        }
        catch (Exception ex)
        {
            // A local audio problem must not interrupt the synced relic grant.
            Entry.Logger.Warn($"TwoMillionQi audio skipped: {ex.Message}");
        }
    }

    internal static float Gain(float master, float sfx) => Math.Clamp(master, 0f, 1f) * Math.Clamp(sfx, 0f, 1f);

    internal static AudioStreamMP3? LoadClip(string path)
    {
        if (!File.Exists(path)) return null;
        using var file = File.OpenRead(path);
        if (file.Length is < 64 or > 8 * 1024 * 1024) return null;
        var buffer = new byte[(int)file.Length];
        file.ReadExactly(buffer);
        if (!buffer.AsSpan().StartsWith("ID3"u8) && !(buffer[0] == 0xff && (buffer[1] & 0xe0) == 0xe0)) return null;
        var stream = AudioStreamMP3.LoadFromBuffer(buffer);
        if (stream == null || stream.GetLength() <= 0)
        {
            stream?.Dispose();
            return null;
        }
        stream.Loop = false;
        return stream;
    }

    // Survive room transitions, but never outlive the run or block the turn.
    internal static AudioStreamPlayer Start(Node host, AudioStream stream, float volume)
    {
        var sound = new AudioStreamPlayer { Stream = stream, VolumeLinear = volume };
        try
        {
            sound.Finished += sound.QueueFree;
            host.AddChild(sound);
            sound.Play();
            if (!sound.Playing) sound.QueueFree();
            return sound;
        }
        catch
        {
            sound.QueueFree();
            throw;
        }
    }
}
