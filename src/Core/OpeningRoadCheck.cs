#if COMBAT_CHECK
using Godot;
using GZR_KZB.Cards;
using HarmonyLib;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Encounters;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.TestSupport;

namespace GZR_KZB.Core;

// Same seed, Vital and enemy on both sides. No replacement hand, upgrades or free energy.
// This deliberately simple policy measures the opening, not an optimal whole-run win rate.
internal static class OpeningRoadCheck
{
    internal static async Task Run()
    {
        var choices = ModelDb.AllCards.OfType<AbstractBenMingGuCard>().Where(c => OpeningDecks.For(c)!=null)
            .OrderBy(c => c.Id.Entry,StringComparer.Ordinal).ToArray();
        string[] seeds = ["OPENING", "SPRING", "MOON"];
        foreach (var seed in seeds)
        foreach (var vital in choices)
        foreach (var changed in new[]{false,true})
        {
            try { await Fight(vital, changed, seed); }
            catch (Exception ex) { throw new InvalidOperationException($"OpeningRoad {seed} {vital.Id} changed={changed}",ex); }
            finally { RunManager.Instance.CleanUp(); }
        }
        GD.Print($"[CombatCheck] OpeningRoad: {choices.Length * seeds.Length} paired real first fights completed");
    }

    private static async Task Fight(CardModel vital, bool changed, string seed)
    {
        var (p, run) = OpeningDeckCheck.Fresh(seed:seed);
        RunManager.Instance.SetUpNewSingleplayer(run, false);
        if (!changed) AccessTools.Method(typeof(OpeningDeckBridge),"Clear").Invoke(null,null);
        await OpeningDeckCheck.Add(p,vital);
        var deck=p.Deck.Cards.ToArray();
        if (deck.Length!=10 || deck.OfType<OpeningCard>().Any()!=changed || !deck.Any(c=>c.Id==vital.Id))
            throw new InvalidOperationException("incorrect committed deck");
        using var scope = CardSelectorStack.SetTestSelector(new TestCardSelector());
        var combat = await CombatSmokeCheck.EnterEncounter<ShrinkerBeetleWeak>(run);
        var state=p.PlayerCombatState!;
        var me=p.Creature;
        var enemy=combat.Enemies.Single();
        var start=me.CurrentHp;
        var firstHp=enemy.CurrentHp;
        var firstHand=state.Hand.Cards.Select(c=>c.GetType().Name).ToArray();
        if (firstHand.Length!=5 || !state.AllCards.OfType<OpeningCard>().Any() && changed)
            throw new InvalidOperationException("opening hand did not use committed cards");
        var manager=CombatManager.Instance;
        bool Live()=>me.IsAlive && enemy.IsAlive && manager.IsInProgress && !manager.IsEnding;
        int turns=0, played=0, firstDamage=0;
        while (Live() && turns<12)
        {
            turns++;
            for (int i=0;i<12 && Live();i++)
            {
                int incoming=enemy.Monster!.NextMove.Intents.OfType<AttackIntent>().Sum(a=>a.GetTotalDamage([me],enemy));
                int Score(CardModel c) => c switch
                {
                    AbstractBenMingGuCard when c is not HuoGu => 120,
                    _ when c.EnergyCost.GetResolved()==0 => 110,
                    _ when c.Tags.Contains(CardTag.Defend) && incoming > me.Block + 2 => 100,
                    _ when c.Type==CardType.Attack => 90,
                    _ => 30
                };
                var card=state.Hand.Cards.Where(c=>c.CanPlayTargeting(c.TargetType==TargetType.AnyEnemy?enemy:null))
                    .OrderByDescending(Score).FirstOrDefault();
                if (card==null) break;
                var (energy,stars)=await card.SpendResources();
                var paid=new ResourceInfo{EnergySpent=energy,EnergyValue=energy,StarsSpent=stars,StarValue=stars};
                await card.OnPlayWrapper(new ThrowingPlayerChoiceContext(),card.TargetType==TargetType.AnyEnemy?enemy:null,false,paid,true)
                    .WaitAsync(TimeSpan.FromSeconds(4));
                if (card is OpeningCard) played++;
            }
            if (turns==1) firstDamage=firstHp-enemy.CurrentHp;
            if (!Live()) break;
            var round=combat.RoundNumber;
            var done=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            void Started(CombatState c){if(c==combat && c.RoundNumber>round && c.CurrentSide==CombatSide.Player)done.TrySetResult();}
            void Ended(CombatRoom _)=>done.TrySetResult();
            manager.TurnStarted+=Started;
            manager.CombatEnded+=Ended;
            try {manager.SetReadyToEndTurn(p,false);if(Live())await done.Task.WaitAsync(TimeSpan.FromSeconds(5));}
            finally {manager.TurnStarted-=Started;manager.CombatEnded-=Ended;}
        }
        GD.Print($"[OpeningRoad] {vital.GetType().Name} changed={changed} turns={turns} hp={start}->{me.CurrentHp} firstDamage={firstDamage} enemy={enemy.CurrentHp} starters={played} seed={seed} hand={string.Join(',',firstHand)}");
        if(!me.IsAlive || enemy.IsAlive && manager.IsInProgress && !manager.IsEnding || !p.Deck.Cards.SequenceEqual(deck))
            throw new InvalidOperationException("stalled, lost, or combat changed permanent cards");
    }
}
#endif
