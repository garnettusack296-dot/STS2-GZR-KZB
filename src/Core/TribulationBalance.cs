using System.Runtime.CompilerServices;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;

namespace GZR_KZB.Core;

// Keep the parent in charge of RNG, encoded IDs, targets, rank progression and rewards.
// Only effects created by this particular application get a mark, not every Slow in the game.
internal static class TribulationBalance
{
    private sealed class Mark(Creature source)
    {
        internal readonly Creature Source = source;
        internal int MudRound = -1;
    }

    private static readonly ConditionalWeakTable<PowerModel, Mark> Marks = new();
    internal static bool IsTrialEffect(PowerModel power) => Marks.TryGetValue(power, out _);
    private static readonly Dictionary<TribulationType, string> Personal = new()
    {
        [TribulationType.Earthly] = "DI_ZAI_ZHUO_SHANG",
        [TribulationType.Heavenly] = "TIAN_JIE_HUAN_MAN",
        [TribulationType.Grand] = "HAO_JIE_XU_KONG"
    };

    // An enemy can store only one applier for a given non-instanced power. Never let
    // two players share that counter. Also keep clocks away from tank / thorns rolls.
    private static bool Shared(string id) => id is "DI_ZAI_ZI_AI" or "DI_ZAI_SHUI_MU_TIAN_HUA_GU"
        or "DI_ZAI_HUN_BAO_GU" or "TIAN_JIE_TIE_BI" or "TIAN_JIE_SI_QI_JIANG_ZHI" or "TIAN_JIE_MU_MEI_GU"
        or "TIAN_JIE_CAO_MANG" or "HAO_JIE_SONG_ZHEN" or "HAO_JIE_GUI_GUA_YI";

    private static readonly Dictionary<string, Type> Effects = new()
    {
        ["DI_ZAI_CHI_TONG_HUO_YI"] = typeof(ChiTongHuoYiPower), ["DI_ZAI_HUO_XI_NI"] = typeof(HuoXiNiPower),
        ["DI_ZAI_LANG_JING"] = typeof(LangJingPower), ["DI_ZAI_HUN_BAO_GU"] = typeof(HunBaoGuPower),
        ["TIAN_JIE_HUAN_MAN"] = typeof(SlowPower), ["TIAN_JIE_ZHENG_CHANG"] = typeof(ZhengChangPower),
        ["TIAN_JIE_SI_QI_JIANG_ZHI"] = typeof(SiQiJiangZhiPower), ["TIAN_JIE_MU_MEI_GU"] = typeof(MuMeiGuPower),
        ["TIAN_JIE_HONG_LEI_GU"] = typeof(HongLeiGuPower), ["TIAN_JIE_XIAO_JIA_ZI_QI"] = typeof(XiaoJiaZiQiPower),
        ["HAO_JIE_GUAN"] = typeof(GuanPower), ["HAO_JIE_SONG_ZHEN"] = typeof(SongZhenPower),
        ["HAO_JIE_YING_SHENG_CHONG"] = typeof(YingShengChongPower), ["HAO_JIE_DA_JIA_ZHI_QI"] = typeof(DaJiaZhiQiPower)
    };
    internal static IReadOnlyList<TribulationDefinition> Pool { get; private set; } = [];
    internal static bool Active { get; private set; }

    internal static void Initialize()
    {
        TribulationImprint.Initialize();
        var harmony = new Harmony(Entry.ModId + ".Tribulations");
        HarmonyMethod Handler(string name) => new(typeof(TribulationBalance), name);
        void Before<T>(string method, string handler) where T : PowerModel
        {
            var target = AccessTools.DeclaredMethod(typeof(T), method);
            if (target?.ReturnType != typeof(Task)) throw new MissingMethodException(typeof(T).Name, method);
            harmony.Patch(target, prefix: Handler(handler));
        }
        try
        {
            Pool = AccessTools.DeclaredField(typeof(TribulationSystem), "Definitions")?.GetValue(null)
                as IReadOnlyList<TribulationDefinition> ?? throw new MissingFieldException("Tribulation definitions");
            if (Personal.Any(pair => !Pool.Any(d => d.Type == pair.Key && d.Id == pair.Value)) ||
                Effects.Keys.Any(id => !Pool.Any(d => d.Id == id))) throw new InvalidOperationException("Unknown tribulation pool");
            harmony.Patch(AccessTools.DeclaredMethod(typeof(TribulationSystem), nameof(TribulationSystem.Select),
                [typeof(TribulationType), typeof(Player)]), postfix: Handler(nameof(ProtectParty)));
            harmony.Patch(AccessTools.DeclaredMethod(typeof(PlayerTribulationPower), nameof(PowerModel.AfterApplied)),
                prefix: Handler(nameof(Snapshot)), postfix: Handler(nameof(AfterOpening)));
            Before<SlowPower>(nameof(PowerModel.AfterCardPlayed), nameof(CountPlay));
            Before<XiaoJiaZiQiPower>(nameof(PowerModel.AfterCardPlayed), nameof(CountPlay));
            Before<DaJiaZhiQiPower>(nameof(PowerModel.AfterCardPlayed), nameof(CountPlay));
            Before<GuanPower>(nameof(PowerModel.AfterDamageReceived), nameof(CountDamage));
            Before<LangJingPower>(nameof(PowerModel.AfterDamageReceived), nameof(CountDamage));
            harmony.Patch(AccessTools.DeclaredMethod(typeof(LangJingPower), nameof(PowerModel.ModifyDamageAdditive)),
                prefix: Handler(nameof(PersonalReduction)));
            Before<HuoXiNiPower>(nameof(PowerModel.AfterDamageGiven), nameof(Mud));
            Before<MuMeiGuPower>(nameof(PowerModel.AfterSideTurnEnd), nameof(Regenerate));
            Before<YingShengChongPower>(nameof(PowerModel.BeforeCardPlayed), nameof(ManualOnly));
            Before<ChiTongHuoYiPower>(nameof(PowerModel.AfterSideTurnStart), nameof(NoTransfer));
            Before<HongLeiGuPower>(nameof(PowerModel.AfterSideTurnStart), nameof(NoTransfer));
            Before<SiQiJiangZhiPower>(nameof(PowerModel.AfterSideTurnStart), nameof(NoTransfer));
            Before<ZhengChangPower>(nameof(PowerModel.AfterSideTurnEnd), nameof(NoTransfer));
            Before<XiaoJiaZiQiPower>(nameof(PowerModel.AfterSideTurnEnd), nameof(NoTransfer));

            // Some parent classes override Description; some, including vanilla Slow, inherit it.
            foreach (var type in Effects.Values.Append(typeof(PowerModel)).Distinct())
                if (AccessTools.DeclaredPropertyGetter(type, nameof(PowerModel.Description)) is { } getter)
                    harmony.Patch(getter, postfix: Handler(nameof(Describe)));
            harmony.Patch(AccessTools.PropertyGetter(typeof(PowerModel), nameof(PowerModel.SmartDescription)),
                postfix: Handler(nameof(Describe)));
            Active = true;
        }
        catch (Exception ex)
        {
            harmony.UnpatchAll(harmony.Id);
            Entry.Logger.Warn($"[Tribulations] Keeping original rules: {ex.Message}");
        }
    }

    private static void ProtectParty(Player __1, ref TribulationDefinition __result)
    {
        if (__1.Creature.CombatState is not { Players.Count: > 1 } combat || !Personal.ContainsKey(__result.Type)) return;
        foreach (var ally in combat.Players)
        {
            if (ally == __1 || ally.Creature.GetPower<PlayerTribulationPower>() is not { } trial ||
                !TribulationSystem.TryDecodeDefinition(trial.Amount, out var previous)) continue;
            var next = ResolveConflict(previous, __result);
            if (next == __result) continue;
            __result = next;
            break;
        }
    }

    internal static TribulationDefinition ResolveConflict(TribulationDefinition prior, TribulationDefinition roll)
    {
        if (!Personal.TryGetValue(roll.Type, out var fallback) || roll.Id == fallback ||
            (roll.Id != prior.Id && !(Shared(prior.Id) && Shared(roll.Id)))) return roll;
        // Return the original registered object: EncodeDefinition rejects synthetic entries.
        return Pool.Single(d => d.Id == fallback && d.Type == roll.Type);
    }

    private static IEnumerable<PowerModel> Candidates(Creature owner, Type type) =>
        (owner.CombatState?.Enemies.SelectMany(e => e.Powers) ?? []).Concat(owner.Powers)
            .Where(p => p.GetType() == type && p.Applier == owner);

    private static void Snapshot(PlayerTribulationPower __instance, out (Type? Type, PowerModel[]? Old) __state)
    {
        __state = default;
        if (TribulationSystem.TryDecodeDefinition(__instance.Amount, out var d) && Effects.TryGetValue(d.Id, out var type))
            __state = (type, Candidates(__instance.Owner, type).ToArray());
    }

    private static void AfterOpening(PlayerTribulationPower __instance, (Type? Type, PowerModel[]? Old) __state, ref Task __result)
    {
        if (__state.Type != null) __result = MarkNew(__result, __instance.Owner, __state.Type, __state.Old!);
    }

    private static async Task MarkNew(Task original, Creature owner, Type type, PowerModel[] old)
    {
        await original;
        foreach (var p in Candidates(owner, type).ToArray())
        {
            if (old.Any(q => ReferenceEquals(p, q)) || !Marks.TryAdd(p, new Mark(owner))) continue;
            // Change only known opening amounts. Negative SiQi is the special Vantom rule.
            var amount = p switch
            {
                HunBaoGuPower => p.Amount switch { 20 => 12, 14 => 9, 10 => 7, 8 => 5, _ => p.Amount },
                SiQiJiangZhiPower { Amount: 6 } => 8,
                SongZhenPower { Amount: 2 } => 1,
                _ => p.Amount
            };
            if (amount != p.Amount) p.SetAmount(amount);
        }
    }

    private static bool Skip(ref Task result) { result = Task.CompletedTask; return false; }

    private static bool CountPlay(PowerModel __instance, CardPlay cardPlay, ref Task __result)
    {
        if (!Marks.TryGetValue(__instance, out var mark)) return true;
        // Card.Owner can change during play. Use the actor recorded by the game.
        if (cardPlay.Player.Creature != mark.Source || !mark.Source.IsAlive) return Skip(ref __result);
        return (__instance is SlowPower ? __instance.DisplayAmount < 60 : __instance.Amount < 15) || Skip(ref __result);
    }

    private static bool FromOwner(Mark mark, Creature? dealer, CardModel? card) =>
        (dealer?.Player ?? dealer?.PetOwner ?? card?.Owner) == mark.Source.Player;

    private static bool CountDamage(PowerModel __instance, Creature? dealer, CardModel? cardSource, ref Task __result)
    {
        if (!Marks.TryGetValue(__instance, out var mark)) return true;
        if (__instance is LangJingPower { DisplayAmount: >= 3 }) return Skip(ref __result);
        return mark.Source.CombatState?.Players.Count == 1 || FromOwner(mark, dealer, cardSource) || Skip(ref __result);
    }

    private static bool PersonalReduction(LangJingPower __instance, Creature? dealer, CardModel? cardSource, ref decimal __result)
    {
        if (!Marks.TryGetValue(__instance, out var mark) || mark.Source.CombatState?.Players.Count == 1 ||
            FromOwner(mark, dealer, cardSource)) return true;
        __result = 0;
        return false;
    }

    private static bool Mud(HuoXiNiPower __instance, Creature? dealer, DamageResult result, ValueProp props,
        Creature target, ref Task __result)
    {
        if (!Marks.TryGetValue(__instance, out var mark) || dealer != __instance.Owner ||
            result.TotalDamage <= 0 || !props.IsPoweredAttack() || dealer.CombatState is not { } combat) return true;
        if (target != mark.Source || mark.MudRound == combat.RoundNumber) return Skip(ref __result);
        mark.MudRound = combat.RoundNumber;
        return true;
    }

    private static bool Regenerate(MuMeiGuPower __instance, CombatSide side, IEnumerable<Creature> participants, ref Task __result)
    {
        if (!Marks.TryGetValue(__instance, out _)) return true;
        var enemy = __instance.Owner;
        if (side != CombatSide.Enemy || !enemy.IsAlive || !participants.Contains(enemy) || enemy.CurrentHp >= enemy.MaxHp)
            return Skip(ref __result);
        __result = CreatureCmd.Heal(enemy, decimal.Ceiling((enemy.MaxHp - enemy.CurrentHp) * 0.5m));
        return false;
    }

    private static bool ManualOnly(YingShengChongPower __instance, CardPlay cardPlay, ref Task __result) =>
        !cardPlay.IsAutoPlay || !Marks.TryGetValue(__instance, out _) || Skip(ref __result);

    // Parent otherwise retargets the first living player, including lethal countdowns.
    private static bool NoTransfer(PowerModel __instance, ref Task __result)
    {
        if (!Marks.TryGetValue(__instance, out var mark) || mark.Source.IsAlive) return true;
        __result = PowerCmd.Remove(__instance);
        return false;
    }

    private static void Describe(PowerModel __instance, ref LocString __result)
    {
        if (!Marks.TryGetValue(__instance, out var mark)) return;
        var key = __instance switch
        {
            HuoXiNiPower => "MUD", LangJingPower => "CALM", SlowPower => "SLOW", MuMeiGuPower => "WOOD",
            XiaoJiaZiQiPower => "SMALL", DaJiaZhiQiPower => "GREAT", GuanPower => "GATE",
            YingShengChongPower when __result.Variables.ContainsKey("CardName") => "ECHO",
            _ => null
        };
        if (key == null) return;
        var text = new LocString("powers", "GZR_KZB_TRIAL_" + key);
        if (__result.Variables.TryGetValue("CardName", out var name) && name is string title) text.Add("CardName", title);
        var suffix = __result.Variables.GetValueOrDefault("Tribulator") as string;
        if (string.IsNullOrEmpty(suffix) && mark.Source.CombatState is { Players.Count: > 1 } combat)
            suffix = " · P" + (combat.Players.TakeWhile(p => p != mark.Source.Player).Count() + 1);
        text.Add("Source", suffix ?? "");
        text.Add("Current", __instance.DisplayAmount);
        __result = text;
    }
}
