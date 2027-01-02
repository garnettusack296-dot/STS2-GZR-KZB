#if COMBAT_CHECK
using Godot;
using GZR_KZB.Cards;
using GZR_KZB.Core;
using GZR_KZB.Powers;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Encounters.Mocks;
using MegaCrit.Sts2.Core.Models.Monsters;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.TestSupport;
using MegaCrit.Sts2.Core.ValueProps;
using Strike = MegaCrit.Sts2.Core.Models.Cards.StrikeIronclad;

namespace GZR_KZB.Relics;

// Isolated, first-turn MockMonsterEncounter. Keep permanent acquisition, real
// payments and live power changes distinct from the registration assertions.
internal static class WildBCheck
{
    private static void Check(bool ok, string reason)
    {
        if (!ok) throw new InvalidOperationException("WildB: " + reason);
    }

    private static void Registry()
    {
        Type[] expected = [typeof(BlankBambooSlip), typeof(PurpleMountainRecord), typeof(ConstellationBoard),
            typeof(FrayedPurse), typeof(CutpurseGlove), typeof(InvisiblePocket), typeof(HalfRedThread), typeof(FoxtailGrass),
            typeof(GiantSunDiceCup), typeof(ChippedSquare), typeof(PairedStones), typeof(LimitlessGambit), typeof(HourSand),
            typeof(YearlingFang), typeof(RiverRipple), typeof(ChameleonScale), typeof(BeastKingTusk), typeof(RecklessTotem),
            typeof(BambooWineJar), typeof(GreasyChopsticks), typeof(GluttonFeast), typeof(StrawSandals), typeof(ScholarInkstone),
            typeof(EmperorCityFresco), typeof(FurnaceAsh), typeof(HairyManBellows), typeof(LongHairLid), typeof(WornWhip),
            typeof(BeastBowl), typeof(WolfKingOrder), typeof(GuidingIncense), typeof(SpectralWick), typeof(MyriadSoulLamp),
            typeof(HollowGourd), typeof(AgarwoodStopper), typeof(PrimordialBreath)];
        var models = ModelDb.AllRelics.Where(r => expected.Contains(r.GetType())).ToDictionary(r => r.GetType());
        var allow = MainDaoResonanceSystem.WithHeirlooms(_ => true, []);
        var veto = MainDaoResonanceSystem.WithHeirlooms(_ => false, [GuZhenRenTags.JianDao]);
        Check(models.Count == 36, "expected 36 distinct registered finds");
        for (int i = 0; i < expected.Length; i++)
        {
            var model = models[expected[i]];
            Check(model is FieldRelic && allow(model) && !veto(model) &&
                model.Rarity is RelicRarity.Common or RelicRarity.Uncommon or RelicRarity.Rare or RelicRarity.Shop,
                $"drop rules {model.Id}");
            var icon = expected[i].GetProperty("IconFileName", System.Reflection.BindingFlags.NonPublic |
                System.Reflection.BindingFlags.Instance)?.GetValue(model);
            Check(icon as string == "Wonder" + (31 + i), $"wrong icon index {model.Id}: {icon}");
        }
    }

    internal static async Task Run(Player p, CombatState combat)
    {
        Registry();
        var context = new ThrowingPlayerChoiceContext();
        var body = p.Creature;
        var s = p.PlayerCombatState!;
        var foe = combat.Enemies.Single();
        var selector = new TestCardSelector();
        using var stack = CardSelectorStack.SetTestSelector(selector);
        Check(combat.Encounter is MockMonsterEncounter && s.TurnNumber == 1, "expected new mock encounter");

        async Task Clear()
        {
            if (s.AllCards.Any()) await CardPileCmd.RemoveFromCombat(s.AllCards.ToArray(), skipVisuals: true);
            if (body.Block > 0) await CreatureCmd.LoseBlock(context, body, body.Block, null);
            s.ResetEnergy();
        }
        async Task<T> Put<T>(PileType pile = PileType.Hand) where T : CardModel
        {
            var c = combat.CreateCard<T>(p);
            await CardPileCmd.Add(c, pile, CardPilePosition.Bottom, skipVisuals:true);
            Check(c.Pile?.Type == pile, $"{c.Id} rejected by {pile}; actual={c.Pile?.Type}, hand={s.Hand.Cards.Count}");
            return c;
        }
        async Task Play(CardModel c, bool automatic = false)
        {
            var target = c.TargetType == TargetType.AnyEnemy ? foe : null;
            Check(c.Pile == s.Hand && c.CanPlayTargeting(target),
                $"cannot play {c.Id}: pile={c.Pile?.Type}, energy={s.Energy}, cost={c.EnergyCost.GetResolved()}, target={target?.CurrentHp}");
            ResourceInfo paid = default;
            if (!automatic)
            {
                var (energy, stars) = await c.SpendResources();
                paid = new ResourceInfo { EnergySpent = energy, EnergyValue = energy, StarsSpent = stars, StarValue = stars };
            }
            await c.OnPlayWrapper(context, target, automatic, paid, true).WaitAsync(TimeSpan.FromSeconds(4));
        }
        async Task Open<T>() where T : OpeningFind
        {
            var find = await RelicCmd.Obtain<T>(p);
            await find.BeforeHandDraw(p, context, combat);
            await find.BeforeHandDraw(p, context, combat);
        }

        await Clear();
        int gold = p.Gold;
        await RelicCmd.Obtain<FrayedPurse>(p);
        Check(p.Gold == gold + 23, "purse pickup");
        await RelicCmd.Obtain<ChippedSquare>(p);
        await RelicCmd.Obtain<PairedStones>(p);
        await RelicCmd.Obtain<LimitlessGambit>(p);
        await Play(await Put<Strike>());
        await Play(await Put<StartCharge>(), true);
        Check(body.Block == 0, "automatic attack counted");
        await Play(await Put<Strike>());
        Check(body.Block == 4, "second manual attack");
        await Play(await Put<Strike>());
        Check(s.Energy == 0 && body.Block == 9 && foe.GetPowerAmount<WeakPower>() == 1 &&
            foe.GetPowerAmount<VulnerablePower>() == 1, "third attack or final energy");
        await Clear();
        await RelicCmd.Obtain<CutpurseGlove>(p);
        await RelicCmd.Obtain<InvisiblePocket>(p);
        var source = await Put<StartPurse>();
        var play = new CardPlay { Card = source, Player = p, Target = foe, ResultPile = PileType.Discard,
            Resources = default, IsAutoPlay = false, PlayIndex = 0, PlayCount = 1 };
        await Theft.TakeBlock(context, play, 1);
        Check(body.Block == 0, "empty target generated stolen block");
        await CreatureCmd.GainBlock(foe, 4, ValueProp.Unpowered, null);
        await Theft.TakeBlock(context, play, 2);
        await Theft.TakeBlock(context, play, 2);
        Check(body.Block == 9 && foe.Block == 0, "partial theft or repeated glove");
        await Theft.Snatch(context, play);
        Check(s.Hand.Cards.OfType<StolenMove>().Select(c => c.Id).Distinct().Count() == 2, "distinct stolen moves");
        await Theft.Snatch(context, play);
        Check(s.Hand.Cards.OfType<StolenMove>().Count() == 3, "pocket triggered twice");
        await Clear();
        var beforeLuck = LuckRoll.Stock(p);
        await RelicCmd.Obtain<FoxtailGrass>(p);
        await RelicCmd.Obtain<GiantSunDiceCup>(p);
        for (var i = 0; i < 3; i++) await WildBHooks.Rolled(context, p, 0);
        Check(LuckRoll.Stock(p) == beforeLuck + 2, "two missed rolls");
        // Rank-six Yin Yun is unique. Return the same physical card rather
        // than asking the parent to admit a second copy into combat.
        var beforeEnergy = s.Energy;
        var artifacts = body.GetPowerAmount<ArtifactPower>();
        var luck = await Put<YinYunGu>();
        luck.DynamicVars["Chance"].BaseValue = 300m - LuckRoll.Effective(p, 0m);
        await Play(luck);
        Check(luck.Pile == s.DiscardPile && s.Energy == beforeEnergy && body.GetPowerAmount<ArtifactPower>() == artifacts + 3,
            "first triple roll did not return exactly one energy");
        await CardPileCmd.Add(luck, PileType.Hand, skipVisuals: true);
        await Play(luck);
        Check(luck.Pile == s.DiscardPile && s.Energy == beforeEnergy - 1 && body.GetPowerAmount<ArtifactPower>() == artifacts + 6,
            "second triple roll should still grant Artifact but not refund energy");
        GD.Print("[CombatCheck] WildB: 36 finds, unrestricted drops, paid sequence, stolen moves and luck passed");

        await Clear();
        await RelicCmd.Obtain<RiverRipple>(p);
        var doomed = await CreatureCmd.Add<BigDummy>(combat);
        var timer = await PowerCmd.Apply<KeHenDelayPower>(context, doomed, 3, body, null);
        timer!.StoredDamage = 23;
        await PowerCmd.Apply<OpeningDelayPower>(context, doomed, 1, body, null);
        await CreatureCmd.Kill(doomed);
        Check(foe.Powers.OfType<KeHenDelayPower>().Any(t => t.Applier == body && t.Amount == 3 && t.StoredDamage == 23) &&
            foe.Powers.OfType<OpeningDelayPower>().Any(t => t.Applier == body && t.Amount == 1), "independent transferred timers");
        await RelicCmd.Obtain<RecklessTotem>(p);
        var material = await Put<Strike>();
        var initial = body.GetPowerAmount<JianDaoDaoHenPower>();
        for (var i = 0; i < 2; i++)
        {
            await PowerCmd.Apply<BianHuaDaoDaoHenPower>(context, body, 1, body, null);
            await DaoHenRestoration.ConvertAll<JianDaoDaoHenPower>(context, material);
        }
        Check(body.GetPowerAmount<JianDaoDaoHenPower>() == initial + 3, "conversion not counted once per path");
        await RelicCmd.Obtain<HairyManBellows>(p);
        await RelicCmd.Obtain<LongHairLid>(p);
        await Open<FurnaceAsh>();
        Check(Refine.Heat(body) == 1, "first-deal ember");
        await Refine.Add(context, material, 2);
        Check(Refine.Heat(body) == 1 && s.Hand.Cards.OfType<ChiRenToken>().Count() == 1 &&
            s.Hand.Cards.OfType<YuYiToken>().Count() == 1, "first forge pair and ember");
        await Refine.Add(context, material, 2);
        Check(Refine.Heat(body) == 0 && s.Hand.Cards.OfType<RefinementToken>().Count() == 3, "second forge paid twice");
        await Clear();
        await RelicCmd.Obtain<GreasyChopsticks>(p);
        var snack = await Put<StartStoneSkin>();
        await Put<Strike>(PileType.Draw);
        await Put<Strike>(PileType.Draw);
        selector.PrepareToSelect(new CardModel[] { snack });
        await Play(await Put<PinChang>());
        Check(snack.Pile == s.ExhaustPile && s.Hand.Cards.Count == 2, "devoured card did not draw two");
        await RelicCmd.Obtain<GluttonFeast>(p);
        var ledger = await RelicCmd.Obtain<ShiDaoDiYun>(p);
        int max = body.MaxHp;
        await ledger.Nourish(1, 1, true, false);
        await ledger.Nourish(1, 1, false, true);
        Check(ledger.MightParts == 2 && ledger.AgilityParts == 1 && ledger.Meals == 2 && body.MaxHp == max + 2,
            "extra portion changed permanent meal or HP count");
        await Clear();
        await RelicCmd.Obtain<ScholarInkstone>(p);
        await RelicCmd.Obtain<EmperorCityFresco>(p);
        var first = await Put<Strike>();
        var second = await Put<Strike>();
        CardCmd.Upgrade(first);
        Check(second.IsUpgraded && first.IsUpgraded, "second card not trained");
        await Play(first);
        Check(s.Hand.Cards.OfType<Strike>().Single(c => c != second) is { IsUpgraded: false } copy &&
            copy.Keywords.Contains(CardKeyword.Exhaust) && copy.EnergyCost.GetResolved() == 0, "fresco copied combat state");
        await Play(second);
        Check(s.Hand.Cards.Count == 1, "second fresco");
        GD.Print("[CombatCheck] WildB: delay, conversion, forging, Taste, Feast and combat upgrades passed");

        await Clear();
        await Open<BlankBambooSlip>();
        Check(body.GetPowerAmount<NianPower>() == 2, "bamboo slip did not grant two Thoughts");
        await RelicCmd.Obtain<YearlingFang>(p);
        var energyBeforeYears = s.Energy;
        await Play(await Put<SuiYingToken>());
        await Play(await Put<SuiYingToken>());
        Check(s.Energy == energyBeforeYears + 1, "Year Shadows refunded more than once");
        await Clear();
        await Open<GuidingIncense>();
        await RelicCmd.Obtain<SpectralWick>(p);
        await RelicCmd.Obtain<MyriadSoulLamp>(p);
        Check(SoulPower.Current(body) == 1, "incense");
        await SoulBeastPower.Rally(context, body, 1);
        await body.GetPower<SoulBeastPower>()!.BeforeSideTurnEnd(context, CombatSide.Player, [body]);
        Check(SoulPower.Current(body) == 3 && !body.HasPower<SoulBeastPower>(), "last beast dispersal");
        var spend = await Put<HunXiaoGu>();
        Check(await SoulPower.Spend(context, spend, 3) && SoulPower.Pressure(body) && SoulPower.Current(body) == 0 &&
            !await SoulPower.Spend(context, spend, 1), "pressure retention created spendable Soul");
        await Clear();
        await RelicCmd.Obtain<HollowGourd>(p);
        await RelicCmd.Obtain<AgarwoodStopper>(p);
        await RelicCmd.Obtain<PrimordialBreath>(p);
        await Put<StartFlurry>(PileType.Draw);
        await Put<StartStoneSkin>(PileType.Draw);
        await Put<StartQiGuard>(PileType.Draw);
        selector.PrepareToSelect(Array.Empty<int>());
        await QiSea.Inhale(context, p);
        Check(QiSea.Depth(p) == 3 && !QiSea.HasInhaled(p), "cancel spent gourd");
        selector.PrepareToSelect(new[] { 1 });
        await QiSea.Inhale(context, p);
        Check(QiSea.Depth(p) == 2 && QiSea.VentDamage(p) == 7 && QiSea.VentDamage(p) == 7, "stopper preview");
        var hp = foe.CurrentHp;
        await QiSea.ManualVent(context, p, foe, false);
        Check(hp - foe.CurrentHp == 7 && QiSea.Count(p) == 0, "actual stopper damage");
        s.IncrementTurnNumber();
        Check(!SoulPower.Pressure(body), "Soul Pressure crossed the turn boundary");
        await Clear();
        await QiSea.Swallow(context, p, [await Put<StartLining>(), await Put<StartBud>(), await Put<StartGust>()]);
        Check(QiSea.Kinds(p) == 3, "three different qi types expected");
        await QiSea.ManualVent(context, p, foe, false);
        s.IncrementTurnNumber();
        await Clear();
        await Put<StartStoneSkin>(PileType.Draw);
        await Put<StartStoneSkin>(PileType.Draw);
        selector.PrepareToSelect(new[] { 0 });
        await QiSea.Inhale(context, p);
        Check(s.Hand.Cards.Count == 2 && s.DrawPile.IsEmpty && QiSea.Count(p) == 0, "third-turn second inhale");
        Check((await RelicCmd.Obtain<HourSand>(p)).ModifyHandDraw(p, 5) == 7, "third-turn draw");
        await Clear();
        var souls = await RelicCmd.Obtain<SoulLedger>(p);
        souls.Pending = true;
        Check(souls.Settle(), "failed settlement");
        var burn = await Put<HunXiaoGu>();
        await SoulPower.Gain(context, body, 3, burn);
        Check(await SoulPower.Spend(context, burn, 3) && SoulPower.Pressure(body), "lamp did not relight");
        s.IncrementTurnNumber();
        await SoulPower.Gain(context, body, 3, burn);
        Check(await SoulPower.Spend(context, burn, 3) && !SoulPower.Pressure(body), "third light");
        GD.Print("[CombatCheck] WildB: Soul costs, threshold expiry, canceled Inhale, Vent preview and second Inhale passed");

        await Clear();
        await RelicCmd.Obtain<ConstellationBoard>(p);
        var a = await Put<StartStoneSkin>(PileType.Draw);
        var b = await Put<StartFlurry>(PileType.Draw);
        var c = await Put<StartBud>(PileType.Draw);
        await Play(await Put<StartStoneSkin>());
        await Play(await Put<StartStoneSkin>());
        Check(s.DrawPile.Cards.Count == 3, "early skill selection");
        selector.PrepareToSelect(new[] { 1 });
        await Play(await Put<StartStoneSkin>());
        Check(b.Pile == s.Hand && s.DrawPile.Cards.SequenceEqual([a, c]), "third skill reordered other cards");
        await Clear();
        await RelicCmd.Obtain<PurpleMountainRecord>(p);
        await Play(await Put<StartRetort>());
        int thoughts = body.GetPowerAmount<NianPower>() + 3 * body.GetPowerAmount<YiPower>();
        await Play(await Put<StartThink>());
        Check(body.GetPowerAmount<NianPower>() + 3 * body.GetPowerAmount<YiPower>() == thoughts + 4,
            "Wisdom pair should award one Thought from Think and one Will from the relic");

        var bowl = await RelicCmd.Obtain<BeastBowl>(p);
#if MY_GUZHENREN
        var book = (Gu.NuLiGu)p.RunState.CreateCard(ModelDb.Card<Gu.NuLiGu>(), p);
        p.Deck.AddInternal(book, silent: true);
        book.SlaveRosterData = "BigDummy:5:;BigDummy:7:";
        Check(bowl.Feed() && book.SlaveRosterData == "BigDummy:13:;BigDummy:7:", "Kai front retainer heal");
        book.SlaveRosterData = "";
#else
        var book = (YuLangGu)p.RunState.CreateCard(ModelDb.Card<YuLangGu>(), p);
        p.Deck.AddInternal(book, silent: true);
        var id = ModelDb.Monster<ShrinkerBeetle>().Id;
        book.SaveRoster([new RetainerRecord(id, 5, 30, 8), new RetainerRecord(id, 7, 30, 8)]);
        Check(bowl.Feed() && book.Roster is [{Hp:13}, {Hp:7}], "front retainer heal");
        book.SaveRoster([]);
#endif
        await RelicCmd.Obtain<WolfKingOrder>(p);
        var enemy = await CreatureCmd.Add<ShrinkerBeetle>(combat);
        await CreatureCmd.SetCurrentHp(enemy, 4);
#if MY_GUZHENREN
        await PowerCmd.Apply<NuYiPower>(context, enemy, 4, body, book);
        await enemy.GetPower<NuYiPower>()!.AfterSideTurnStart(CombatSide.Enemy, [enemy], combat);
#else
        await Retinue.Capture(enemy, p);
#endif
        var recruit = WildBHooks.Retainers(p).Single();
        Check(recruit.CurrentHp == 4 + Math.Ceiling(recruit.MaxHp / 5m), "recruit did not receive 20% heal");
        GD.Print("[CombatCheck] WildB: third Skill, Wisdom pair, front roster and first recruit passed");
    }
}
#endif
