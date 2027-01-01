#if COMBAT_CHECK
using Godot;
using GZR_KZB.Cards;
using GZR_KZB.Relics;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Encounters.Mocks;
using MegaCrit.Sts2.Core.Models.Monsters;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.TestSupport;
using MegaCrit.Sts2.Core.ValueProps;

namespace GZR_KZB.Core;

internal static class QiHarvestCheck
{
    private static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException("Qi harvest: " + message);
    }

    internal static async Task Run(Player player, CombatState combat, RunState run)
    {
        Check(TestMode.IsOn && !RunManager.Instance.ShouldSave && combat.Encounter is MockMonsterEncounter &&
            run.Players.Single() == player, "requires isolated combat");
        var ctx = new ThrowingPlayerChoiceContext();
        var me = player.Creature;
        QiGongGuo Fruit() => player.Relics.OfType<QiGongGuo>().Single();
        async Task Feed(int count)
        {
            var batch = Enumerable.Range(0, count).Select(_ => combat.CreateCard<StartStoneSkin>(player)).ToArray();
            await CardPileCmd.Add(batch, PileType.Draw, skipVisuals: true);
            var before = QiSea.Count(player);
            await QiSea.Swallow(ctx, player, batch);
            await QiSea.Swallow(ctx, player, batch); // already banked cards are not new arrivals
            Check(QiSea.Count(player) == before + count, "arrival count");
        }
        async Task Fresh(params Func<CardModel[], CardModel?>[] answers)
        {
            var picker = new AscensionCheck.Picker(player, answers);
            using var scope = CardSelectorStack.SetTestSelector(picker);
            combat = await CombatSmokeCheck.EnterEncounter<MockMonsterEncounter>(run);
            Check(picker.Valid && picker.Screens.Count == answers.Length &&
                picker.Screens.All(s => s is [InquiryQiAvatar, InquiryQiPlot]) &&
                !player.Deck.Cards.OfType<PilgrimageChoice>().Any() && !player.PlayerCombatState!.AllCards.OfType<PilgrimageChoice>().Any(),
                "unexpected maturity choice or leaked menu card");
        }

        Check(new LocString("card_selection", "GZR_KZB_QI_HARVEST_CHOOSE").Exists(), "missing maturity prompt");
        await Feed(6);
        Check(player.GetRelic<QiGongGuo>() == null, "non-vital auto pickup");
        player.Deck.AddInternal(run.CreateCard<XiaoJiaZiQiGu>(player), silent: true);
        await Feed(4);
        await Fresh();
        var block = me.Block;
        await Feed(2);
        Check(player.GetRelic<QiGongGuo>() == null, "seed carried between combats");
        await Feed(4);
        Check(Fruit().Growth == 1 && me.Block == block, "five seed entries must not self-feed or pay retroactive Block");
        await Feed(8);
        Check(Fruit().DisplayAmount == 9 && !Fruit().DynamicDescription.GetFormattedText().Contains('{'), "growth display");
        await Fresh();
        block = me.Block;
        await Feed(1);
        await Feed(1);
        Check(QiHarvest.Growth(player) == 11 && me.Block == block + 3 && QiSea.Charges(player) == 1,
            "first-entry Block or premature Inhale");
        await Fresh();
        Check(QiSea.Charges(player) == 2, "missing opening bonus");
        await Feed(12);
        Check(Fruit() is { Growth: 20, Branch: 0 }, "maturity cap");
        await CombatSmokeCheck.NextPlayerTurn(player, combat);
        Check(QiSea.Charges(player) == 1 && Fruit().Branch == 0, "opening bonus repeated or choice not deferred");
        await Fresh(_ => null);
        var pending = Fruit().ToSerializable();
        Check(Fruit().Branch == 0 && !QiHarvest.Avatar(player) && !QiHarvest.Plot(player), "cancel committed a route");
        await Fresh(cards => cards.OfType<InquiryQiAvatar>().Single());
        Check(QiHarvest.Avatar(player) && !QiHarvest.Plot(player) && Fruit().DynamicDescription.GetFormattedText()
            .Contains(ModelDb.Card<InquiryQiAvatar>().Title) && RelicModel.FromSerializable(Fruit().ToSerializable()) is
            QiGongGuo { Branch: QiGongGuo.AvatarBranch, Growth: 20 }, "avatar, tooltip or save");
        await Fresh();
        Check(QiHarvest.Avatar(player), "avatar expired after one battle");
        GD.Print("[CombatCheck] Qi fruit: 5 in one combat, surplus growth, once-only Block, 10/20 boundaries, delay, avatar and save passed");

        // Fork only the isolated unclaimed snapshot. No in-run respec API.
        player.RemoveRelicInternal(Fruit(), silent: true);
        player.AddRelicInternal(RelicModel.FromSerializable(pending), silent: true);
        await Fresh(cards => cards.OfType<InquiryQiPlot>().Single());
        var host = combat.Enemies.Single();
        Check(QiHarvest.Plot(player) && !QiHarvest.Avatar(player) && QiHarvest.Host(player) == host &&
            !QiHarvest.CanDetonate(player) && RelicModel.FromSerializable(Fruit().ToSerializable()) is
            QiGongGuo { Branch: QiGongGuo.PlotBranch }, "plot choice, host or empty detonation");
        var other = await CreatureCmd.Add<BigDummy>(combat);
        await PowerCmd.Apply<StrengthPower>(ctx, other, 7, other, null);
        await CreatureCmd.GainBlock(host, 6, ValueProp.Unpowered, null);
        await PowerCmd.Apply<StrengthPower>(ctx, host, 1, host, null);
        await PowerCmd.Apply<StrengthPower>(ctx, host, 1, host, null);
        await CreatureCmd.SetCurrentHp(host, host.MaxHp - 3);
        await CreatureCmd.Heal(host, 20);
        await CreatureCmd.Heal(host, 10);
        Check(QiHarvest.Payload(player) == 25, "expected 6 Block + 2 Strength + 3 actual healing, got " + QiHarvest.Payload(player));
        await Feed(2);
        int hp = host.CurrentHp, splash = other.CurrentHp;
        Check(QiHarvest.Payload(player) == 35 && QiAction.Submit(player, QiCommand.Detonate), "bank or queued detonation");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions().WaitAsync(TimeSpan.FromSeconds(4));
        Check(hp - host.CurrentHp == 29 && splash - other.CurrentHp == 17 && !QiAction.Submit(player, QiCommand.Detonate),
            "full hit through 6 Block, rounded half splash, or repeated explosion");
        await Feed(1);
        await CombatSmokeCheck.NextPlayerTurn(player, combat);
        Check(QiHarvest.Host(player) == null && QiHarvest.Payload(player) == 0, "spent plot re-armed");
        await Fresh();
        Check(QiHarvest.Host(player) == combat.Enemies.Single() && QiHarvest.Payload(player) == 0, "old host or old damage retained");
        Fruit().IsWax = true; // native Melt only accepts a wax copy
        await RelicCmd.Melt(Fruit());
        await Feed(6);
        Check(!QiHarvest.Plot(player) && !QiHarvest.CanDetonate(player) && Fruit().IsMelted, "melted fruit was replaced");
        GD.Print("[CombatCheck] Qi plot: single host, actual gains, 35/17 native queued detonation, once per combat, reset and melt passed");
    }
}
#endif
