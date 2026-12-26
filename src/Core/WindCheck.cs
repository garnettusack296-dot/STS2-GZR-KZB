#if COMBAT_CHECK
using Godot;
using GZR_KZB.Cards;
using GZR_KZB.Powers;
using GZR_KZB.Shazhao;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Combat.History.Entries;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Encounters.Mocks;
using MegaCrit.Sts2.Core.Models.Monsters;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.ValueProps;

namespace GZR_KZB.Core;

internal static class WindCheck
{
    internal static async Task Run(Player player, CombatState combat, RunState run)
    {
        var ctx = new ThrowingPlayerChoiceContext();
        var body = player.Creature;
        var state = player.PlayerCombatState!;
        var enemy = combat.Enemies.Single();
        bool Flow() => body.GetPower<WindFlowPower>()?.Amount == 1;
        int Marks() => body.GetPower<FengDaoDaoHenPower>()?.Amount ?? 0;
        void Check(bool ok, string reason)
        {
            if (!ok) throw new InvalidOperationException($"Wind: {reason}; turn={combat.RoundNumber}, energy={state.Energy}, " +
                $"block={body.Block}, hand={state.Hand.Cards.Count}, enemy={enemy.CurrentHp}, marks={Marks()}");
        }
        async Task<T> Put<T>(PileType pile = PileType.Hand) where T : CardModel
        {
            var card = combat.CreateCard<T>(player);
            await CardPileCmd.Add(card, pile, CardPilePosition.Bottom, skipVisuals: true);
            Check(card.Pile?.Type == pile, "place " + card.Id);
            return card;
        }
        async Task Stock(int count)
        {
            for (var i = 0; i < count; i++) await Put<LiangFengGu>(PileType.Draw);
        }
        async Task Deal(int draws, bool first = false)
        {
            if (!first)
            {
                combat = await CombatSmokeCheck.EnterEncounter<MockMonsterEncounter>(run);
                body = player.Creature;
                state = player.PlayerCombatState!;
                enemy = combat.Enemies.Single();
            }
            Check(!body.HasPower<WindFlowPower>() && Marks() == 0, "carryover");
            await CardPileCmd.RemoveFromCombat(state.AllCards.ToArray(), skipVisuals: true);
            state.ResetEnergy();
            await Stock(draws);
        }
        async Task Use(CardModel card, int cost, int draws = 0, params int[] hits)
        {
            var target = card.TargetType == TargetType.AnyEnemy ? enemy : null;
            Check(card.Pile == state.Hand && card.CanPlayTargeting(target), "unplayable " + card.Id);
            var before = state.Energy;
            var (energy, stars) = await card.SpendResources();
            Check(energy == cost && state.Energy == before - cost, $"{card.Id} paid {energy}, expected {cost}");
            var paid = new ResourceInfo { EnergySpent = energy, EnergyValue = energy, StarsSpent = stars, StarValue = stars };
            var history = CombatManager.Instance.History;
            var start = history.Entries.Count();
            await card.OnPlayWrapper(ctx, target, false, paid, true).WaitAsync(TimeSpan.FromSeconds(4));
            var events = history.Entries.Skip(start).ToArray();
            Check(state.PlayPile.IsEmpty && events.OfType<CardDrawnEntry>().Count() == draws, $"{card.Id} expected {draws} draws");
            if (hits.Length > 0)
                Check(events.OfType<DamageReceivedEntry>().Where(e => e.Receiver == enemy).Select(e => e.Result.UnblockedDamage)
                    .SequenceEqual(hits), $"{card.Id} expected hits [{string.Join(',', hits)}]");
        }

        // Keep the first Cyclone below five cards: only the deliberate discard qualifies it.
        await Deal(5, first: true);
        var older = await Put<StartGust>();
        var cyclone = await Put<XuanFengGu>();
        var chase = await Put<ZhuiFengGu>();
        await Use(await Put<FengHuaGu>(), 1, 2);
        Check(Flow() && older.Pile == state.DiscardPile && body.Block == 10 && state.Hand.Cards.Count == 4, "flower");
        await Use(cyclone, 1, 0, 6, 6, 6);
        await Use(chase, 1, 2);
        Check(cyclone.Pile == state.Hand && older.Pile == state.DiscardPile && state.Energy == 0, "last original attack");
        await Use(cyclone, 0, 0, 6, 6, 6);
        Check(cyclone.EnergyCost.GetResolved() == 1 && body.Block == 10 && Marks() == 0, "discount or passive discard");
        GD.Print("[CombatCheck] Wind: no Vital, 3 Energy, 10 Block, 6x3 twice with the same Cyclone");

        await Deal(5);
        var other = await CreatureCmd.Add<BigDummy>(combat);
        var hp = other.CurrentHp;
        var gust = await Put<StartGust>();
        var drop = await Put<StartForest>();
        var plus = await Put<StartForest>();
        CardCmd.Upgrade(plus);
        var held = await Put<StartForest>();
        held.GiveSingleTurnRetain();
        var tail = await Put<StartTailwind>();
        await Use(tail, 0, 1);
        Check(Flow() && tail.Pile == state.ExhaustPile && body.Block == 5 && drop.Pile == state.DiscardPile &&
            gust.Pile == state.Hand && plus.Pile == state.Hand && held.Pile == state.Hand, "rightmost eligible Basic");
        await Use(await Put<FengRenGu>(), 1, 1);
        Check(Flow() && Marks() == 1 && enemy.MaxHp - enemy.CurrentHp == 12 && hp - other.CurrentHp == 1, "blade and draw");
        await Use(gust, 1, 0, 10);
        await Use(await Put<ZhuiFengGu>(), 1, 2);
        Check(gust.Pile == state.Hand && hp - other.CurrentHp == 3 && enemy.MaxHp - enemy.CurrentHp == 24, "return is not a draw");
        await PowerCmd.Apply<DexterityPower>(ctx, body, 2, body, null);
        await CardCmd.Discard(ctx, gust);
        Check(body.Block == 8, "second discard must grant exactly 3 despite Dexterity");
        GD.Print("[CombatCheck] Wind: Tailwind, protected Basics, Blade, Gust, real draws vs recall and fixed Block passed");

        // Flower must discard BEFORE drawing to get both cards back in this natural shuffle.
        await Deal(0);
        other = await CreatureCmd.Add<BigDummy>(combat);
        hp = other.CurrentHp;
        await CreatureCmd.GainBlock(other, 4, ValueProp.Unpowered, null);
        await Put<StartForest>(PileType.Discard);
        var basic = await Put<StartGust>();
        var flower = await Put<FengHuaGu>();
        await Use(flower, 1, 2);
        Check(basic.Pile == state.Hand && state.Energy == 3 && hp - other.CurrentHp == 2 && other.Block == 0 &&
            enemy.MaxHp - enemy.CurrentHp == 6, "natural shuffle or blocked splash");
        await Stock(12);
        await Use(await Put<ShanFengGu>(), 2, 3);
        Check(Flow() && Marks() == 2 && flower.Pile != state.DiscardPile && state.Energy == 1 &&
            hp - other.CurrentHp == 8 && enemy.MaxHp - enemy.CurrentHp == 12, "Fan must shuffle but not refund twice");
        await CombatSmokeCheck.NextPlayerTurn(player, combat);
        Check(Flow() && body.Block == 0 && !state.DiscardPile.IsEmpty, "lost Flow or end-turn cleanup granted Block");
        var discarded = state.DiscardPile.Cards.First();
        var mainHp = enemy.CurrentHp;
        hp = other.CurrentHp;
        await Use(await Put<GangRouFengKui>(), 2, 3);
        Check(discarded.Pile != state.DiscardPile && state.Energy == 2 && mainHp - enemy.CurrentHp == 39 &&
            hp - other.CurrentHp == 12, "next turn: shuffle + three marked draws + 9x3");

        await Deal(6);
        await Use(await Put<GangRouFengKui>(), 2, 3, 9, 9, 9);
        Check(Flow() && state.Energy == 1, "empty discard paid a refund");
        await Use(await Put<XuanFengGu>(), 1, 0, 6, 6);
        await CardPileCmd.RemoveFromCombat(state.AllCards.ToArray(), skipVisuals: true);
        state.ResetEnergy();
        await Stock(5);
        await Use(await Put<ZhuiFengGu>(), 1, 2);
        await Use(await Put<LongJuanGu>(), 1, 1, 9);
        Check(state.Hand.Cards.Count == 3 && body.Block == 0, "no eligible Basic or discarded attack");
        await CardPileCmd.Shuffle(ctx, player);
        Check(state.Energy == 2, "empty discard consumed the first shuffle");
        await Put<StartForest>();
        await Put<StartGust>();
        await Use(await Put<XuanFengGu>(), 1, 0, 6, 6, 6);
        GD.Print("[CombatCheck] Wind: natural and forced shuffles, blocked splash, turn reset, empty discard and hand threshold passed");

        // Refilling at the start of the turn comes before AfterPlayerTurnStart. It must spend
        // this turn's storm, not last turn's, and the following manual shuffle must not pay twice.
        await Deal(5);
        var first = await Put<StartGust>();
        var second = await Put<StartForest>();
        await Use(await Put<FengDun>(), 2, 5);
        Check(first.Pile == state.DiscardPile && second.Pile == state.DiscardPile && body.Block == 24 &&
            state.Hand.Cards.Count == 5 && state.DrawPile.IsEmpty, "Escape did not cycle two Basics before refilling");
        await CombatSmokeCheck.NextPlayerTurn(player, combat);
        Check(state.Energy == 4 && enemy.MaxHp - enemy.CurrentHp == 6 && body.Block == 0, "opening refill");
        await CardCmd.Discard(ctx, state.Hand.Cards.First());
        await CardPileCmd.Shuffle(ctx, player);
        Check(state.Energy == 4 && enemy.MaxHp - enemy.CurrentHp == 6 && body.Block == 3, "second storm after refill");
        GD.Print("[CombatCheck] Wind: Escape 24 Block, refill 5, opening storm once, no extra refund passed");
    }
}
#endif
