#if COMBAT_CHECK
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.Multiplayer.Messages.Lobby;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using MegaCrit.Sts2.Core.Runs;

namespace GZR_KZB.Core;

// Exercise both halves of the actual wire format. JSON and a direct in-memory
// sync do not cover property IDs, packet field widths or loss on peer rebuild.
internal static class PartyWireCheck
{
    private static T Transfer<T>(T data) where T : IPacketSerializable, new()
    {
        var writer = new PacketWriter();
        writer.Write(data);
        var reader = new PacketReader();
        reader.Reset(writer.Buffer[..writer.BytePosition]);
        var received = reader.Read<T>();
        if (reader.BitPosition != writer.BitPosition)
            throw new InvalidOperationException(typeof(T).Name + " packet length changed on receipt");
        return received;
    }

    internal static void RebuildRemote(RunState run, ulong viewer)
    {
        foreach (var remote in run.Players.Where(p => p.NetId != viewer))
            remote.SyncWithSerializedPlayer(Transfer(remote.ToSerializable()));
    }

    internal static void CheckRejoin(RunState run)
    {
        var manager = RunManager.Instance;
        var state = NetFullCombatState.FromRun(run, null);
        var reply = Transfer(new ClientRejoinResponseMessage { serializableRun = manager.ToSave(null), combatState = state });
        if (reply.combatState == null || manager.ChecksumTracker.GenerateChecksum(state) !=
            manager.ChecksumTracker.GenerateChecksum(reply.combatState))
            throw new InvalidOperationException("Rejoin packet changed combat state");
        var loaded = RunState.FromSerializable(reply.serializableRun);
        if (loaded.CurrentActIndex != 3 || loaded.Acts.Count != 4 || loaded.Act.BossEncounter is not Parent.Encounters.LongGongEncounter ||
            !loaded.Players.Select(p => p.NetId).SequenceEqual(run.Players.Select(p => p.NetId)) ||
            loaded.Players.Any(p => p.Character is not FangYuanCharacter) ||
            OpeningDeckCheck.StreamState(loaded) != OpeningDeckCheck.StreamState(run))
            throw new InvalidOperationException("Rejoin packet lost fourth act, characters or RNG");
        Godot.GD.Print("[PartyRejoin] four acts, Long Gong, both characters, full combat packet and RNG passed");
    }

    // This overload only measures a snapshot; it never increments the tracker
    // sequence or sends any messages. Also compare streams omitted by the game.
    internal static string Snapshot(RunState run) =>
        RunManager.Instance.ChecksumTracker.GenerateChecksum(NetFullCombatState.FromRun(run, null)) +
        ":" + OpeningDeckCheck.StreamState(run);
}
#endif
