using System.Runtime.CompilerServices;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Multiplayer.Replay;
using MegaCrit.Sts2.Core.Runs;

namespace GZR_KZB.Core;

internal static class DukeLifeRule
{
    // Tag the index so a replay made before the setting existed never consumes a
    // different player's selection. The replay viewer need not be the host.
    private const int Off = 0x475A5200, On = Off + 1;
    private sealed record Decision(ulong Owner, uint Id, bool Enabled);
    private static readonly ConditionalWeakTable<PlayerChoiceSynchronizer, Queue<Decision>> Replays = new();

    internal static void Initialize()
    {
        try
        {
            new Harmony(Entry.ModId + ".StealLifeReplay").Patch(
                AccessTools.DeclaredMethod(typeof(RunManager), nameof(RunManager.SetUpReplay),
                    [typeof(RunState), typeof(CombatReplay), typeof(ulong)]),
                postfix: new HarmonyMethod(typeof(DukeLifeRule), nameof(AfterReplaySetup)));
        }
        catch (Exception ex) { Entry.Logger.Warn($"Steal Life replay support unavailable: {ex.Message}"); }
    }

    private static void AfterReplaySetup(RunManager __instance, CombatReplay replay) =>
        Remember(__instance.PlayerChoiceSynchronizer, replay.events);

    internal static void Remember(PlayerChoiceSynchronizer sync, IEnumerable<CombatReplayEvent> events)
    {
        var decisions = new Queue<Decision>();
        foreach (var e in events)
            if (e.playerId is ulong owner && e.choiceId is uint id &&
                e.playerChoiceResult?.indexes is [int value] && value is On or Off)
                decisions.Enqueue(new Decision(owner, id, value == On));
        if (decisions.Count != 0) Replays.AddOrUpdate(sync, decisions);
    }

    internal static async Task<bool?> Enabled(Player caster)
    {
        var manager = RunManager.Instance;
        var net = manager.NetService;
        if (net.Type == NetGameType.Singleplayer && !manager.CombatReplayWriter.IsRecordingReplay)
            return ModSettingsPage.EnableStealLifeDuke();
        try
        {
            var host = net.IsConnected && net is INetClientGameService client ? client.NetClient?.HostNetId : null;
            return await Resolve(caster, net, manager.PlayerChoiceSynchronizer, host);
        }
        catch (Exception ex) when (ex is OperationCanceledException or TimeoutException or InvalidOperationException)
        {
            Entry.Logger.Warn($"Steal Life cancelled before spending a charge: {ex.Message}");
            return null;
        }
    }

    internal static async Task<bool> Resolve(Player caster, INetGameService net, PlayerChoiceSynchronizer sync, ulong? hostId)
    {
        var players = caster.RunState.Players;
        if (net.Type == NetGameType.Replay)
        {
            // No transport on replay. Reserve the same id for subsequent choices/checksums.
            if (!Replays.TryGetValue(sync, out var decisions) || !decisions.TryDequeue(out var recorded)) return true;
            if (sync.ReserveChoiceId(players.Single(p => p.NetId == recorded.Owner)) != recorded.Id)
                throw new InvalidOperationException("Steal Life replay choice out of order.");
            return recorded.Enabled;
        }

        var host = net.Type switch
        {
            NetGameType.Singleplayer => caster,
            NetGameType.Host => players.FirstOrDefault(p => p.NetId == net.NetId),
            NetGameType.Client => players.FirstOrDefault(p => p.NetId == hostId),
            _ => null
        };
        if (host == null || !net.IsConnected) throw new OperationCanceledException("Steal Life host unavailable.");

        // All peers reserve the host's slot inside the same card action. This is
        // automatic input: do not pause the caster or open an interactive choice.
        var id = sync.ReserveChoiceId(host);
        if (net.Type != NetGameType.Client)
        {
            bool enabled = ModSettingsPage.EnableStealLifeDuke();
            sync.SyncLocalChoice(host, id, PlayerChoiceResult.FromIndex(enabled ? On : Off));
            return enabled;
        }

        // A dropped connection must not leave an orphaned card action or make
        // the client guess a rule from its own settings. No charge was spent yet.
        using var lost = new CancellationTokenSource();
        void Disconnected(NetErrorInfo _) => lost.Cancel();
        net.Disconnected += Disconnected;
        try
        {
            var choice = await sync.WaitForRemoteChoice(host, id).WaitAsync(TimeSpan.FromSeconds(30), lost.Token);
            return choice.AsIndexOrNull() switch
            {
                On => true, Off => false,
                _ => throw new InvalidOperationException("Invalid Steal Life host choice.")
            };
        }
        finally { net.Disconnected -= Disconnected; }
    }
}
