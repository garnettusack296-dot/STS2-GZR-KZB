#if MY_GUZHENREN
using System.Collections;
using System.Reflection;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Runs;

namespace GZR_KZB.Core;

// Kai owns the ordered list, combat AI, slot placement and saved roster. Only a
// new conversion needs a budget: loading an old, oversized roster is harmless.
internal static class KaiDominion
{
    private sealed record Member(object Entry, Creature Slave);
    private sealed record Swap(Player Owner, ICombatState Combat, IList? List, Member[] Outgoing, object Donations);
    private static readonly Dictionary<Player, Swap> Pending = new();
    private static Type _vital = null!;
    private static Type? _mark;
    private static PropertyInfo _roster = null!, _slave = null!, _card = null!;
    private static object _byCombat = null!;
    private static MethodInfo _lookup = null!;
    private static ConstructorInfo _donation = null!;
    private static Func<Creature?, object> _pledge = null!;
    private static Func<string, MonsterModel?> _find = null!;
    private static Func<Creature, ICombatState, Task> _dismiss = null!;

    internal static void Initialize()
    {
        if (ParentMod.FindType("Cards.NuLiGu") is not { } vital ||
            ParentMod.FindType("Systems.EnslaveSystem") is not { } system) return;
        var harmony = new Harmony(Entry.ModId + ".KaiDominion");
        try
        {
            // No references to Kai's optional slave classes in our assembly's type signatures.
            _vital = vital;
            _roster = AccessTools.DeclaredProperty(vital, "SlaveRosterData");
            _byCombat = AccessTools.DeclaredField(system, "SlavesByCombat").GetValue(null)!;
            _lookup = _byCombat.GetType().GetMethod("TryGetValue")!;
            var member = AccessTools.Inner(system, "SlaveEntry");
            _slave = AccessTools.DeclaredProperty(member, "Slave");
            _card = AccessTools.DeclaredProperty(member, "OwnerCard");
            var gift = AccessTools.Inner(system, "SlaveDonation");
            _donation = AccessTools.Constructor(gift, [typeof(string), typeof(int), typeof(int)]);
            var convert = AccessTools.DeclaredMethod(system, "ConvertAsync", [typeof(Creature), typeof(ICombatState), typeof(Creature)]);
            var evict = AccessTools.DeclaredMethod(system, "EvictSlavesToMakeRoomAsync", [vital, typeof(ICombatState)]);
            if (convert?.ReturnType != typeof(Task<bool>) || evict?.ReturnType != typeof(Task<>).MakeGenericType(typeof(List<>).MakeGenericType(gift)) ||
                _roster?.PropertyType != typeof(string) || _slave?.PropertyType != typeof(Creature) || _card?.PropertyType != vital ||
                _lookup?.ReturnType != typeof(bool) || _donation == null || !convert.IsStatic || !evict.IsStatic)
                throw new MissingMemberException("Kai roster contract changed");
            _find = AccessTools.DeclaredMethod(system, "FindMonsterModel", [typeof(string)]).CreateDelegate<Func<string, MonsterModel?>>();
            _dismiss = AccessTools.DeclaredMethod(system, "RemoveDeadSlaveAsync", [typeof(Creature), typeof(ICombatState)])
                .CreateDelegate<Func<Creature, ICombatState, Task>>();
            _pledge = AccessTools.DeclaredMethod(typeof(KaiDominion), nameof(Pledge)).MakeGenericMethod(gift)
                .CreateDelegate<Func<Creature?, object>>();
            harmony.Patch(evict, prefix: new HarmonyMethod(typeof(KaiDominion), nameof(Reserve)));
            harmony.Patch(convert, prefix: new HarmonyMethod(typeof(KaiDominion), nameof(Before)),
                postfix: new HarmonyMethod(typeof(KaiDominion), nameof(After)));
            harmony.Patch(AccessTools.PropertyGetter(typeof(CardModel), nameof(CardModel.HoverTips)),
                postfix: new HarmonyMethod(typeof(KaiDominion), nameof(Tips)));
            InstallPersonalMarks();
            InstallBurden(system, vital);
        }
        catch (Exception ex)
        {
            harmony.UnpatchAll(harmony.Id);
            Entry.Logger.Warn($"[KaiDominion] Keeping native enslavement: {ex.Message}");
        }
    }

    // Kai's native mark inherits the default stack policy. If two players apply it,
    // the first keeps all stacks and becomes the owner of the other player's capture.
    // Let the engine handle the same per-applier instances as the original variant.
    private static void InstallPersonalMarks()
    {
        _mark = ParentMod.FindType("Powers.NuYiPower");
        if (_mark == null) return;
        try
        {
            var getter = AccessTools.DeclaredPropertyGetter(typeof(PowerModel), nameof(PowerModel.InstanceType));
            if (getter?.ReturnType != typeof(PowerInstanceType) ||
                AccessTools.PropertyGetter(_mark, nameof(PowerModel.InstanceType))?.DeclaringType != typeof(PowerModel))
                throw new MissingMemberException("NuYiPower.InstanceType");
            new Harmony(Entry.ModId + ".KaiMarks").Patch(getter,
                postfix: new HarmonyMethod(typeof(KaiDominion), nameof(PersonalMarks)));
        }
        catch (Exception ex) { Entry.Logger.Warn($"[KaiDominion] Personal marks unavailable: {ex.Message}"); }
    }

    private static void PersonalMarks(PowerModel __instance, ref PowerInstanceType __result)
    {
        if (__instance.GetType() == _mark && __result == PowerInstanceType.None &&
            RunManager.Instance.DebugOnlyGetState()?.Players.Count > 1)
            __result = PowerInstanceType.InstancedPerApplier;
    }

    private static IList? Registry(ICombatState combat)
    {
        object?[] args = [combat, null];
        return _lookup.Invoke(_byCombat, args) is true ? (IList)args[1]! : null;
    }

    internal static MonsterModel? RetainerModel(string name) => _find?.Invoke(name);
    internal static IEnumerable<Creature> Retainers(Player owner) => _lookup != null && owner.Creature.CombatState is { } combat
        ? Team(Registry(combat), owner).Select(member => member.Slave) : [];

    private static IEnumerable<Member> Team(IList? list, Player owner)
    {
        if (list == null) yield break;
        foreach (var entry in list)
            if (_card.GetValue(entry) is CardModel { Owner: var player } && player == owner &&
                _slave.GetValue(entry) is Creature { IsAlive: true, Monster: not null } slave && slave.PetOwner == owner)
                yield return new Member(entry, slave);
    }

    private static bool Before(Creature __0, ICombatState __1, Creature? __2, ref Task<bool> __result, out Swap? __state)
    {
        __state = null;
        if (__2?.Player is not { } owner || __0.Monster is not { } model || !__0.IsAlive || __0.CombatState != __1 ||
            !owner.Deck.Cards.Any(c => c.GetType() == _vital)) return true;
        // Kai normally evicts first, then kills an unknown target. Validate its
        // short-name lookup before either side changes. A nested mark waits.
        if (Pending.ContainsKey(owner) || _find(model.GetType().Name)?.GetType() != model.GetType())
        {
            __result = Task.FromResult(false);
            return false;
        }
        var list = Registry(__1);
        var team = Team(list, owner).ToArray();
        var count = Dominion.EvictCount(owner, team.Select(m => m.Slave).ToArray(), model);
        var outgoing = team[..count];
        __state = new Swap(owner, __1, list, outgoing, _pledge(outgoing.FirstOrDefault()?.Slave));
        Pending.Add(owner, __state);
        return true;
    }

    // Let Kai itself apply the HP cap and place the new unit. Multiple departures
    // still supply just the oldest member's slot and remaining HP, never a sum.
    private static object Pledge<T>(Creature? first)
    {
        var donations = new List<T>();
        if (first != null)
        {
            var index = -1;
            if (NCombatRoom.Instance is { } room && room.GetCreatureNode(first) is { } node &&
                AccessTools.Field(typeof(NCombatRoom), "_creatureNodes")?.GetValue(room) is IList nodes)
                index = nodes.IndexOf(node);
            donations.Add((T)_donation.Invoke([first.SlotName, first.CurrentHp, index]));
        }
        return Task.FromResult(donations);
    }

    private static bool Reserve(CardModel __0, ICombatState __1, ref object __result)
    {
        if (!Pending.TryGetValue(__0.Owner, out var swap) || swap.Combat != __1) return true;
        __result = swap.Donations;
        return false;
    }

    private static bool _burdenActive;

    private static void InstallBurden(Type system, Type vital)
    {
        // Keep the original slot cap and FIFO even if a future Kai build
        // changes its spawn or death callbacks.
        var patches = new Harmony(Entry.ModId + ".KaiBurden");
        try
        {
            var spawn = AccessTools.DeclaredMethod(system, "SpawnRosterFromCardAsync", [vital]);
            var death = AccessTools.DeclaredMethod(ParentMod.FindType("Powers.NuLiPower"), nameof(PowerModel.AfterDeath));
            if (spawn?.ReturnType != typeof(Task) || death?.ReturnType != typeof(Task))
                throw new MissingMemberException("Kai deployment callbacks changed");
            patches.Patch(spawn, postfix: new HarmonyMethod(typeof(KaiDominion), nameof(AfterMuster)));
            patches.Patch(death, postfix: new HarmonyMethod(typeof(KaiDominion), nameof(AfterLoss)));
            _burdenActive = true;
        }
        catch (Exception ex)
        {
            patches.UnpatchAll(patches.Id);
            Entry.Logger.Warn($"[KaiDominion] Strength penalty unavailable: {ex.Message}");
        }
    }

    private static void AfterMuster(CardModel __0, ref Task __result) => __result = SyncAfter(__result, __0.Owner);

    private static void AfterLoss(PowerModel __instance, Creature __1, bool __3, ref Task __result)
    {
        // The native death handler detaches this creature. A multi-unit
        // eviction is a single exchange and will settle in Finish instead.
        if (!__3 && __1 == __instance.Owner && __1.IsDead && __1.PetOwner is { } player && !Pending.ContainsKey(player))
            __result = SyncAfter(__result, player);
    }

    private static async Task SyncAfter(Task original, Player player)
    {
        await original;
        if (player.Creature.CombatState is { } combat)
            await DominionBurden.Sync(player, Team(Registry(combat), player).Select(m => m.Slave));
    }

    private static void After(Swap? __state, ref Task<bool> __result)
    {
        if (__state != null) __result = Finish(__result, __state);
    }

    private static async Task<bool> Finish(Task<bool> conversion, Swap swap)
    {
        try
        {
            if (!await conversion) return false;
            if (swap.Owner.GetRelic<Relics.WolfKingOrder>() is { } order && Retainers(swap.Owner).LastOrDefault() is { } recruit)
                await order.Recruit(recruit);
            // Native ConvertAsync has now registered the replacement. A failed
            // conversion never dismissed the old team, even if several were due.
            foreach (var member in swap.Outgoing)
            {
                swap.List!.Remove(member.Entry);
                if (member.Slave.IsAlive) await _dismiss(member.Slave, swap.Combat);
            }
            if (_burdenActive)
                await DominionBurden.Sync(swap.Owner, Team(Registry(swap.Combat), swap.Owner).Select(m => m.Slave));
            return true;
        }
        finally { Pending.Remove(swap.Owner); }
    }

    private static void Tips(CardModel __instance, ref IEnumerable<IHoverTip> __result)
    {
        if (__instance.GetType() != _vital) return;
        var owner = __instance.IsMutable ? __instance.Owner : null;
        __result = __result.Append(Dominion.Tip(owner, Roster(owner)));
    }

    private static IEnumerable<MonsterModel> Roster(Player? owner)
    {
        if (owner == null) return [];
        if (owner.Creature.CombatState is { } combat)
            return Team(Registry(combat), owner).Select(m => m.Slave.Monster!);
        return owner.Deck.Cards.Where(c => c.GetType() == _vital)
            .SelectMany(book => ((string)_roster.GetValue(book)!).Split(';', StringSplitOptions.RemoveEmptyEntries))
            .Select(row => _find(row.Split(':', 2)[0])).OfType<MonsterModel>();
    }
}
#endif
