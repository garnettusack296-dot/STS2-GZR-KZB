#if COMBAT_CHECK
using Godot;
using GZR_KZB.Cards;
using GZR_KZB.Powers;
using GZR_KZB.Recipes;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Acts;
using MegaCrit.Sts2.Core.Models.Encounters;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.TestSupport;
using MegaCrit.Sts2.Core.Unlocks;

namespace GZR_KZB.Core;

// Separate the 64 reward samples, a controlled starter and two three-encounter routes.
// Neither route is a full run or an estimate of win rate.
internal static class RefineRoadCheck
{
    private const int Seeds = 64;

    private static void Check(bool ok, string detail)
    {
        if (!ok) throw new InvalidOperationException("RefineRoad: " + detail);
    }

    private static Player Trial(string seed)
    {
        var p = Player.CreateForNewRun<FangYuanCharacter>(UnlockState.all, 1);
        var run = RunState.CreateForTest([p], [ModelDb.Act<Overgrowth>()], seed: seed);
        p.Deck.AddInternal(run.CreateCard<ShengLianGu>(p), silent: true);
        return p;
    }

    private static bool Exclusive(CardModel c) => c is AbstractBenMingGuCard or AbstractShaZhaoCard
        or RefinedGu or RefinementToken or SoulOrder or SoulDestiny;

    private static void Pools()
    {
        var p = Trial("REFINE-POOLS");
        var pool = p.Character.CardPool;
        static bool Special(CardModel c) => c is RefinedGu or RefinementToken or ShengLianGu;
        var special = pool.AllCards.Where(Special).ToArray();
        Check(special.Any(c => c is RefinedGu) && special.Any(c => c is ShengLianGu) &&
            special.Any(c => c is ChiRenToken) && special.Any(c => c is YuYiToken), "missing blacklist fixtures");
        Check(!CardFactory.FilterForCombat(special).Any() &&
            !CardCreationOptions.ForRoom(p, RoomType.Monster).GetPossibleCards(p).Any(Special),
            "exclusive card in ordinary or combat generation pool");
        CardModel[] allowed = [ModelDb.Card<CuiHuoGu>(), ModelDb.Card<WenLuGu>()];
        for (var n = 0; n <= allowed.Length; n++)
        {
            var ids = allowed.Take(n).Select(c => c.Id).ToHashSet();
            var options = CardCreationOptions.ForNonCombatWithUniformOdds([pool], c => Exclusive(c) || ids.Contains(c.Id));
            var actual = CardFactory.CreateForReward(p, 3, options).ToArray();
            Check(actual.Length == n && ids.SetEquals(actual.Select(r => r.Card.Id)) &&
                special.All(c => options.CardPoolFilter!(c)), $"Uniform padded, leaked or mutated input, size={n}");
        }
        GD.Print($"[CombatCheck] RefineRoad: {special.Length} exclusive cards excluded; Uniform sizes 0/1/2 passed");
    }

    private static void Materials()
    {
        var starter = Trial("REFINE-ROLES");
        var attack = ModelDb.Card<CuiHuoGu>();
        var block = ModelDb.Card<WenLuGu>();
        var fresh = new RefiningFocus(starter);
        var neutral = fresh.Weight(ModelDb.Card<RongCaiGu>());
        Check(fresh.Weight(attack) > neutral && fresh.Weight(block) > neutral, "Vital or basics satisfied a role");
        starter.Deck.AddInternal(starter.RunState.CreateCard(attack, starter), silent: true);
        var armed = new RefiningFocus(starter);
        Check(armed.Weight(attack) < fresh.Weight(attack) && armed.Weight(block) == fresh.Weight(block), "attack bonus persisted");
        starter.Deck.AddInternal(starter.RunState.CreateCard(block, starter), silent: true);
        Check(new RefiningFocus(starter).Weight(block) < armed.Weight(block), "Block bonus persisted");

        var cards = ModelDb.AllCards.OfType<RefiningCard>().ToArray();
        var recipes = ExtensionRecipeRegistry.ResolveAll().OfType<ExtensionRecipeRelicBase>()
            .Where(r => r.RewardCard.Tags.FirstOrDefault() == ExpansionDaoTags.LianDao).ToArray();
        Check(cards.Length == 21 && recipes.Length == 6, $"ordinary={cards.Length}, recipes={recipes.Length}");
        foreach (var model in recipes)
        {
            var cores = cards.Where(c => model.Ingredients[0].Matches(c)).ToArray();
            Check(cores.Length == 2 && cores.All(c => !c.IsUpgraded), $"unupgraded cores {model.Id}");
            var p = Trial("REFINE-CORE");
            var before = new RefiningFocus(p);
            var recipe = (ExtensionRecipeRelicBase)model.ToMutable();
            p.AddRelicInternal(recipe, silent: true);
            var missing = new RefiningFocus(p);
            Check(cards.All(c => cores.Contains(c) ? missing.Weight(c) > before.Weight(c) : missing.Weight(c) == before.Weight(c)),
                $"missing core bonus {model.Id}");
            recipe.IsCrafted = true;
            var spent = new RefiningFocus(p);
            Check(cards.All(c => spent.Weight(c) == before.Weight(c)), $"spent recipe {model.Id}");
            // Compare with/without the relic bonus on the SAME deck: adding a core
            // may also satisfy the missing-attack or missing-Block condition.
            p.Deck.AddInternal(p.RunState.CreateCard(cores[0], p), silent: true);
            var held = new RefiningFocus(p);
            recipe.IsCrafted = false;
            var active = new RefiningFocus(p);
            Check(cores.All(c => active.Weight(c) == held.Weight(c)), $"held core still weighted {model.Id}");
            var eligible = MainDaoResonanceSystem.GetCandidates(p, cores, [ExpansionDaoTags.LianDao], []);
            Check(eligible.Count == 1 && eligible[0].Id == cores[1].Id, $"owned core offered again {model.Id}");
        }
        GD.Print("[CombatCheck] RefineRoad: six two-way cores, missing/owned unupgraded/spent weights passed");
    }

    // Pick one new technique per group, prioritizing unfilled roles, then offer order.
    private static CardModel? Pick(Player p, IEnumerable<CardModel> choices)
    {
        var owned = p.Deck.Cards.OfType<RefiningCard>().ToArray();
        var attack = owned.Any(c => c.Type == CardType.Attack);
        var block = owned.Any(c => c.GainsBlock);
        return choices.OfType<RefiningCard>().Where(c => !owned.Any(o => o.Id == c.Id))
            .OrderByDescending(c => (!attack && c.Type == CardType.Attack ? 1 : 0) + (!block && c.GainsBlock ? 1 : 0))
            .FirstOrDefault();
    }

    private static void Offers()
    {
        int raw = 0, served = 0, swapped = 0, repeats = 0, attack6 = 0, block6 = 0, both3 = 0, both6 = 0;
        for (var seed = 0; seed < Seeds; seed++)
        {
            var p = Trial($"REFINE-{seed:D3}");
            bool attack = false, block = false;
            for (var n = 1; n <= 6; n++)
            {
                var options = CardCreationOptions.ForRoom(p, n == 5 ? RoomType.Elite : RoomType.Monster);
                var roll = CardFactory.CreateForReward(p, 3, options).ToArray();
                var cards = roll.Select(r => r.Card).ToArray();
                Check(cards.Length == 3 && cards.DistinctBy(c => c.Id).Count() == 3 && !cards.Any(Exclusive),
                    $"invalid offer {seed}:{n}");
                var natural = roll.Any(r => r.originalCard is RefiningCard);
                if (natural) raw++;
                var edits = roll.Where(r => r.Card.Id != r.originalCard.Id).ToArray();
                Check(edits.Length <= 1 && edits.All(r => !natural && r.originalCard is not FangWeiGu &&
                    r.Card is RefiningCard && r.originalCard.Rarity == r.Card.Rarity &&
                    r.originalCard.IsUpgraded == r.Card.IsUpgraded && !p.Deck.Cards.Any(c => c.Id == r.Card.Id)),
                    $"invalid swap {seed}:{n}");
                swapped += edits.Length;
                if (cards.Any(c => c is RefiningCard))
                {
                    served++;
                    if (Pick(p, cards) is { } pick)
                    {
                        attack |= pick.Type == CardType.Attack;
                        block |= pick.GainsBlock;
                        p.Deck.AddInternal(pick, silent: true);
                    }
                    else repeats++;
                }
                if (n == 3 && attack && block) both3++;
            }
            if (attack) attack6++;
            if (block) block6++;
            if (attack && block) both6++;
        }
        GD.Print($"[CombatCheck] RefineRoad: {ParentMod.Id} REFINE-000..063 rooms=MMMMEM groups={Seeds * 6} " +
            $"raw={raw} final={served} swaps={swapped} ownedOnly={repeats} picks attack6={attack6} block6={block6} both3={both3} both6={both6}/{Seeds}");
        Check(swapped > 0 && served == raw + swapped && served * 10 >= Seeds * 6 * 9, "low path coverage");
        Check(both6 >= Seeds * 7 / 8, "too few decks with both an attack and a Block technique by pick six");
    }

    private static async Task Play(Player p, CombatState combat, CardModel card)
    {
        var state = p.PlayerCombatState!;
        var target = card.TargetType == TargetType.AnyEnemy ? combat.Enemies.Single() : null;
        Check(card.Pile == state.Hand && card.CanPlayTargeting(target), "cannot play " + card.Id);
        var (energy, stars) = await card.SpendResources();
        var paid = new ResourceInfo { EnergySpent = energy, EnergyValue = energy, StarsSpent = stars, StarValue = stars };
        // Keep the player's hand intact on the simple route. The pool check also tests paying materials.
        var selector = new TestCardSelector();
        if (card is RongCaiGu or FanRanGu or HuiRong) selector.PrepareToSelect(Array.Empty<int>());
        using var scope = card is RongCaiGu or FanRanGu or HuiRong ? CardSelectorStack.SetTestSelector(selector) : null;
        await card.OnPlayWrapper(new ThrowingPlayerChoiceContext(), target, false, paid, skipCardPileVisuals: true)
            .WaitAsync(TimeSpan.FromSeconds(4));
        Check(!combat.HittableEnemies.Any() || card.Pile != state.PlayPile, "stalled " + card.Id);
    }

    private static async Task Starter(Player p, CombatState combat)
    {
        var state = p.PlayerCombatState!;
        var vital = combat.CreateCard<ShengLianGu>(p);
        var moon = state.AllCards.OfType<Gu.YueGuangGu>().First();
        if (moon.Pile != state.Hand) await CardPileCmd.Add(moon, PileType.Hand, skipVisuals: true);
        await CardPileCmd.Add(vital, PileType.Hand, skipVisuals: true);
        await Play(p, combat, vital);
        Check(Refine.Heat(p.Creature) == 2 && Refine.Marks(p.Creature) == 1, "starter heat and marks");
        await Play(p, combat, moon);
        var blade = state.Hand.Cards.OfType<ChiRenToken>().Single();
        var before = state.Energy;
        await Play(p, combat, blade);
        Check(state.Energy == before && Refine.Heat(p.Creature) == 0 && !p.Deck.Cards.Any(c => c is RefinementToken),
            "first free blade, heat or permanent deck");
        GD.Print("[CombatCheck] RefineRoad: staged rank-one Vital + starter Moonlight forged and played one free blade");
    }

    private static async Task<int> Fight<T>(Player p, RunState run) where T : EncounterModel
    {
        var combat = await CombatSmokeCheck.EnterEncounter<T>(run);
        var body = p.Creature;
        var enemy = combat.Enemies.Single();
        var hp = body.CurrentHp;
        var manager = CombatManager.Instance;
        Check(Refine.Heat(body) == 0 && Refine.Marks(body) == 0 && !body.HasPower<ShengLianPower>(), "furnace carried over");
        bool Live() => body.IsAlive && enemy.IsAlive && manager.IsInProgress && !manager.IsEnding;
        int turns = 0, vitalTurn = 0, firstProduct = 0, played = 0;
        while (Live() && turns < 14)
        {
            turns++;
            var state = p.PlayerCombatState!;
            for (var i = 0; i < 12 && Live(); i++)
            {
                int incoming = enemy.Monster!.NextMove.Intents.OfType<AttackIntent>().Sum(a => a.GetTotalDamage([body], enemy));
                bool defend = incoming > body.Block + 2 && (typeof(T) != typeof(ByrdonisElite) || body.Block == 0);
                int Score(CardModel c) => c switch
                {
                    RefinementToken => 130, ShengLianGu => 125, Gu.XiaoGuangGu => 120,
                    Gu.YueGuangGu when enemy.CurrentHp + enemy.Block <= 6 || Refine.Heat(body) == 2 => 115,
                    RefiningCard when c.EnergyCost.GetResolved() == 0 => 110,
                    RefiningCard when defend && c.GainsBlock => 105, StartHearth or Gu.YuPiGu when defend => 100,
                    RefiningCard when c.Type == CardType.Attack => 95, StartHammer or Gu.YueGuangGu => 90,
                    RefiningCard => 80, _ => 10
                };
                var next = state.Hand.Cards.Where(c => c.CanPlayTargeting(c.TargetType == TargetType.AnyEnemy ? enemy : null))
                    .OrderByDescending(Score).FirstOrDefault();
                if (next == null) break;
                if (next is ShengLianGu && vitalTurn == 0) vitalTurn = turns;
                await Play(p, combat, next);
                if (next is RefinementToken)
                {
                    if (played == 0) firstProduct = turns;
                    played++;
                }
            }
            if (Live()) await CombatSmokeCheck.NextPlayerTurn(p, combat);
        }
        GD.Print($"[CombatCheck] RefineRoad: {typeof(T).Name} hp={hp}->{body.CurrentHp} turns={turns} " +
            $"vitalTurn={vitalTurn} firstProductPlayed={firstProduct} products={played} enemyHp={enemy.CurrentHp}");
        Check(enemy.IsDead && body.IsAlive, $"{typeof(T).Name} not cleared");
        return played;
    }

    internal static async Task Run(Player player, CombatState combat, RunState run)
    {
        Check(ModSettingsPage.EnableMainDaoCardResonance &&
            (ModSettingsPage.PreferredTag() is not { } path || path == ExpansionDaoTags.LianDao), "need auto or Refinement resonance on");
        Pools();
        Materials();
        Offers();
        await Starter(player, combat);

        // From here on: actual deck copies, enemy intents and draws. No injected
        // hands, relics, energy, upgrades, potions or healing between encounters.
        Check(player.Deck.Cards.Count == 9 && !player.Deck.Cards.Any(Exclusive), "unexpected starting deck");
        player.Deck.AddInternal(run.CreateCard<ShengLianGu>(player), silent: true);
        await Route(player, run, "legacy");
        RunManager.Instance.CleanUp();

        var (current, fresh) = OpeningDeckCheck.Fresh(seed: "SPRING");
        RunManager.Instance.SetUpNewSingleplayer(fresh, false);
        await OpeningDeckCheck.Add(current, ModelDb.Card<ShengLianGu>());
        Check(current.Deck.Cards.OfType<StartHearth>().Count() == 3 && current.Deck.Cards.OfType<StartHammer>().Count() == 2,
            "new route did not receive the committed starter");
        await Route(current, fresh, "current");
    }

    private static async Task Route(Player player, RunState run, string opening)
    {
        GD.Print($"[CombatCheck] RefineRoad: opening={opening}");
        void Reward()
        {
            var options = CardCreationOptions.ForRoom(player, RoomType.Monster);
            var pick = Pick(player, CardFactory.CreateForReward(player, 3, options).Select(r => r.Card));
            if (pick != null) player.Deck.AddInternal(pick, silent: true);
            GD.Print($"[CombatCheck] RefineRoad: take={pick?.Id.Entry ?? "skip"}");
        }
        var products = await Fight<ShrinkerBeetleWeak>(player, run);
        Reward();
        products += await Fight<MawlerNormal>(player, run);
        Reward();
        products += await Fight<ByrdonisElite>(player, run);
        Check(products > 0 && !player.Deck.Cards.Any(c => c is RefinementToken or RefinedGu), "no real forge or product leaked");
        GD.Print($"[CombatCheck] RefineRoad: real three-fight route passed, {products} products played");
    }
}
#endif
