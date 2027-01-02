#if COMBAT_CHECK
using Godot;
using GZR_KZB.Cards;
using GZR_KZB.Powers;
using GZR_KZB.Relics;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Encounters.Mocks;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.TestSupport;
using MegaCrit.Sts2.Core.ValueProps;
using Wound = MegaCrit.Sts2.Core.Models.Cards.Wound;

namespace GZR_KZB.Core;

internal static class QiSeaCheck
{
    private static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException("Qi Sea: " + message);
    }

    internal static async Task Run(Player p, CombatState combat, RunState run)
    {
        var ctx = new ThrowingPlayerChoiceContext();
        var s = p.PlayerCombatState!;
        var me = p.Creature;
        var enemy = combat.Enemies.Single();
        var picker = new TestCardSelector();
        using var selection = CardSelectorStack.SetTestSelector(picker);
        int Marks() => me.GetPowerAmount<QiDaoDaoHenPower>();
        int Relics() => p.Relics.OfType<TwoMillionQi>().Count();
        int initialCues = QiMilestoneAudio.Requests;
        int Cues() => QiMilestoneAudio.Requests - initialCues;
        async Task Clear()
        {
            if (s.AllCards.Any()) await CardPileCmd.RemoveFromCombat(s.AllCards.ToArray(), skipVisuals:true);
            if (me.Block > 0) await CreatureCmd.LoseBlock(ctx, me, me.Block, me);
            s.ResetEnergy();
        }
        async Task<T> Put<T>(PileType pile = PileType.Draw, bool upgraded = false) where T : CardModel
        {
            var card = combat.CreateCard<T>(p);
            if (upgraded) { card.UpgradeInternal(silent:true); card.FinalizeUpgradeInternal(); }
            await CardPileCmd.Add(card, pile, skipVisuals:true);
            return card;
        }
        async Task Play(CardModel card)
        {
            var target = card.TargetType == TargetType.AnyEnemy ? enemy : null;
            Check(card.Pile == s.Hand && card.CanPlayTargeting(target), "unplayable: " + card.Id);
            var (energy, stars) = await card.SpendResources();
            var paid = new ResourceInfo { EnergySpent = energy, EnergyValue = energy, StarsSpent = stars, StarValue = stars };
            await card.OnPlayWrapper(ctx, target, false, paid, true).WaitAsync(TimeSpan.FromSeconds(4));
        }
        await Clear();
        Check(QiSea.Charges(p) == 0 && !QiSea.CanVent(p) && QiSea.Depth(p) == 2, "non-vital received charges");
        var vital = run.CreateCard<XiaoJiaZiQiGu>(p);
        p.Deck.AddInternal(vital, silent:true);
        Check(QiSea.Charges(p) == 1 && QiSea.Visible(p), "missing opening charge");
        QiPanel.CheckEmpty(p);
        var armor = await Put<QiJiaGu>();
        var blast = await Put<BaoQiGu>();
        var guard = await Put<StartQiGuard>(upgraded:true);
        picker.PrepareToSelect(Array.Empty<int>());
        await QiSea.ManualInhale(ctx, p);
        Check(QiSea.Charges(p) == 1 && s.Hand.IsEmpty && s.DrawPile.Cards.SequenceEqual([armor, blast, guard]), "cancel changed order or charges");
        picker.PrepareToSelect(new[] {1});
        await QiSea.ManualInhale(ctx, p);
        Check(QiSea.Charges(p) == 0 && blast.Pile == s.Hand && guard.Pile == s.DrawPile && me.Block == 4 &&
            QiSea.Held(p).SequenceEqual([armor]) && s.AllCards.Count() == 3 && s.DiscardPile.IsEmpty && s.ExhaustPile.IsEmpty,
            $"wrong pile: hand={s.Hand.Cards.Count}, block={me.Block}, sea={QiSea.Count(p)}, marks={Marks()}, phase={s.Phase}");
        int hp = enemy.CurrentHp;
        await Play(blast);
        Check(hp - enemy.CurrentHp == 16 && me.Block == 0, "Blast did not spend exactly four Block");
        await QiSea.ManualVent(ctx, p, enemy, false);
        Check(hp - enemy.CurrentHp == 19 && QiSea.Count(p) == 0 && armor.Pile == s.DiscardPile, "19 damage line");
        await QiSea.Swallow(ctx, p, [armor]);
        Check(me.Block == 0 && !QiSea.CanVent(p), "entry or vent twice");
        await QiSea.Release(ctx, p, [armor]);
        await QiSea.Swallow(ctx, p, [guard]);
        Check(Marks() == 0, "old three-card threshold");
        await QiSea.Swallow(ctx, p, [await Put<StartStoneSkin>()]);
        Check(Marks() == 0, "four entries must not award a mark");
        await QiSea.Swallow(ctx, p, [await Put<StartStoneSkin>()]);
        Check(Marks() == 1, "one mark per five entries");
        await Clear();
        armor = await Put<QiJiaGu>();
        blast = await Put<BaoQiGu>();
        guard = await Put<StartQiGuard>(upgraded:true);
        picker.PrepareToSelect(new[] {2});
        await QiSea.Inhale(ctx, p);
        Check(guard.Pile == s.Hand && QiSea.Held(p).SequenceEqual([armor, blast]) && QiSea.Charges(p) == 0, "immediate Inhale");
        await Play(guard);
        Check(me.Block == 14, "14 Block line: " + me.Block);
        await Clear();
        var skipped = await Put<StartStoneSkin>();
        var sunk = await Put<StartStoneSkin>();
        var taken = await Put<StartStoneSkin>();
        picker.PrepareToSelect(new[] {2});
        picker.PrepareToSelect(new[] {0});
        await QiSea.Inhale(ctx, p, preserve:true);
        Check(s.DrawPile.Cards.SequenceEqual([skipped]) && s.Hand.Cards.SequenceEqual([taken]) &&
            QiSea.Held(p).SequenceEqual([sunk]), "preservation or identical physical cards");
        QiSea.Grant(p, 1);
        while (s.Hand.Cards.Count < CardPile.MaxCardsInHand) await Put<StartStoneSkin>(PileType.Hand);
        await QiSea.ManualInhale(ctx, p);
        Check(QiSea.Charges(p) == 1 && skipped.Pile == s.DrawPile && !QiSea.CanInhale(p), "full hand");
        await Clear();
        var solo = await Put<StartStoneSkin>(PileType.Discard);
        await QiSea.ManualInhale(ctx, p);
        Check(solo.Pile == s.Hand && QiSea.Charges(p) == 0, "shuffle an empty pile once");
        await QiSea.Swallow(ctx, p, [solo]);
        await Hook.BeforeHandDraw(combat, p, ctx);
        Check(solo.Pile == s.DiscardPile && QiSea.Count(p) == 0, "return stranded sea before normal deal");

        await Clear();
        var air = await Put<ZhaoQiGu>(PileType.Hand, true);
        await Play(air);
        await Hook.BeforeHandDraw(combat, p, ctx);
        Check(QiSea.Charges(p) == 1, "upgraded Morning Qi should not double grant");
        QiSea.Trap(p);
        var wound = combat.CreateCard<Wound>(p);
        var next = combat.CreateCard<Wound>(p);
        await CardPileCmd.AddGeneratedCardToCombat(wound, PileType.Discard, null);
        QiSea.Trap(p); // replay cannot reopen the once-per-combat trap
        await CardPileCmd.AddGeneratedCardToCombat(next, PileType.Discard, null);
        Check(QiSea.Held(p).SequenceEqual([wound]) && next.Pile == s.DiscardPile, "trap should capture exactly one status");
        Check(Marks() == 2, "ten entries should give two marks");
        CardModel[] four = [await Put<StartStoneSkin>(), await Put<StartStoneSkin>(),
            await Put<StartStoneSkin>(), await Put<StartStoneSkin>()];
        await QiSea.Swallow(ctx, p, four);
        await QiSea.Release(ctx, p, four);
        Check(Marks() == 2, "four carried entries must not award a mark");
        await CombatSmokeCheck.NextPlayerTurn(p, combat);
        Check(QiSea.Charges(p) == 2 && !QiSea.HasInhaled(p) && QiSea.Held(p).SequenceEqual([wound]),
            "Morning Qi not credited on the new turn or lost sea");
        await Clear();
        await PowerCmd.Remove<QiDaoDaoHenPower>(me);
        await PowerCmd.Apply<QiDaoDaoHenPower>(ctx, me, 29, me, null);
        Check(Marks() == 29 && Relics() == 0 && Cues() == 0 && QiSea.Depth(p) == 31, "early milestone");
        await Play(await Put<QiJiaGu>(PileType.Hand));
        Check(me.Block == 8 && Marks() == 29 && Relics() == 0, "normal Qi Armor granted a mark or lost Block");
        var plus = await Put<QiJiaGu>(PileType.Hand, upgraded:true);
        await Play(plus);
        Check(me.Block == 18 && Marks() == 29 && Relics() == 0 && Cues() == 0, "upgraded armor reached milestone");
        await QiSea.Swallow(ctx, p, [plus]);
        Check(me.Block == 23 && Marks() == 30 && Relics() == 1 && Cues() == 1,
            $"5th entry across turns: {Marks()} marks, {Relics()} relics, {Cues()} cue(s), {me.Block} Block");
        await PowerCmd.Apply<QiDaoDaoHenPower>(ctx, me, 4, me, null);
        Check(Relics() == 1 && Cues() == 1 && p.GetRelic<TwoMillionQi>()!.Icon.GetWidth() == 128, "duplicate, replay or missing icon");
        // A new fight no longer has the thirty marks. Seeing a card beyond
        // index 32 proves this is not an accidental consequence of the stacks.
        combat = await CombatSmokeCheck.EnterEncounter<MockMonsterEncounter>(run);
        s = p.PlayerCombatState!;
        await Clear();
        Check(Marks() == 0 && Relics() == 1 && QiHarvest.Growth(p) == 10 && QiSea.Charges(p) == 2 &&
            !QiSea.HasInhaled(p), "new combat reset or fruit opening");
        for (int i = 0; i < 36; i++) await Put<StartStoneSkin>();
        var last = await Put<StartQiFist>();
        Check(QiSea.Depth(p) == 37, "full-pile relic depth");
        picker.PrepareToSelect(new[] {36});
        await QiSea.ManualInhale(ctx, p);
        Check(last.Pile == s.Hand && s.DrawPile.IsEmpty && QiSea.Count(p) == 36 && Marks() == 7, "take last and bank 36");
        await PowerCmd.Apply<QiDaoDaoHenPower>(ctx, me, 25, me, null);
        Check(Relics() == 1 && Marks() == 32 && Cues() == 1, "repeat threshold after combat");
        var milestone = p.GetRelic<TwoMillionQi>()!;
        Check(!milestone.IsAllowedInShops && RelicModel.FromSerializable(milestone.ToSerializable()) is TwoMillionQi && Cues() == 1,
            "milestone leaked to stores or failed to deserialize");
        GD.Print("[CombatCheck] Qi Sea: physical pile, cancel, 19/14, skip, full hand, shuffle, rescue, trap, 29/30, 37th pick passed");

        // New grant crossing the threshold in a single step, not exactly 30.
        p.RemoveRelicInternal(milestone, silent:true);
        await PowerCmd.Remove<QiDaoDaoHenPower>(me);
        await PowerCmd.Apply<QiDaoDaoHenPower>(ctx, me, 31, me, null);
        Check(Relics() == 1 && Marks() == 31 && Cues() == 2, "direct grant above threshold");
        Check(QiMilestoneAudio.Gain(0, 1) == 0 && QiMilestoneAudio.Gain(1, 0) == 0 &&
            QiMilestoneAudio.Gain(.5f, .5f) == .25f, "pickup audio volume");
        Check(QiMilestoneAudio.LoadClip("") == null, "missing clip should be silent");
        var sample = System.Environment.GetEnvironmentVariable("GZR_KZB_TEST_QI_MP3");
        using (AudioStream silent = string.IsNullOrEmpty(sample)
            ? new AudioStreamWav { Format = AudioStreamWav.FormatEnum.Format8Bits, MixRate = 8000, Data = new byte[8000] }
            : QiMilestoneAudio.LoadClip(sample) ?? throw new InvalidOperationException("invalid MP3 fixture"))
        {
            if (silent is AudioStreamMP3 decoded)
            {
                Check(!decoded.Loop && decoded.GetLength() > 0, "MP3 decode or loop flag");
                GD.Print($"[CombatCheck] Qi MP3: decoded {decoded.GetLength():0.00}s, no loop");
            }
            var sound = QiMilestoneAudio.Start(((SceneTree)Engine.GetMainLoop()).Root, silent, 0f);
            Check(sound.IsInsideTree() && sound.Playing, "silent pickup sound did not start");
            sound.Stop();
            sound.EmitSignal(AudioStreamPlayer.SignalName.Finished);
            Check(sound.IsQueuedForDeletion(), "pickup sound not cleaned up");
        }
        GD.Print("[CombatCheck] Qi: armor 8/10 without marks, 4+1 across turns, 36 -> 7 marks; pickup cue once, mute and silent player cleanup passed");
        await Clear();
        enemy = combat.Enemies.Single();
        p.AddRelicInternal(ModelDb.Relic<XiDi>().ToMutable(), silent:true);
        p.AddRelicInternal(ModelDb.Relic<HuDi>().ToMutable(), silent:true);
        async Task Submit(QiCommand action)
        {
            Check(QiAction.Submit(p, action, action is QiCommand.Vent or QiCommand.Split ? enemy : null), "action not queued: " + action);
            await RunManager.Instance.ActionExecutor.FinishedExecutingActions().WaitAsync(TimeSpan.FromSeconds(4));
        }
        var wind = await Put<StartGust>(PileType.Hand);
        var hand = await Put<StartStoneSkin>(PileType.Hand);
        picker.PrepareToSelect(new[] {0});
        await Submit(QiCommand.Absorb);
        Check(!QiSea.CanAbsorb(p) && hand.Pile == s.Hand && QiSea.Held(p).SequenceEqual([wind]), "Xi hand absorption");
        CardModel[] bank = [await Put<StartQiGuard>(), await Put<StartQiGuard>(), await Put<StartQiFist>(),
            await Put<StartPoint>(), await Put<StartBud>(), await Put<Wound>()];
        var lastCard = await Put<StartQiFist>();
        picker.PrepareToSelect(new[] {6});
        await Submit(QiPanel.CheckClick(p, MouseButton.Left));
        Check(lastCard.Pile == s.Hand && QiSea.Charges(p) == 0 && QiSea.Count(p) == 7 && QiSea.Kinds(p) == 5,
            "synchronized take: " + string.Join(',', QiSea.Held(p).Select(QiSea.Flavor)));
        await QiPanel.CheckHud(p);
        hp = enemy.CurrentHp;
        picker.PrepareToSelect(Array.Empty<int>());
        await Submit(QiCommand.Split);
        Check(QiSea.CanVent(p) && hp == enemy.CurrentHp && QiSea.Count(p) == 7, "split cancellation spent a vent");
        picker.PrepareToSelect(new[] {0});
        await Submit(QiCommand.Split);
        Check(QiSea.CanVent(p) && wind.Pile == s.DiscardPile && hp - enemy.CurrentHp == 3 &&
            QiSea.Held(p).SequenceEqual(bank) && QiSea.Charges(p) == 1, "paired domain refund and wind charge");
        await CreatureCmd.SetCurrentHp(me, me.MaxHp - 4);
        var energy = s.Energy;
        // Hu Di also has a fast full exhale; no six-card confirmation grid.
        await Submit(QiPanel.CheckClick(p, MouseButton.Right));
        Check(!QiSea.CanVent(p) && QiSea.Count(p) == 0 && hp - enemy.CurrentHp == 25 &&
            s.Energy == energy + 1 && me.CurrentHp == me.MaxHp - 3 && enemy.HasPower<WeakPower>(), "second split aspects");
        Check(bank.All(c => c.Pile == s.DiscardPile) && !QiAction.Submit(p, QiCommand.Vent, enemy), "third vent");
        GD.Print("[CombatCheck] Qi Sea: 31 in one grant, native queue, absorb, cancel, split, return, Wind/Blade/Vital/Primal/Tainted passed");

        await CombatSmokeCheck.NextPlayerTurn(p, combat);
        await Clear();
        var shell = await Put<QiJiaGu>(PileType.Discard);
        picker.PrepareToSelect(new[] {0});
        await Submit(QiCommand.Absorb);
        Check(QiSea.Held(p).Single() == shell && me.Block == 4, "Xi discard absorption or per-turn reset");
        var earth = await Put<StartStoneSkin>();
        await QiSea.Swallow(ctx, p, [earth]);
        await PowerCmd.Apply<WuLiangQiHaiPower>(ctx, me, 1, me, null);
        Check(QiSea.CanKeep(p), "first vent should offer preservation");
        await Submit(QiCommand.Vent);
        Check(me.Block == 9 && QiSea.Count(p) == 0 && shell.Pile == s.DiscardPile, "Aegis or quick full exhale");
        await QiSea.Swallow(ctx, p, [earth]);
        Check(QiSea.CanVent(p) && !QiSea.CanKeep(p) && !QiSea.CanSplit(p), "refunded vent must not offer a second preservation");
        await Clear();
        await PlayerCmd.GainEnergy(6, p);
        await Play(await Put<DaQiXianGu>(PileType.Hand));
        var payload = await Put<StartPoint>();
        var stone = await Put<StartStoneSkin>();
        await Put<StartQiGuard>();
        hp = enemy.CurrentHp;
        picker.PrepareToSelect(new[] {2});
        await Submit(QiCommand.Inhale);
        Check(hp - enemy.CurrentHp == 6 && QiSea.Kinds(p) == 2, "great qi should see two newly arrived types");
        var medicine = await Put<HuaQiXianGu>(PileType.Hand);
        picker.PrepareToSelect(new[] {1});
        await Play(medicine);
        Check(me.Block == 12 && stone.Pile == s.DiscardPile && QiSea.Held(p).Single() == payload,
            "transformation must release only the chosen skill");
        var friend = await CreatureCmd.Add<MegaCrit.Sts2.Core.Models.Monsters.BigDummy>(combat);
        await Play(await Put<FengQiGu>(PileType.Hand, true));
        Check(enemy.GetPowerAmount<WeakPower>() == 1 && friend.GetPowerAmount<WeakPower>() == 1, "spread to other enemies");
        await PowerCmd.Apply<WeakPower>(ctx, enemy, 1, me, null);
        Check(friend.GetPowerAmount<WeakPower>() == 1, "spread must not recur");
        GD.Print("[CombatCheck] Qi Sea: Xi discard, Aegis, quick exhale, single preservation, Great Qi, Transformation and Custom passed");
        // This fixture's next encounter checks only the cost waiver. Do not
        // leave a pending ripe-fruit choice for its unrelated setup.
        p.RemoveRelicInternal(p.GetRelic<QiGongGuo>()!, silent:true);
    }
}
#endif
