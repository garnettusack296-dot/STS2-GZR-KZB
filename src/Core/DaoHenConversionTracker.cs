using System.Collections.Concurrent;
using GuZhenRen.Powers;
using GZR_KZB.Core;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Models;
using STS2RitsuLib;
using STS2RitsuLib.Patching.Core;
using STS2RitsuLib.Patching.Models;

namespace GZR_KZB.Core;

/// <summary>
/// Tracks DaoHen conversion counts (this turn & this combat) per creature,
/// and raises an async callback whenever GuZhenRen triggers ZhuanYiPower.TriggerConversion.
/// </summary>
public static class DaoHenConversionTracker
{
    private static readonly ConcurrentDictionary<Creature, int> TurnConversions = new();
    private static readonly ConcurrentDictionary<Creature, int> CombatConversions = new();
    private static readonly List<IDisposable> LifecycleSubscriptions = [];
    private static readonly List<Func<Creature, int, int, Task>> ConversionListeners = [];
    private static bool _initialized;

    public static void Initialize()
    {
        if (_initialized)
        {
            return;
        }

        _initialized = true;

        var patcher = RitsuLibFramework.CreatePatcher(Entry.ModId, "daohen-conversion-tracker");
        patcher.RegisterPatch<ZhuanYiConversionTrackPatch>();
        patcher.PatchAll();

        LifecycleSubscriptions.Add(RitsuLibFramework.SubscribeLifecycle<CombatStartingEvent>(
            static _ => ResetAll(),
            replayCurrentState: false));

        LifecycleSubscriptions.Add(RitsuLibFramework.SubscribeLifecycle<CombatEndedEvent>(
            static _ => ResetAll(),
            replayCurrentState: false));

        LifecycleSubscriptions.Add(RitsuLibFramework.SubscribeLifecycle<SideTurnStartedEvent>(
            static evt =>
            {
                if (evt.Side == CombatSide.Player)
                {
                    TurnConversions.Clear();
                }
            },
            replayCurrentState: false));

        Entry.Logger.Info("DaoHenConversionTracker initialized.");
    }

    public static void RegisterListener(Func<Creature, int, int, Task> listener)
    {
        if (!ConversionListeners.Contains(listener))
        {
            ConversionListeners.Add(listener);
        }
    }

    public static int GetConversionsThisTurn(Creature? creature) =>
        creature is not null && TurnConversions.TryGetValue(creature, out var count) ? count : 0;

    public static int GetConversionsThisCombat(Creature? creature) =>
        creature is not null && CombatConversions.TryGetValue(creature, out var count) ? count : 0;

    public static bool HasConvertedThisTurn(Creature? creature) =>
        GetConversionsThisTurn(creature) > 0;

    internal static async Task OnConversionTriggeredAsync(Creature owner)
    {
        var turnCount = TurnConversions.AddOrUpdate(owner, 1, static (_, old) => old + 1);
        var combatCount = CombatConversions.AddOrUpdate(owner, 1, static (_, old) => old + 1);

        foreach (var listener in ConversionListeners.ToArray())
        {
            try
            {
                await listener(owner, turnCount, combatCount);
            }
            catch (Exception ex)
            {
                Entry.Logger.Warn($"DaoHenConversionTracker listener error: {ex.Message}");
            }
        }
    }

    private static void ResetAll()
    {
        TurnConversions.Clear();
        CombatConversions.Clear();
    }
}

internal sealed class ZhuanYiConversionTrackPatch : IPatchMethod
{
    public static string PatchId => "gzr_kzb_track_zhuanyi_conversion";
    public static string Description => "Track DaoHen conversions via GuZhenRen ZhuanYiPower.TriggerConversion";
    public static bool IsCritical => false;

    public static ModPatchTarget[] GetTargets() =>
    [
        new(
            typeof(ZhuanYiPower),
            nameof(ZhuanYiPower.TriggerConversion),
            [typeof(Creature), typeof(Creature), typeof(CardModel)])
    ];

    public static void Postfix(Creature owner, ref Task __result)
    {
        __result = ChainAsync(__result, owner);
    }

    private static async Task ChainAsync(Task original, Creature owner)
    {
        if (original is not null)
        {
            await original;
        }

        await DaoHenConversionTracker.OnConversionTriggeredAsync(owner);
    }
}
