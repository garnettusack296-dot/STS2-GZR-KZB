#if COMBAT_CHECK
using Godot;
using GZR_KZB.Cards;
using GZR_KZB.Powers;
using GZR_KZB.Relics;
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
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.ValueProps;

namespace GZR_KZB.Core;

internal static class WildACombatCheck
{
    internal static async Task Run(Player player, CombatState combat, RunState run)
    {
        var ctx = new ThrowingPlayerChoiceContext();
        var body = player.Creature;
        var state = player.PlayerCombatState!;
        var enemy = combat.Enemies.Single();
        int Stacks<T>() where T : PowerModel => body.GetPowerAmount<T>();
        void Check(bool condition, string note)
        {
            if (!condition) throw new InvalidOperationException($"WildA: {note}; turn={state.TurnNumber}, hp={body.CurrentHp}, " +
                $"block={body.Block}, energy={state.Energy}, hand={state.Hand.Cards.Count}, shine={Stacks<ShanYaoPower>()}");
        }
        async Task Clear()
        {
            if (state.AllCards.Any()) await CardPileCmd.RemoveFromCombat(state.AllCards.ToArray(), skipVisuals: true);
            if (body.Block > 0) await CreatureCmd.LoseBlock(ctx, body, body.Block, null);
        }
        async Task NewFight()
        {
            combat = await CombatSmokeCheck.EnterEncounter<MockMonsterEncounter>(run);
            body = player.Creature;
            state = player.PlayerCombatState!;
            enemy = combat.Enemies.Single();
        }
        async Task<T> Put<T>(PileType pile = PileType.Hand) where T : CardModel
        {
            var card = combat.CreateCard<T>(player);
            await CardPileCmd.Add(card, pile, CardPilePosition.Bottom, skipVisuals: true);
            Check(card.Pile?.Type == pile, "place " + card.Id);
            return card;
        }
        async Task Use(CardModel card, Creature target, int cost = 1)
        {
            Check(card.Pile == state.Hand && card.CanPlayTargeting(target), "target " + card.Id);
            var (energy, stars) = await card.SpendResources();
            Check(energy == cost, $"{card.Id} paid {energy} instead of {cost}");
            var paid = new ResourceInfo { EnergySpent = energy, EnergyValue = energy, StarsSpent = stars, StarValue = stars };
            await card.OnPlayWrapper(ctx, target, false, paid, true).WaitAsync(TimeSpan.FromSeconds(4));
        }

        await Clear();
        var max = body.MaxHp;
        await CreatureCmd.SetCurrentHp(body, 2);
        await RelicCmd.Obtain<DriedBloodPearl>(player);
        Check(body.MaxHp == max + 8 && body.CurrentHp == 9, "low-HP pickup must not kill");
        await RelicCmd.Obtain<NineLeafRoot>(player);
        Check(body.CurrentHp == 21, "grass root pickup");
        await RelicCmd.Obtain<BloodPoolBrick>(player);
        var urn = await RelicCmd.Obtain<BloodSeaUrn>(player);
        var costCard = await Put<StartPrick>();
        var hp = body.CurrentHp;
        const ValueProp payment = ValueProp.Unblockable | ValueProp.Unpowered;
        await CreatureCmd.Damage(ctx, body, 1, payment, enemy);
        Check(body.Block == 0, "enemy damage counted as an HP cost");
        await CreatureCmd.Damage(ctx, body, 3, payment, costCard, null);
        Check(body.Block == 4 && Stacks<VigorPower>() == 0 && urn.DisplayAmount == 3, "first HP cost");
        await CreatureCmd.Damage(ctx, body, 3, payment, costCard, null);
        Check(body.Block == 4 && Stacks<VigorPower>() == 5 && body.CurrentHp == hp - 5 && !urn.ShowCounter, "second HP cost");
        await RelicCmd.Obtain<DeadwoodSprig>(player);
        await PowerCmd.Apply<HuiChunPower>(ctx, body, 2, body, null);
        var spring = body.GetPower<HuiChunPower>()!;
        hp = body.CurrentHp;
        await spring.AfterEnergyReset(player);
        Check(body.CurrentHp == hp + 5, "first Renewal");
        await spring.AfterEnergyReset(player);
        Check(body.CurrentHp == hp + 7, "second Renewal");
        GD.Print("[CombatCheck] WildA: pickups, enemy vs. paid HP, one Renewal bonus");

        await Clear();
        await RelicCmd.Obtain<EverlitWick>(player);
        await CardCmd.Exhaust(ctx, await Put<StartStoneSkin>(), skipVisuals: true);
        Check(body.Block == 0, "passive Exhaust");
        var burner = await Put<HuoGu>();
        ctx.PushModel(burner);
        try
        {
            await CardCmd.Exhaust(ctx, await Put<StartStoneSkin>(), skipVisuals: true);
            await CardCmd.Exhaust(ctx, await Put<StartStoneSkin>(), skipVisuals: true);
        }
        finally { ctx.PopModel(burner); }
        Check(body.Block == 3, "active hand Exhaust counted twice or not at all");

        await Clear();
        await RelicCmd.Obtain<ReedChime>(player);
        await RelicCmd.Obtain<VerdantPlume>(player);
        await RelicCmd.Obtain<GaleCanopy>(player);
        await RelicCmd.Obtain<AncientTreeRings>(player);
        var oldEnergy = state.Energy;
        hp = enemy.CurrentHp;
        for (var i = 0; i < 4; i++) await CardCmd.Discard(ctx, await Put<StartStoneSkin>());
        Check(enemy.CurrentHp == hp - 4 && state.Energy == oldEnergy + 1 && body.Block == 5, "four discards");
        var inDraw = await Put<StartRoot>(PileType.Draw);
        var inDiscard = await Put<StartRoot>(PileType.Discard);
        await CardPileCmd.Shuffle(ctx, player);
        Check(state.Hand.Cards.Count == 1 && WoodGrowth.Bonus(inDraw) == 0 && WoodGrowth.Bonus(inDiscard) == 2,
            "shuffle did not distinguish draw and discard roots");
        await CardPileCmd.Shuffle(ctx, player);
        Check(state.Hand.Cards.Count == 1 && WoodGrowth.Bonus(inDiscard) == 2, "second shuffle paid twice");
        GD.Print("[CombatCheck] WildA: Exhaust source, four discards, mixed-pile shuffle, first draw");

        await NewFight();
        await Clear();
        await PlayerCmd.GainEnergy(15, player);
        await RelicCmd.Obtain<GreyBoneRib>(player);
        await RelicCmd.Obtain<WarBoneWheel>(player);
        await BoneArms.Equip(ctx, await Put<StartRibs>());
        Check(body.GetPower<BoneShellPower>()?.DisplayAmount == 2, "first equip should grant two Shards");
        await PowerCmd.Remove(body.GetPower<BoneShellPower>());
        await BoneArms.Equip(ctx, await Put<StartRibs>());
        Check(body.GetPower<BoneShellPower>()?.DisplayAmount == 0, "second equip paid twice");
        foreach (var count in new[] { 2, 3, 5 })
        {
            var volley = await Put<BoneVolley>();
            volley.Forge(count, 0);
            hp = enemy.CurrentHp;
            await Use(volley, enemy, 0);
            Check(hp - enemy.CurrentHp == 5 * (count >= 3 ? count + 1 : count), $"Volley for {count} Shards");
        }

        // Take the refund first to ensure the prism sees a different instance,
        // rather than relying on a zero reading or on relic registration order.
        await RelicCmd.Obtain<WhiteHeavenSunset>(player);
        await RelicCmd.Obtain<RefractingPrism>(player);
        await ShanYaoPower.Apply(ctx, body, 3, body, null);
        await PowerCmd.Apply<RiGuangPower>(ctx, body, 1, body, null);
        await Use(await Put<DaoGuangGu>(), enemy);
        Check(Stacks<ShanYaoPower>() == 3 && Stacks<RiGuangPower>() == 0 && Stacks<RefractionPower>() == 0, "Sun protection");
        await Use(await Put<DaoGuangGu>(), enemy);
        Check(Stacks<ShanYaoPower>() == 1 && Stacks<RefractionPower>() == 1, "odd Shine refund and prism");
        await ShanYaoPower.Apply(ctx, body, 1, body, null);
        await Use(await Put<DaoGuangGu>(), enemy);
        Check(Stacks<ShanYaoPower>() == 0 && Stacks<RefractionPower>() == 0, "second consumption paid twice");
        GD.Print("[CombatCheck] WildA: Bone Shell re-equip, Volley 2/4/6 hits, Sun and Shine refunds");

        await NewFight();
        await Clear();
        await RelicCmd.Obtain<SwordHone>(player);
        await RelicCmd.Obtain<BoQingShard>(player);
        await RelicCmd.Obtain<InfernoCore>(player);
        await RelicCmd.Obtain<StainedHempCord>(player);
        await RelicCmd.Obtain<KillingStele>(player);
        var kill = await Put<ShaGu>(PileType.Discard);
        var victim = await CreatureCmd.Add<BigDummy>(combat);
        await PowerCmd.Apply<JianHenPower>(ctx, victim, 1, body, null);
        Check(victim.GetPowerAmount<JianHenPower>() == 3, "first Sword Mark");
        await PowerCmd.Apply<JianHenPower>(ctx, victim, 4, body, null);
        Check(victim.GetPowerAmount<JianHenPower>() == 7, "second Sword Mark");
        await PowerCmd.Apply<FenShaoPower>(ctx, victim, 8, body, null);
        await CreatureCmd.SetCurrentHp(victim, 1);
        await CreatureCmd.Damage(ctx, victim, 2, ValueProp.Unpowered, body);
        Check(victim.IsDead && body.Block == 6 && enemy.GetPowerAmount<JianHenPower>() == 5 &&
            enemy.GetPowerAmount<FenShaoPower>() == 6, "kill credit, transfer caps or Burn spread");
        Check(kill.Pile == state.Hand && kill.EnergyCost.GetWithModifiers(CostModifiers.Local) == 0, "Kill Gu recall");
        var second = await CreatureCmd.Add<BigDummy>(combat);
        await PowerCmd.Apply<FenShaoPower>(ctx, second, 2, body, null);
        await CreatureCmd.SetCurrentHp(second, 1);
        await CreatureCmd.Damage(ctx, second, 2, ValueProp.Unpowered, body);
        Check(body.Block == 6 && enemy.GetPowerAmount<FenShaoPower>() == 6, "second kill duplicated the rewards");
        GD.Print("[CombatCheck] WildA: Sword Mark and Burn caps, first kill, Kill Gu recall");

        await RelicCmd.Obtain<AzureOxHorn>(player);
        var lockStone = await RelicCmd.Obtain<StonePadlock>(player);
        await RelicCmd.Obtain<TyrantBracer>(player);
        await RelicCmd.Obtain<HiddenSwordCase>(player);
        await RelicCmd.Obtain<SparkFlint>(player);
        await RelicCmd.Obtain<HandfulOfLoess>(player);
        await RelicCmd.Obtain<RockmanArm>(player);
        await RelicCmd.Obtain<FiveRegionVeins>(player);
        await RelicCmd.Obtain<BeastBoneStrand>(player);
        await RelicCmd.Obtain<FireflyJar>(player);
        await NewFight();
        Check(body.Block == 3 && Stacks<StrengthPower>() == 2 && Stacks<ThornsPower>() == 1 &&
            Stacks<JiTuPower>() == 3 && enemy.GetPowerAmount<FenShaoPower>() == 2, "opening effects");
        await Clear();
        await PlayerCmd.GainEnergy(12, player);
        await Use(await Put<StartFlurry>(), enemy);
        hp = enemy.CurrentHp;
        await Use(await Put<StartCharge>(), enemy);
        Check(hp - enemy.CurrentHp == 11, "Bracer follow-up");
        hp = enemy.CurrentHp;
        await Use(await Put<StartCharge>(), enemy);
        Check(hp - enemy.CurrentHp == 9, "Bracer activated twice");
        var heavy = await Put<StartCharge>();
        CardPlay Paid(int index) => new()
        {
            Card = heavy, Player = player, Target = enemy, IsAutoPlay = false, PlayIndex = index, PlayCount = 2,
            ResultPile = PileType.Discard, Resources = new ResourceInfo { EnergySpent = 2, EnergyValue = 2, StarsSpent = 0, StarValue = 0 }
        };
        for (var i = 0; i < 4; i++) await lockStone.AfterCardPlayed(ctx, Paid(0));
        await lockStone.AfterCardPlayed(ctx, Paid(1));
        Check(Stacks<StrengthPower>() == 2 && lockStone.DisplayAmount == 4, "replay counted as a second payment");
        await lockStone.AfterCardPlayed(ctx, Paid(0));
        Check(Stacks<StrengthPower>() == 3, "fifth paid Attack");
        await Clear();
        var left = await Put<StartEdge>();
        var right = await Put<StartStab>();
        for (var i = 0; i < 12; i++) await Put<StartStoneSkin>(PileType.Draw);
        await PowerCmd.Apply<JiTuPower>(ctx, body, 20, body, null);
        await PowerCmd.Apply<ThornsPower>(ctx, body, 2, body, null);
        await CreatureCmd.GainBlock(body, 16, ValueProp.Unpowered, null);
        await CombatSmokeCheck.NextPlayerTurn(player, combat);
        Check(left.Pile == state.Hand && right.Pile == state.DiscardPile, "leftmost Sword Retain");
        Check(Stacks<StrengthPower>() == 1 && Stacks<ThornsPower>() == 3 && Stacks<ShanYaoPower>() == 1 &&
            Stacks<DexterityPower>() == 2 && body.Block == 16, "temporary stats, retained Block and turn-two Shine");
        await CombatSmokeCheck.NextPlayerTurn(player, combat);
        Check(Stacks<ThornsPower>() == 2 && Stacks<DexterityPower>() == 2 && Stacks<ShanYaoPower>() == 1,
            "expired Thorns, repeated retention or extra Firefly trigger");

        var grave = await RelicCmd.Obtain<NamelessGrave>(player);
        var permanent = (ShaGu)run.CreateCard(ModelDb.Card<ShaGu>(), player);
        await CardPileCmd.Add(permanent, PileType.Deck, skipVisuals: true);
        var oldBonus = permanent.PermanentDamageBonus;
        await grave.AfterCombatVictory(new CombatRoom(ModelDb.Encounter<MockMonsterEncounter>().ToMutable(), run));
        Check(permanent.PermanentDamageBonus == oldBonus, "ordinary victory grew Kill Gu");
        await grave.AfterCombatVictory(new CombatRoom(ModelDb.Encounter<MockEliteEncounter>().ToMutable(), run));
        Check(permanent.PermanentDamageBonus == oldBonus + 1, "Elite victory did not grow Kill Gu");

        var models = player.Relics.OfType<FieldRelic>().ToArray();
        var pool = player.Character.RelicPool.GetUnlockedRelics(player.UnlockState).Select(r => r.Id).ToHashSet();
        var registered = ModelDb.AllRelics.OfType<FieldRelic>().ToArray();
        Check(registered.Length == 66 && registered.All(r => pool.Contains(r.Id)), "not in Fang Yuan's unlocked relic pool: " +
            string.Join(",", registered.Where(r => !pool.Contains(r.Id)).Select(r => r.Id.Entry)));
        var noPath = MainDaoResonanceSystem.WithHeirlooms(_ => true, []);
        var veto = MainDaoResonanceSystem.WithHeirlooms(_ => false, []);
        Check(models.Select(r => r.Id).Distinct().Count() == 30 && models.All(r => pool.Contains(r.Id) &&
            noPath(r) && !veto(r) && r.Rarity is RelicRarity.Common or RelicRarity.Uncommon or RelicRarity.Rare or RelicRarity.Shop),
            "registration, rarity, or main-path filter");
        GD.Print("[CombatCheck] WildA: all 30, temporary stats, payments, retention, Elite growth, no path gate");
    }
}
#endif
