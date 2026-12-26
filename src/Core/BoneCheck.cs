#if COMBAT_CHECK
using Godot;
using GZR_KZB.Cards;
using GZR_KZB.Powers;
using GZR_KZB.Shazhao;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Combat.History.Entries;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Encounters.Mocks;
using MegaCrit.Sts2.Core.Models.Monsters;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.ValueProps;

namespace GZR_KZB.Core;

internal static class BoneCheck
{
    internal static async Task Run(Player player, CombatState combat, RunState run)
    {
        var ctx = new ThrowingPlayerChoiceContext();
        var deck = player.Deck.Cards.ToArray();
        var body = player.Creature;
        var state = player.PlayerCombatState!;
        var enemy = combat.Enemies.Single();
        int Stacks<T>() where T : PowerModel => body.GetPower<T>()?.Amount ?? 0;
        int Shards() => body.GetPower<BoneShellPower>() is { Amount: 1 } shell ? shell.DisplayAmount : -1;
        static int Hits(BoneVolley card) => card.DynamicVars["Hits"].IntValue;
        void Check(bool ok, string reason)
        {
            if (!ok) throw new InvalidOperationException($"Bone: {reason}; round={combat.RoundNumber}, energy={state.Energy}, " +
                $"block={body.Block}, thorns={Stacks<ThornsPower>()}, shards={Shards()}, hand={state.Hand.Cards.Count}");
        }
        async Task<T> Put<T>(PileType pile = PileType.Hand) where T : CardModel
        {
            var card = combat.CreateCard<T>(player);
            await CardPileCmd.Add(card, pile, CardPilePosition.Bottom, skipVisuals: true);
            Check(card.Pile?.Type == pile, "place " + card.Id);
            return card;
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
            Check(!body.HasPower<BoneShellPower>() && Stacks<ThornsPower>() == 0 && !state.AllCards.OfType<BoneVolley>().Any() &&
                player.Deck.Cards.SequenceEqual(deck), "carryover into a fresh fight");
            await CardPileCmd.RemoveFromCombat(state.AllCards.ToArray(), skipVisuals: true);
            for (var i = 0; i < draws; i++) await Put<StartStoneSkin>(PileType.Draw);
        }
        async Task Use(CardModel card, int cost, Creature? target = null, params int[] hits)
        {
            Check(card.Pile == state.Hand && card.CanPlayTargeting(target), "unplayable " + card.Id);
            var before = state.Energy;
            var (energy, stars) = await card.SpendResources();
            Check(energy == cost && state.Energy == before - cost, $"{card.Id} paid {energy}, expected {cost}");
            var paid = new ResourceInfo { EnergySpent = energy, EnergyValue = energy, StarsSpent = stars, StarValue = stars };
            var history = CombatManager.Instance.History;
            var start = history.Entries.Count();
            await card.OnPlayWrapper(ctx, target, false, paid, true).WaitAsync(TimeSpan.FromSeconds(4));
            Check(state.PlayPile.IsEmpty && (card is not (JingTieGuGu or YuGuGu or GuZhuGu or StartBamboo or BoneVolley) ||
                card.Pile == state.ExhaustPile), "pile " + card.Id);
            if (target == null) return;
            var actual = history.Entries.Skip(start).OfType<DamageReceivedEntry>().Where(e => e.CardSource == card && e.Receiver == target)
                .Select(e => e.Result.UnblockedDamage).ToArray();
            Check(actual.SequenceEqual(hits), $"{card.Id}: expected [{string.Join(',', hits)}], got [{string.Join(',', actual)}]");
        }
        async Task Hit(int damage, int count, int shards, bool unpowered = false, int? landed = null, int? perHit = null)
        {
            var attack = DamageCmd.Attack(damage).FromMonster(enemy.Monster!).WithHitCount(count).WithNoAttackerAnim();
            if (unpowered) attack.Unpowered();
            await attack.Execute(ctx);
            var results = attack.Results.ToArray();
            Check(results.Length == (landed ?? count) && results.All(group => group is [var hit] && hit.Receiver == body &&
                hit.TotalDamage == (perHit ?? damage)) && Shards() == shards, $"{damage}x{count}: {results.Length} hits, expected {shards} shards");
        }
        async Task<BoneVolley> Next(int damage, int hits)
        {
            await CombatSmokeCheck.NextPlayerTurn(player, combat);
            var cards = state.Hand.Cards.OfType<BoneVolley>().ToArray();
            Check(Shards() == 0 && cards.Length == 1 && cards[0].DynamicVars.Damage.IntValue == damage && Hits(cards[0]) == hits &&
                cards[0].Keywords.Contains(CardKeyword.Ethereal) && cards[0].Keywords.Contains(CardKeyword.Exhaust), $"expected one {damage}x{hits} volley");
            return cards[0];
        }

        await Deal(5, first: true);
        await Use(await Put<JingTieGuGu>(), 1);
        Check(Shards() == 0 && body.Block == 10 && Stacks<GuDaoDaoHenPower>() == 1 && Stacks<ThornsPower>() == 2, "iron");
        var hp = body.CurrentHp;
        await Hit(3, 3, 3);
        Check(body.CurrentHp == hp && body.Block == 1 && enemy.MaxHp - enemy.CurrentHp == 6 && state.Hand.IsEmpty, "fully blocked flurry");
        var tip = body.GetPower<BoneShellPower>()!.HoverTips.OfType<HoverTip>().First().Description;
        Check(tip.Contains('3') && !tip.Contains('{'), "shard tip: " + tip);
        var volley = await Next(7, 3);
        var label = CombatSmokeCheck.DisplayCard(volley, PileType.Hand).Text;
        Check(label.Contains('7') && label.Contains('3') && !label.Contains('{'), "snapshot panel: " + label);
        await PowerCmd.Apply<ThornsPower>(ctx, body, 4, body, null);
        await Use(await Put<StartToss>(), 1, enemy, 10);
        await Use(await Put<StartSpike>(), 1, enemy, 11);
        await Use(volley, 0, await CreatureCmd.Add<BigDummy>(combat), 7, 7, 7);
        Check(enemy.MaxHp - enemy.CurrentHp == 27 && Shards() == 0, "redirection or self-trigger");
        GD.Print("[CombatCheck] Bone: no Vital, iron 10 Block, 3x3 fully blocked, 6 reflected, frozen 7x3 redirected for 0 Energy");

        await Deal(14);
        var ribs = await Put<StartRibs>();
        await Use(ribs, 1);
        Check(Shards() == 0 && body.Block == 6 && Stacks<ThornsPower>() == 1, "ribs");
        hp = body.CurrentHp;
        await Hit(6, 1, 1);
        Check(body.CurrentHp == hp && body.Block == 0, "blocked single");
        await Hit(6, 1, 2);
        Check(body.CurrentHp == hp - 6 && enemy.MaxHp - enemy.CurrentHp == 2, "unblocked single");
        await Hit(1, 1, 3);
        var old = await Next(5, 3);
        Check(Stacks<ThornsPower>() == 0, "temporary Thorns survived");
        await Hit(1, 3, 3);
        var fresh = await Next(5, 3);
        Check(old.Pile == state.ExhaustPile, "unused volley not Ethereal");
        await Use(await Put<HuiXuanLongYa>(), 1, enemy, 8, 8);
        Check(old.Pile == state.Hand && fresh.Pile == state.Hand && ribs.Pile == state.DiscardPile, "volley before fallback");
        var pair = state.Hand.Cards.OfType<BoneVolley>().ToArray();
        var toss = await Put<StartToss>(PileType.Discard);
        await Use(await Put<GuZhuGu>(), 0);
        Check(toss.Pile == state.Hand && state.Hand.Cards.Count == 9 && Hits(pair[0]) == 4 && Hits(pair[1]) == 3, "bamboo retrieve, draw, leftmost");
        await Use(await Put<StartBamboo>(), 0);
        Check(ribs.Pile == state.Hand && Hits(pair[0]) == 5 && Hits(pair[1]) == 3, "shoot retrieve and hone");
        await Use(pair[1], 0, enemy, 5, 5, 5);
        await Use(await Put<StartBamboo>(), 0);
        await Use(pair[0], 0, enemy, 5, 5, 5, 5, 5);
        await Use(await Put<HuiXuanLongYa>(), 1, enemy, 8, 8);
        Check(pair[0].Pile == state.Hand && Hits(pair[0]) == 5 && pair[1].Pile == state.ExhaustPile &&
            state.AllCards.OfType<BoneVolley>().Count() == 2, "Dragon must recover only the last original");
        GD.Print("[CombatCheck] Bone: equal singles, temporary Thorns expired, Ethereal, both bamboos, hit cap and Dragon original passed");

        await Deal(8);
        await Use(await Put<GuYiGu>(), 1);
        Check(Shards() == 0 && body.Block == 6 && state.Hand.Cards.Count == 2, "unmarked wing");
        await Hit(0, 1, 0);
        await Hit(1, 1, 0, unpowered: true);
        await CreatureCmd.Damage(ctx, body, 1, ValueProp.Move, enemy);
        await CreatureCmd.Damage(ctx, body, 1, ValueProp.Move, null, null, null);
        await CreatureCmd.Damage(ctx, body, 1, ValueProp.Unpowered, enemy);
        await CreatureCmd.Damage(ctx, body, 1, ValueProp.Unpowered, body);
        await PowerCmd.Apply<ThornsPower>(ctx, enemy, 1, enemy, null);
        await Use(await Put<StartToss>(), 1, enemy, 7);
        Check(body.Block == 0 && Shards() == 0, "scripted, sourceless, self or reflected damage");
        await PowerCmd.Apply<RuleLimitPower>(ctx, enemy, 1, body, null);
        await PowerCmd.Apply<RuleSinglePower>(ctx, enemy, 1, body, null);
        await Hit(30, 3, 1, landed: 1, perHit: 8);
        await Next(5, 1);
        await Use(await Put<SongGuGu>(), 1);
        Check(state.Hand.Cards.Count == 7, "holding a volley should draw one");
        GD.Print("[CombatCheck] Bone: excluded zero and indirect damage, ruled 30x3 -> 8x1, holding bonus passed");

        await Deal(5);
        await Use(await Put<YuGuGu>(), 2);
        Check(Shards() == 0 && body.Block == 8 && Stacks<GuDaoDaoHenPower>() == 2 && Stacks<DexterityPower>() == 2, "Jade order");
        await Hit(9, 1, 1);
        await Use(await Put<JingTieGuGu>(), 1);
        Check(Shards() == 1 && body.Block == 12 && Stacks<ThornsPower>() == 6, "re-equipping reset or stacked shell");
        await Hit(10, 1, 3);
        await Hit(2, 3, 5);
        await Use(await Next(10, 5), 0, enemy, 10, 10, 10, 10, 10);

        // Retain five cards: the opening draw, not the volley, must occupy the final five slots.
        await Deal(12);
        var wing = await Put<GuYiGu>();
        await Use(await Put<GuRouTuanYuanGu>(), 1);
        Check(Shards() == 0 && body.Block == 12 && Stacks<EnergyNextTurnPower>() == 1, "paired Vital");
        await Use(wing, 1);
        Check(body.Block == 22 && state.Hand.Cards.Count == 2, "marked wing");
        while (state.Hand.Cards.Count < CardPile.MaxCardsInHand - 5) await Put<StartStoneSkin>();
        foreach (var card in state.Hand.Cards) card.GiveSingleTurnRetain();
        await Hit(10, 1, 2);
        await CombatSmokeCheck.NextPlayerTurn(player, combat);
        Check(state.Energy == 4 && state.Hand.Cards.Count == CardPile.MaxCardsInHand && Shards() == 2 &&
            !state.AllCards.OfType<BoneVolley>().Any(), "full hand displaced a draw or lost shards");
        await Next(7, 2);
        await Hit(1, 1, 1);
        await Deal(1);
        var fallback = await Put<StartSpike>(PileType.Discard);
        await Use(await Put<HuiXuanLongYa>(), 1, enemy, 8, 8);
        Check(Shards() == 0 && fallback.Pile == state.Hand, "Dragon alone or legacy fallback");
        GD.Print("[CombatCheck] Bone: Jade, 9/10 threshold, 10x5 cap, paired Vital, full hand deferral, cleanup and Dragon fallback passed");
    }
}
#endif
