#if COMBAT_CHECK
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Combat.History.Entries;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Acts;
using MegaCrit.Sts2.Core.Models.Encounters.Mocks;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Multiplayer;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.TestSupport;
using MegaCrit.Sts2.Core.Unlocks;
using STS2RitsuLib.Networking.ManagedActions;

namespace GZR_KZB.Core;

internal static class LoveGuCheck
{
    private static void Check(bool ok, string detail)
    {
        if (!ok) throw new InvalidOperationException("Love Gu: " + detail);
    }

    private static Task Receive(Player sender, Player owner, CardModel card, string positive, string negative, string? model = null)
    {
        var receiver = AccessTools.DeclaredMethod(typeof(AiQingGu), "ExecuteManagedDrawAsync");
        var type = receiver.GetParameters().Single().ParameterType;
        var message = type.GetGenericArguments().Single();
        object Outcome(string name, string value) => Enum.Parse(message.GetProperty(name)!.PropertyType, value);
        var payload = Activator.CreateInstance(message, [owner.NetId, NetCombatCardDb.Instance.IdCardForTesting(card),
            Outcome("PositiveOutcome", positive), model, default(RelicRarity), Outcome("NegativeOutcome", negative)]);
        var action = new RitsuLibManagedGameAction(sender, 0, default, []);
        var context = Activator.CreateInstance(type, [payload, sender, action, new GameActionPlayerChoiceContext(action)]);
        return (Task)receiver.Invoke(null, [context])!;
    }

    private static Func<Task>? _interrupt;
    private static AiQingGu? _skipOnce;
    private static bool SkipExhaust(CardModel __1, ref Task<CardPileAddResult?> __result)
    {
        if (__1 != _skipOnce) return true;
        _skipOnce = null;
        __result = Task.FromResult<CardPileAddResult?>(null);
        return false;
    }

    private static bool Interrupt(ref Task __result)
    {
        if (_interrupt is not { } interrupt) return true;
        _interrupt = null;
        __result = interrupt();
        return false;
    }

    internal static async Task Run()
    {
        var manager = RunManager.Instance;
        Check(TestMode.IsOn && !manager.IsInProgress, "requires idle TestMode");
        var viewer = LocalContext.NetId;
        var patch = new Harmony(Entry.ModId + ".LoveGuCheck");
        try
        {
            var local = Player.CreateForNewRun<FangYuanCharacter>(UnlockState.all, 1);
            var remote = Player.CreateForNewRun<FangYuanCharacter>(UnlockState.all, 2);
            LocalContext.NetId = local.NetId;
            var run = RunState.CreateForTest([local, remote], [ModelDb.Act<Overgrowth>()], seed: "LOVE-GU");
            manager.SetUpTest(run, new NetSingleplayerGameService(), shouldSave: false);
            var combat = await CombatSmokeCheck.EnterEncounter<MockMonsterEncounter>(run);
            foreach (var p in combat.Players)
                await CardPileCmd.RemoveFromCombat(p.PlayerCombatState!.AllCards.ToArray(), skipVisuals: true);
            var state = remote.PlayerCombatState!;
            var card = combat.CreateCard<AiQingGu>(remote);
            var other = combat.CreateCard<AiQingGu>(local);
            var plain = combat.CreateCard<Gu.WanWo>(remote);
            int Burns() => CombatManager.Instance.History.Entries.OfType<CardExhaustedEntry>().Count(e => e.Card == card);
            Task Trigger(CardModel target) => Receive(remote, remote, target, "Card", "Damage", plain.Id.ToString());
            var hp = remote.Creature.CurrentHp;
            await CardPileCmd.Add(other, PileType.Hand, skipVisuals: true);
            await CardPileCmd.Add(plain, PileType.Hand, skipVisuals: true);
            await CardPileCmd.Add(card, PileType.Discard, skipVisuals: true);
            await Trigger(card);
            await Trigger(plain);
            await Trigger(other);
            await CardPileCmd.Add(card, PileType.Hand, skipVisuals: true);
            await Receive(local, remote, card, "Heal", "Damage");
            Check(CombatSmokeCheck.DisplayCard(card, PileType.Hand).Text.Contains("仅抽到时触发"), "missing direct-to-hand reminder");
            Check(state.Hand.Cards.Count == 2 && plain.Pile == state.Hand && card.Pile == state.Hand &&
                other.Pile == local.PlayerCombatState!.Hand && remote.Creature.CurrentHp == hp && Burns() == 0, "stale, wrong card or owner");
            await Trigger(card);
            await Trigger(card);
            Check(card.Pile == state.ExhaustPile && Burns() == 1 && state.Hand.Cards.Count(c => c.Id == plain.Id) == 2 &&
                remote.Creature.CurrentHp == hp - 6, "card/damage or replay");
            var max = remote.Creature.MaxHp;
            await CardPileCmd.Add(card, PileType.Hand, skipVisuals: true);
            await Receive(remote, remote, card, "Heal", "LoseMaxHp");
            Check(card.Pile == state.ExhaustPile && Burns() == 2 && remote.Creature.MaxHp == max - 3 &&
                remote.Creature.CurrentHp > hp - 6, "recovered original, heal/max HP");
            await CardPileCmd.Add(card, PileType.Hand, skipVisuals: true);
            var strength = remote.Creature.GetPowerAmount<StrengthPower>();
            await Receive(remote, remote, card, "Relic", "Strength", ModelDb.Relic<Relics.ShouPiGu>().Id.ToString());
            Check(card.Pile == state.ExhaustPile && Burns() == 3 && remote.GetRelic<Relics.ShouPiGu>() != null &&
                remote.Creature.GetPowerAmount<StrengthPower>() == strength - 2, "relic/strength");
            await CardPileCmd.Add(card, PileType.Hand, skipVisuals: true);
            var dex = remote.Creature.GetPowerAmount<DexterityPower>();
#if MY_GUZHENREN
            await Receive(remote, remote, card, "Escape", "Dexterity");
            Check(state.Hand.Cards.OfType<Gu.ShengLi>().Count() == 1, "Kai victory card");
#else
            await Receive(remote, remote, card, "Heal", "Dexterity");
#endif
            Check(card.Pile == state.ExhaustPile && Burns() == 4 && remote.Creature.GetPowerAmount<DexterityPower>() == dex - 2,
                "dexterity");

            // A real managed reward followed by an interrupted cost. A re-entrant delivery
            // during that window must neither award a second card nor double-exhaust.
            await CardPileCmd.Add(card, PileType.Hand, skipVisuals: true);
            var error = new InvalidOperationException("synthetic interrupted effect");
            patch.Patch(AccessTools.DeclaredMethod(typeof(AiQingGu), "ApplyNegativeEffect"),
                prefix: new HarmonyMethod(typeof(LoveGuCheck), nameof(Interrupt)));
            _interrupt = async () => { await Trigger(card); throw error; };
            try { await Trigger(card); throw new InvalidOperationException("lost effect error"); }
            catch (Exception ex) when (ex == error) { }
            Check(card.Pile == state.ExhaustPile && Burns() == 5 && state.Hand.Cards.Count(c => c.Id == plain.Id) == 3 &&
                other.Pile == local.PlayerCombatState!.Hand, "interrupted reward, reentry or ownership");
            patch.Patch(AccessTools.DeclaredMethod(typeof(CardCmd), nameof(CardCmd.Exhaust),
                [typeof(PlayerChoiceContext), typeof(CardModel), typeof(bool), typeof(bool)]),
                prefix: new HarmonyMethod(typeof(LoveGuCheck), nameof(SkipExhaust)));
            await CardPileCmd.Add(card, PileType.Hand, skipVisuals: true);
            _skipOnce = card;
            hp = remote.Creature.CurrentHp;
            await Trigger(card);
            Check(_skipOnce == null && card.Pile == state.ExhaustPile && Burns() == 6 && remote.Creature.CurrentHp == hp - 6 &&
                state.Hand.Cards.Count(c => c.Id == plain.Id) == 4, "silent skipped Exhaust or repeated effects");
            GD.Print("[LoveGu] remote owner, stale, replay, recovery, all four costs, interrupted reward and silent skip passed");
        }
        finally
        {
            _interrupt = null;
            _skipOnce = null;
            patch.UnpatchAll(patch.Id);
            manager.CleanUp();
            LocalContext.NetId = viewer;
        }
    }
}
#endif
