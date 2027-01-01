#if COMBAT_CHECK
using Godot;
using GZR_KZB.Cards;
using GZR_KZB.Powers;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Monsters;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.TestSupport;
using MegaCrit.Sts2.Core.ValueProps;

namespace GZR_KZB.Core;

internal static class OpeningPlayCheck
{
    internal static async Task Run(Player player, CombatState combat)
    {
        var context = new ThrowingPlayerChoiceContext();
        var state = player.PlayerCombatState!;
        var me = player.Creature;
        var enemy = combat.Enemies.Single();
        var original = player.Deck.Cards.ToArray();
        int Damage() => enemy.MaxHp - enemy.CurrentHp;
        void Check(bool ok, string reason)
        {
            if (!ok) throw new InvalidOperationException($"Opening combat: {reason}; damage={Damage()}, block={me.Block}, hp={me.CurrentHp}, energy={state.Energy}, hand={state.Hand.Cards.Count}");
        }
        async Task<CardModel> Put(CardModel model, PileType pile = PileType.Hand, bool plus = false)
        {
            var card = combat.CreateCard(model, player);
            if (plus) { card.UpgradeInternal(silent:true); card.FinalizeUpgradeInternal(); }
            await CardPileCmd.Add(card, pile, CardPilePosition.Top, skipVisuals:true);
            return card;
        }
        async Task Use(CardModel card, Creature? target = null)
        {
            var aim = card.TargetType == TargetType.AnyEnemy ? target ?? enemy : null;
            Check(card.Pile == state.Hand && card.CanPlayTargeting(aim), "unplayable " + card.Id);
            var (energy, stars) = await card.SpendResources();
            var payment = new ResourceInfo { EnergySpent = energy, EnergyValue = energy, StarsSpent = stars, StarValue = stars };
            await card.OnPlayWrapper(context, aim, false, payment, true).WaitAsync(TimeSpan.FromSeconds(4));
            if (card is OpeningCard)
            {
                var opener = card.EnergyCost.Canonical == 0;
                Check(energy == (opener ? 0 : 1) && card.Pile == (opener ? state.ExhaustPile : state.DiscardPile),
                    $"{card.Id} spent {energy}, pile={card.Pile?.Type}");
            }
        }
        async Task Play<T>(bool plus = false) where T : CardModel => await Use(await Put(ModelDb.Card<T>(), plus:plus));
        async Task Reset(int draw = 2)
        {
            await CardPileCmd.RemoveFromCombat(state.AllCards.ToArray(), skipVisuals:true);
            foreach (var creature in new[]{me, enemy})
            {
                foreach (var power in creature.Powers.ToArray())
                    if (creature.Powers.Contains(power)) await PowerCmd.Remove(power);
                if (creature.Block > 0) await CreatureCmd.LoseBlock(context, creature, creature.Block, null);
                if (creature.CurrentHp < creature.MaxHp) await CreatureCmd.SetCurrentHp(creature, creature.MaxHp);
            }
            state.ResetEnergy();
            for (var i=0; i<draw; i++) await Put(ModelDb.Card<Gu.YueGuangGu>(), PileType.Draw);
        }

        await Reset();
        await Play<StartCricket>();
        Check(me.Block == 8, "first play");
        await Play<StartCricket>();
        Check(me.Block == 14, "second play");
        await Reset();
        await Play<StartBoar>(); await Play<StartStoneSkin>(); await Play<StartFlurry>(); await Play<StartFist>();
        Check(Damage() == 18 && me.Block == 7, "Flower Boar, two hits and guarded punch");
        await Reset();
        await Play<StartPoint>(); await Play<StartEdge>(); await Play<StartStab>();
        Check(Damage() == 17 && me.Block == 2, "two sword hits must each receive both marks");
        await Reset();
        await Play<StartRecall>(); await Play<StartRetort>(); await Play<StartThink>();
        Check(me.GetPower<YiPower>()?.Amount == 1 && me.Block == 6, "skill/attack/skill → Will");
        await Reset();
        await Play<StartCharge>(); await Play<StartClaw>(); await Play<StartScale>();
        Check(Damage() == 16 && me.Block == 8, "borrowing a different path");
        await Reset();
        await Play<StartPrick>(); await Play<StartBind>(); await Play<StartVendetta>();
        Check(me.CurrentHp == me.MaxHp-1 && me.Block == 11 && Damage() == 9, "shared blood trigger");
        await Reset();
        await CreatureCmd.SetCurrentHp(me,1);
        await Play<StartPrick>(true);
        Check(me.CurrentHp == 1 && me.Block == 5 && state.Hand.IsEmpty, "last HP protection");
        await Reset();
        await Play<StartGather>(); await Play<StartShield>(); await Play<StartRend>();
        Check(Damage()==7 && SoulPower.Current(me)==3,"Rend dropped below Pressure");
        await Play<StartShield>();
        state.ResetEnergy();
        await Play<StartRend>();
        Check(Damage()==17 && SoulPower.Current(me)==3,"Rend did not spend surplus");
        await Reset();
        await Play<GuangYinGu>(); await Play<StartDelay>(); await Play<StartDial>();
        Check(enemy.GetPower<OpeningDelayPower>()?.Amount == 1, "blade countdown");
        await Use(state.Hand.Cards.OfType<ShunXiToken>().Single());
        Check(Damage()==15 && me.Block==11 && !enemy.HasPower<OpeningDelayPower>(),"Instant / blade / bonus");
        await Reset();
        await Play<StartHearth>(); await Play<StartHearth>(); await Play<StartHammer>();
        Check(Refine.Heat(me)==0 && state.Hand.Cards.OfType<ChiRenToken>().Count()==1,"unlit basic furnace");
        await Reset();
        await Play<ShengLianGu>(); await Play<StartHammer>(); await Play<StartHearth>();
        Check(Refine.Heat(me)==1 && state.Hand.Cards.OfType<ChiRenToken>().Count()==1,"both basics should fuel themselves exactly once");
        await Play<Gu.YuPiGu>();
        Check(Refine.Heat(me)==2 && state.Energy==0,"hammer and hearth spent the off-path trigger or Vital cost energy");
        await Reset();
        var hammer = await Put(ModelDb.Card<StartHammer>());
        var moonlight = await Put(ModelDb.Card<Gu.YueGuangGu>());
        await Play<ShengLianGu>();
        Check(!hammer.IsUpgraded && moonlight.IsUpgraded,"Vital should favor Moonlight over a Refinement Basic");
        await Use(hammer); await Use(state.Hand.Cards.OfType<ChiRenToken>().Single()); await Use(moonlight);
        Check(Damage()==25 && state.Energy==1 && Refine.Heat(me)==1,"Hammer, Blade and upgraded Moonlight preview");
        await Reset();
        await Play<Gu.XiaoGuangGu>(); await Play<StartPrism>(); await Play<StartBeam>();
        Check(Damage()==10 && me.Block==8 && state.Hand.IsEmpty && me.GetPowerAmount<ShanYaoPower>()==1 &&
              !me.HasPower<RefractionPower>(),"old Shine spent, single-target Refraction and fresh Shine");
        await Reset();
        await Play<StartLining>(); await Play<StartIronSkin>(); await Play<StartRivet>();
        Check(Damage()==9 && me.Block==12,"layering");
        await Reset();
        var plant = await Put(ModelDb.Card<StartSprout>());
        await Play<DiLiGu>(); await Use(plant);
        Check(me.HasPower<HuiChunPower>() && state.Hand.Cards.Count==1,"Earth with Wood present");
        await Reset();
        await Play<StartForest>(); await Play<StartGust>();
        Check(Damage()==8 && me.Block==5,"extra Wind draw");
        await Reset();
        await Play<StartSquare>(); await Play<StartCircle>(); await Play<StartStraighten>();
        Check(state.Hand.Cards.Single() is StartCircle && me.Block==8,"pair from discard and recover");
        await Reset();
        var hone = await Put(ModelDb.Card<StartHone>());
        await Play<StartRelic>(); await Play<StartCocoon>(); await Play<StartHatch>(); await Use(hone);
        Check(Damage()==20 && me.Block==11 && hone.IsUpgraded,"hold the upgraded attack for Will");
        await Reset();
        hone = await Put(ModelDb.Card<StartHone>());
        await Play<StartRelic>(); await Use(hone); await Play<StartCocoon>(); await Play<StartHatch>();
        Check(Damage()==17 && me.Block==9 && hone.IsUpgraded,"playing the upgraded card first must spend its hand slot");
        await Reset();
        await Play<StartBrew>(); await Play<StartCarve>();
        Check(Damage()==9 && me.Block==2,"Carve must read Vigor before attacking and grant Block once");
        await Reset();
        await Play<StartCarve>();
        Check(Damage()==7 && me.Block==0,"unseasoned Carve");
        await Reset();
        await CreatureCmd.GainBlock(enemy, 1, ValueProp.Unpowered, null);
        await Play<StartPurse>(); await Play<StartDust>(); await Play<StartExploit>();
        Check(Damage()==18 && me.Block==1 && state.Hand.Cards.OfType<StolenMove>().Count()==1,
            "theft copied missing Block or failed to use the held move instead of Weak");
        await Reset();
        await Play<StartFortune>();
        Check(me.Block == 4 && state.Hand.Cards.Count == 1 && state.DrawPile.Cards.Count == 1,"Primer must block and draw");
        await Play<StartTakeLot>();
        Check(state.Hand.Cards.Count == 2 && state.DrawPile.IsEmpty && Damage() == 7,"Take Lot must still draw");
        await Reset();
        foreach (var model in new CardModel[]{ModelDb.Card<StartDrawLot>(),ModelDb.Card<StartSmallBet>()})
        {
            var card = (OpeningRoll)await Put(model);
            card.IncreaseBaseChance(175);
            await Use(card);
        }
        Check(Damage()==15 && me.Block==14,"200% must repeat only the extra effect");
        await Reset(1);
        var chosen = state.DrawPile.Cards.Single();
        var palm = await Put(ModelDb.Card<StartQiPalm>(), PileType.Draw);
        var inhale = new TestCardSelector();
        inhale.PrepareToSelect(new[] { chosen });
        using (CardSelectorStack.SetTestSelector(inhale)) await Play<StartQiBreath>();
        Check(chosen.Pile == state.Hand && QiSea.Held(player).SequenceEqual([palm]) && Damage() == 2 && me.Block == 3,
            "Breath must draw the chosen card and trigger the skipped Palm exactly once");
        await Play<StartQiFist>(); await Play<StartQiGuard>();
        Check(Damage() == 10 && me.Block == 11, "Qi bonuses after inhaling into a nonempty sea");
        await QiSea.Release(context, player, [palm]);
        GD.Print("[CombatCheck] Opening plays: core combinations passed");

        foreach(var ash in new[]{true,false})
        {
            await Reset();
            var fuel = await Put(ash ? ModelDb.Card<StartAsh>() : ModelDb.Card<StartCharcoal>(), plus:true);
            var selector = new TestCardSelector();
            selector.PrepareToSelect(new[]{fuel});
            using var choice=CardSelectorStack.SetTestSelector(selector);
            await Play<HuoGu>();
            Check(fuel.Pile == state.ExhaustPile && me.Block==(ash?4:2) && enemy.GetPower<FenShaoPower>()?.Amount==(ash?1:2),
                $"fuel {fuel.Id}, layer {enemy.GetPower<FenShaoPower>()?.Amount}");
        }
        await Reset();
        await Play<StartCharcoal>(true);
        Check(me.Block==2 && enemy.GetPower<FenShaoPower>()?.Amount==1,"played charcoal triggered twice");
        await Reset();
        await Play<StartRibs>(); await Play<StartSpike>();
        Check(me.GetPower<ThornsPower>()?.Amount==1 && Damage()==9,"temporary thorns");
        // A grant from Root at the start of a new turn is not leftover Block.
        // Use copies already in the draw pile when the native clear hook runs.
        foreach (bool keep in new[]{false,true})
        {
            await Reset(5);
            var punch=await Put(ModelDb.Card<StartRammer>(),PileType.Draw);
            await PowerCmd.Apply<ThornsPower>(context,me,2,me,null);
            await Play<StartRibs>();
            await Play<StartRoot>();
            if (keep) await Play<StartPit>();
            await CombatSmokeCheck.NextPlayerTurn(player,combat);
            Check(me.GetPower<ThornsPower>()?.Amount==2,"temporary thorns took permanent stacks");
            Check(punch.Pile == state.Hand && me.Block == (keep?4:2),$"next turn Block, retained={keep}");
            await CreatureCmd.LoseBlock(context,me,me.Block,null);
            var prior=enemy.CurrentHp;
            await Use(punch);
            Check(prior-enemy.CurrentHp==(keep?10:7),$"old vs fresh Block, retained={keep}, hit={prior-enemy.CurrentHp}");
        }
        await Reset();
#if !MY_GUZHENREN
        await Play<StartPack>(); await Play<StartPack>(); await Play<StartHunt>();
        Check(me.GetPower<WolfPackPower>()?.Amount==1 && Damage()==9,"pack stacking");
#else
        if(ParentMod.FindType("Cards.NuLiGu") is { } slave)
        {
            var model=ModelDb.AllCards.Single(c=>c.GetType()==slave);
            var owned=player.RunState.CreateCard(model,player);
            player.Deck.AddInternal(owned,silent:true);
            try
            {
                var capture=await CreatureCmd.Add<BigDummy>(combat);
                await CreatureCmd.SetCurrentHp(capture,6);
                await CreatureCmd.GainBlock(capture,2,ValueProp.Unpowered,null);
                await PowerCmd.Apply<StrengthPower>(context,me,4,me,null);
                await Use(await Put(model),capture);
                await Use(await Put(ModelDb.Card<StartSpare>()),capture);
                Check(capture.CurrentHp==1 && capture.Block==0,$"spared target at {capture.CurrentHp} HP");
                await Use(await Put(ModelDb.Card<StartCutoff>()),capture);
                Check(capture.IsDead,"spare affected a different attack");
            }
            finally {player.Deck.RemoveInternal(owned,silent:true); player.RunState.RemoveCard(owned);}
        }
#endif
        // Every model must also work on its own, including both sides of the upgrade.
        var models=ModelDb.AllCards.OfType<OpeningCard>().ToArray();
        foreach (var model in models)
        foreach (var plus in new[]{false,true})
        {
            await Reset(model is StartQiBreath ? 0 : 2);
            var one=await Put(model,plus:plus);
            var desc=one.GetDescriptionForPile(PileType.Hand);
            Check(!string.IsNullOrWhiteSpace(desc) && !desc.Contains('{') && !desc.Contains("GZR_KZB_CARD_"),"text "+model.Id);
            try {await Use(one);}
            catch(Exception e){throw new InvalidOperationException($"starter {model.Id}, plus={plus}",e);}
        }
        Check(models.Length==84 && player.Deck.Cards.SequenceEqual(original),"all models or deck isolation");
        GD.Print($"[CombatCheck] Opening plays: {models.Length} cards × base/upgrade, fuel, pressure, pursuit, fortune passed");

        // Keep this last: the growth check replaces the disposable fixture with a real opening.
        await SingleKillCheck.Run();
    }
}
#endif
