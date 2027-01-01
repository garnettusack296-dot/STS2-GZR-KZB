#if COMBAT_CHECK
using Godot;
using GZR_KZB.Cards;
using GZR_KZB.Powers;
using GZR_KZB.Relics;
using GZR_KZB.Shazhao;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Encounters.Mocks;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.TestSupport;
using Whirlwind = MegaCrit.Sts2.Core.Models.Cards.Whirlwind;

namespace GZR_KZB.Core;

internal static class QiArtsCheck
{
    private static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException("Qi arts: " + message);
    }

    internal static async Task Run(Player p, CombatState combat, RunState run)
    {
        var s = p.PlayerCombatState!;
        var ctx = new ThrowingPlayerChoiceContext();
        var me = p.Creature;
        var enemy = combat.Enemies.Single();
        var picker = new TestCardSelector();
        using var selection = CardSelectorStack.SetTestSelector(picker);
        async Task<T> Put<T>(PileType where = PileType.Draw) where T : CardModel
        {
            var card = combat.CreateCard<T>(p);
            await CardPileCmd.Add(card, where, skipVisuals:true);
            return card;
        }
        async Task Submit(QiCommand command)
        {
            Check(QiAction.Submit(p, command), $"rejected {command} at energy={s.Energy}, sea={QiSea.Count(p)}");
            await RunManager.Instance.ActionExecutor.FinishedExecutingActions().WaitAsync(TimeSpan.FromSeconds(5));
        }
        void Pick(params int[] indexes) => picker.PrepareToSelect(indexes);
        await CardPileCmd.RemoveFromCombat(s.AllCards.ToArray(), skipVisuals:true);
        var a = await Put<StartStoneSkin>();
        var b = await Put<StartStoneSkin>();
        var c = await Put<StartQiFist>();
        var d = await Put<StartQiGuard>();
        var e = await Put<StartQiFist>();
        var hand = await Put<QiJiaGu>(PileType.Hand);
        Check(!QiArts.CanOrder(p) && !QiArts.CanFlip(p) && !QiArts.CanPlace(p) && !QiArts.CanDelegate(p), "unearned actions");
        await PowerCmd.Apply<QiDaoDaoHenPower>(ctx, me, 1, me, null);
        await PowerCmd.Apply<TianQiPower>(ctx, me, 1, me, null);
        await PowerCmd.Apply<DiQiPower>(ctx, me, 1, me, null);
        await PowerCmd.Apply<RenQiPower>(ctx, me, 1, me, null);
        Pick(2, 1);
        await Submit(QiCommand.Order);
        Check(s.DrawPile.Cards.SequenceEqual([c,b,a,d,e]), "click order / duplicate identity");
        await Submit(QiCommand.Flip);
        Check(QiArts.Window(p).SequenceEqual([e,d,a]), "wrong end");
        Pick(2,0);
        await Submit(QiCommand.Order);
        Check(s.DrawPile.Cards.SequenceEqual([c,b,d,e,a]), "bottom order");
        Pick(0); Pick();
        await Submit(QiCommand.Place);
        Check(QiArts.CanPlace(p) && hand.Pile == s.Hand && QiSea.Count(p) == 0, "cancel lost a card or spent the turn");
        Pick(0); Pick(1);
        await Submit(QiCommand.Place);
        Check(!QiArts.CanPlace(p) && s.DrawPile.Cards.SequenceEqual([c,b,d,e,hand,a]) && QiSea.Count(p) == 0,
            "Human Qi did not insert from the chosen edge");
        QiSea.Grant(p, 1);
        Pick(2);
        await Submit(QiCommand.Inhale);
        Check(QiSea.Held(p).SequenceEqual([a,hand]) && me.Block == 4 && e.Pile == s.Hand &&
            s.DrawPile.Cards.SequenceEqual([c,b,d]) && QiSea.Charges(p) == 0, "reverse Inhale or actual entries");
        await Submit(QiCommand.Flip);
        Check(!QiArts.FromBottom(p) && QiArts.Window(p).SequenceEqual([c,b,d]), "flip back");
        GD.Print("[CombatCheck] Three Qi: top/bottom order, physical duplicates, cancel, hand insertion and reverse Inhale passed");

        await CardPileCmd.RemoveFromCombat(s.AllCards.ToArray(), skipVisuals:true);
        await CreatureCmd.LoseBlock(ctx, me, me.Block, me);
        var fruit = (QiGongGuo)ModelDb.Relic<QiGongGuo>().ToMutable();
        fruit.Growth = QiGongGuo.Ripe;
        fruit.Branch = QiGongGuo.AvatarBranch;
        p.AddRelicInternal(fruit, silent:true);
        CardModel[] excluded = [await Put<QiWall>(), await Put<XiaoJiaZiQiGu>(), await Put<ZhaoQiGu>(),
            await Put<Whirlwind>(), await Put<MegaCrit.Sts2.Core.Models.Cards.Bludgeon>()];
        await QiSea.Swallow(ctx, p, excluded);
        Check(!QiArts.CanDelegate(p), "offered complete move, vital, power, X or expensive attack");
        await CardPileCmd.RemoveFromCombat(excluded, skipVisuals:true);
        var armor = await Put<QiJiaGu>();
        var blast = await Put<BaoQiGu>();
        await QiSea.Swallow(ctx, p, [armor,blast]);
        await PlayerCmd.SetEnergy(0, p);
        int hp = enemy.CurrentHp;
        Check(QiArts.CanDelegate(p) && me.Block == 4, $"avatar menu; block={me.Block}");
        await QiPanel.CheckView(p);
        Pick();
        await Submit(QiCommand.Delegate);
        Check(QiArts.CanDelegate(p) && QiSea.Count(p)==2 && s.Energy == 0, "cancelled avatar spent the action");
        Pick(1);
        await Submit(QiCommand.Delegate);
        Check(!QiArts.CanDelegate(p) && !QiAction.Submit(p, QiCommand.Delegate) && s.Energy == 0 &&
            blast.Pile == s.DiscardPile && hp - enemy.CurrentHp == 16 && me.Block == 0 && QiSea.Held(p).SequenceEqual([armor]),
            $"avatar played wrong card, damage={hp - enemy.CurrentHp}, pile={blast.Pile?.Type}, energy={s.Energy}");
        await QiSea.ManualVent(ctx, p, enemy, false);
        Check(hp - enemy.CurrentHp == 19, "zero personal Energy 19-damage line");
        await CombatSmokeCheck.NextPlayerTurn(p, combat);
        Check(QiArts.CanPlace(p), "Human Qi did not reset");
        await CardPileCmd.RemoveFromCombat(s.AllCards.ToArray(), skipVisuals:true);
        var support = await Put<StartQiBreath>();
        await QiSea.Swallow(ctx,p,[support]);
        var energy = s.Energy;
        Pick(0);
        await Submit(QiCommand.Delegate);
        Check(support.Pile == s.ExhaustPile && s.Energy == energy, "avatar skill result or energy");
        fruit.IsMelted = true;
        Check(!QiHarvest.Avatar(p), "melted fruit");
        combat = await CombatSmokeCheck.EnterEncounter<MockMonsterEncounter>(run);
        Check(!QiArts.FromBottom(p) && !QiArts.CanFlip(p) && !QiArts.CanOrder(p) && !QiArts.CanPlace(p), "abilities leaked between encounters");
        GD.Print("[CombatCheck] Qi avatar: zero energy 16+3, no player charge, once per turn, real discard/exhaust and melt passed");
    }
}
#endif
