#if COMBAT_CHECK
using System.Text.RegularExpressions;
using Godot;
using GZR_KZB.Cards;
using GZR_KZB.Powers;
using MegaCrit.Sts2.Core.CardSelection;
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
using MegaCrit.Sts2.Core.TestSupport;
using STS2RitsuLib.Cards.DynamicVars;
using static GZR_KZB.Cards.WoodGrowth;

namespace GZR_KZB.Core;

internal static class WoodCheck
{
    internal static async Task Run(Player player, CombatState combat, RunState run)
    {
        var ctx = new ThrowingPlayerChoiceContext();
        var deck = player.Deck.Cards.ToArray();
        var body = player.Creature;
        var state = player.PlayerCombatState!;
        var enemy = combat.Enemies.Single();
        int Stacks<T>() where T : PowerModel => body.GetPower<T>()?.Amount ?? 0;
        void Check(bool ok, string reason)
        {
            if (!ok) throw new InvalidOperationException($"Wood: {reason}; round={combat.RoundNumber}, energy={state.Energy}, " +
                $"block={body.Block}, hand={state.Hand.Cards.Count}, discard={state.DiscardPile.Cards.Count}");
        }
        async Task<T> Put<T>(PileType pile = PileType.Hand) where T : CardModel
        {
            var card = combat.CreateCard<T>(player);
            await CardPileCmd.Add(card, pile, CardPilePosition.Bottom, skipVisuals: true);
            Check(card.Pile?.Type == pile && Bonus(card) == 0, "fresh card " + card.Id);
            return card;
        }
        async Task Deal(int stock = 0, bool first = false)
        {
            if (!first)
            {
                combat = await CombatSmokeCheck.EnterEncounter<MockMonsterEncounter>(run);
                body = player.Creature;
                state = player.PlayerCombatState!;
                enemy = combat.Enemies.Single();
            }
            Check(state.Energy == 3 && body.Block == 0 && Stacks<WoodSpiritPower>() == 0 && Stacks<RootNetworkPower>() == 0 && Stacks<HuiChunPower>() == 0 &&
                Stacks<MuDaoDaoHenPower>() == 0 && state.AllCards.All(c => Bonus(c) == 0) && player.Deck.Cards.SequenceEqual(deck), "carryover");
            await CardPileCmd.RemoveFromCombat(state.AllCards.ToArray(), skipVisuals: true);
            for (var i = 0; i < stock; i++) await Put<StartStoneSkin>(PileType.Draw);
        }
        void Panel(CardModel card, string key, int expected)
        {
            var text = CombatSmokeCheck.DisplayCard(card, PileType.Hand).Text;
            // Army also prints its fixed base count later in the rules.
            var pattern = key == "Hits" ? $@"(?<!\d)8\D+{expected}(?!\d)" : $@"(?<!\d){expected}(?!\d)";
            Check(!text.Contains('{') && Regex.IsMatch(text, pattern), $"{card.Id} {key}={expected}: {text}");
            if (key == "Hits") return;
            card.UpdateDynamicVarPreview(CardPreviewMode.Normal, card.TargetType == TargetType.AnyEnemy ? enemy : null, card.DynamicVars);
            var preview = card.DynamicVars[key].PreviewValue;
            Check(preview == expected, $"{card.Id} {key} targeted preview {preview}, expected {expected}");
        }
        async Task Use(CardModel card, int cost, params int[] hits)
        {
            var target = card.TargetType == TargetType.AnyEnemy ? enemy : null;
            Check(card.Pile == state.Hand && card.CanPlayTargeting(target), "unplayable " + card.Id);
            if (hits.Length > 0) Panel(card, "Damage", hits[0]);
            var before = state.Energy;
            var (energy, stars) = await card.SpendResources();
            Check(energy == cost && state.Energy == before - cost, $"{card.Id} paid {energy}, expected {cost}");
            var paid = new ResourceInfo { EnergySpent = energy, EnergyValue = energy, StarsSpent = stars, StarValue = stars };
            var history = CombatManager.Instance.History;
            var start = history.Entries.Count();
            await card.OnPlayWrapper(ctx, target, false, paid, true).WaitAsync(TimeSpan.FromSeconds(4));
            Check(state.PlayPile.IsEmpty, "stalled " + card.Id);
            foreach (var foe in combat.Enemies)
            {
                var actual = history.Entries.Skip(start).OfType<DamageReceivedEntry>().Where(e => e.Receiver == foe && e.CardSource == card)
                    .Select(e => e.Result.UnblockedDamage).ToArray();
                Check(actual.SequenceEqual(hits), $"{card.Id} expected [{string.Join(',', hits)}], got [{string.Join(',', actual)}]");
            }
        }
        async Task Sow(CardModel seed, bool plus = false)
        {
            var flower = await Put<DiZangHuaGu>();
            if (plus) CardCmd.Upgrade(flower);
            var selector = new TestCardSelector();
            selector.PrepareToSelect(new[] { seed });
            var history = CombatManager.Instance.History;
            var start = history.Entries.Count();
            using (CardSelectorStack.SetTestSelector(selector)) await Use(flower, 0);
            var events = history.Entries.Skip(start).ToArray();
            Check(flower.Pile == state.ExhaustPile && seed.Pile == state.DiscardPile && IsRooted(seed) && Bonus(seed) == 0 &&
                events.OfType<CardDiscardedEntry>().Count() == 1 && events.OfType<CardDrawnEntry>().Count() == (plus ? 2 : 1),
                $"Flower upgraded={plus}: selection, active discard or draw for {seed.Id}");
        }

        // The only card Bud can draw is the Branch it must grow BEFORE reshuffling.
        await Deal(first: true);
        var branch = await Put<StartBranch>();
        var root = await Put<StartRoot>();
        var vine = await Put<QingTengGu>();
        await Use(branch, 1, 8);
        var bud = await Put<StartBud>();
        await Use(bud, 0);
        Check(bud.Pile == state.ExhaustPile && body.Block == 3 && branch.Pile == state.Hand && Bonus(branch) == 1 &&
            Bonus(root) == 0 && Bonus(vine) == 0, "Bud did not redraw the grown Branch alone");
        await Use(branch, 1, 9);
        await Use(root, 1);
        Check(body.Block == 9 && Stacks<BlockNextTurnPower>() == 2 && Bonus(branch) == 2 && Bonus(root) == 0, "bare Root or self growth");
        await CardCmd.Discard(ctx, vine);
        var straw = await Put<CaoRenGu>(PileType.Discard);
        await Use(await Put<StartBud>(), 0);
        Check(Bonus(branch) == 3 && Bonus(root) == 1 && Bonus(straw) == 1 && Bonus(vine) == 1, "natural roots without a Vital");
        await CombatSmokeCheck.NextPlayerTurn(player, combat);
        Check(body.Block == 2 && state.Hand.Cards.Count == 4, "Root delay or redraw");
        Panel(root, "Block", 7);
        await Use(root, 1);
        Panel(straw, "Block", 9);
        await Use(straw, 1);
        await Use(vine, 1, 11);
        Check(body.Block == 18 && Stacks<BlockNextTurnPower>() == 7 && enemy.GetPower<WeakPower>()?.Amount == 1,
            "growth must not change delayed Block or Weak");
        GD.Print("[CombatCheck] Wood: no Vital, Branch 8 -> 9, Root 7 + 2, Straw 9 + 5 and Vine 11 / Weak 1 passed");

        await Deal(1);
        var iron = await Put<TieShouGu>(PileType.Discard);
        var needle = await Put<JinZhenGu>(PileType.Discard);
        var guard = await Put<StartStoneSkin>(PileType.Discard);
        var plain = await Put<DouShuaiHua>(PileType.Discard);
        var twin = await Put<TieShouGu>();
        await Use(await Put<MuBenGu>(), 1);
        Check(Stacks<MuDaoDaoHenPower>() == 2 && Stacks<HuiChunPower>() == 2 && IsRooted(iron) && IsRooted(needle) &&
            IsRooted(guard) && !IsRooted(plain) && !IsRooted(twin) && Bonus(iron) == 0 && Bonus(needle) == 0, "bulk planting");
        await Use(await Put<StartBud>(), 0);
        for (int i = 0; i < 2; i++)
        {
            var stored = CombatSmokeCheck.DisplayCard(iron, PileType.Discard).Text;
            Check(stored.Contains("生根") && stored.Contains('9') && stored.Contains('8') &&
                iron.DynamicVars.Damage.BaseValue == 8 && iron.DynamicVars.Block.BaseValue == 7,
                "grafted discard preview or base drift: " + stored);
        }
        await CardPileCmd.Shuffle(ctx, player);
        await CardPileCmd.Draw(ctx, 4, player);
        Check(Bonus(iron) == 1 && Bonus(needle) == 1 && Bonus(guard) == 1 && Bonus(plain) == 0 && Bonus(twin) == 0, "shuffle or shared roots");
        Panel(iron, "Block", 8);
        await Use(iron, 1, 9);
        await Use(needle, 1, 5, 5, 5);
        Check(body.Block == 11 && Bonus(iron) == 2 && Bonus(needle) == 1 && state.Energy == 0, "one growth per card, not per hit or stat");
        GD.Print("[CombatCheck] Wood: grafted Iron Hand 9 / 8 and Needle 3x5 after shuffle, isolated twin passed");

        await Deal(3);
        plain = await Put<DouShuaiHua>();
        var sha = await Put<ShaGu>();
        Check(sha.DynamicVars.GetComputedValue("Damage") == 8 && !IsRooted(sha), "initial Sha Gu");
        await Sow(sha);
        await Use(await Put<JiaoLeiTuDouGu>(), 1);
        Check(Stacks<ThunderMinePower>() == 10 && Bonus(sha) == 1, "mine grew on installation");
        await Sow(plain, plus: true);
        await Use(await Put<StartBud>(), 0);
        await CardPileCmd.Draw(ctx, 2, player);
        Check(Bonus(plain) == 0 && Bonus(sha) == 3 && Stacks<ThunderMinePower>() == 12, "noncombat text, computed attack or mine");
        await Use(sha, 1, 11);
        Check(sha.PermanentDamageBonus == 0 && Stacks<ThunderMinePower>() == 13, "permanent Sha growth or double charge");
        var hp = enemy.CurrentHp;
        await DamageCmd.Attack(1).FromMonster(enemy.Monster!).WithNoAttackerAnim().Execute(ctx);
        Check(hp - enemy.CurrentHp == 13 && Stacks<ThunderMinePower>() == 0, "mine failed to detonate on a blocked hit");
        GD.Print("[CombatCheck] Wood: Flower chose and discarded, drew 1 / 2, computed Sha 11, Mine 10 -> 13 passed");

        await Deal(10);
        branch = await Put<StartBranch>();
        var waiting = await Put<StartBranch>(PileType.Draw);
        bud = await Put<StartBud>();
        await Sow(bud);
        await Use(await Put<MuMeiGu>(), 2);
        Check(Stacks<WoodSpiritPower>() == 1 && Bonus(branch) == 0 && Bonus(waiting) == 0 && Bonus(bud) == 1, "retroactive Spirit");
        await CardPileCmd.Add(bud, PileType.Hand, skipVisuals: true);
        await Use(bud, 0);
        Check(body.Block == 4 && Bonus(branch) == 1 && waiting.Pile == state.DrawPile && Bonus(waiting) == 1, "Spirit hand or draw pile");
        await Use(branch, 1, 9);
        Check(Bonus(branch) == 1 && Bonus(waiting) == 2 && bud.Pile == state.ExhaustPile && Bonus(bud) == 1, "self or Exhaust grew");
        for (var i = 0; i < 2; i++)
        {
            await CombatSmokeCheck.NextPlayerTurn(player, combat);
            Check(state.Energy == 4 && state.Hand.Cards.Count == 4 && Bonus(waiting) == 2, "Spirit reset, draw or passive growth");
        }
        GD.Print("[CombatCheck] Wood: recovered Bud, hand / draw / Exhaust, two 4-card 4-Energy turns passed");

        await Deal();
        var army = await Put<CaoMuJieBingGu>();
        needle = await Put<JinZhenGu>(PileType.Discard);
        Check(!IsRooted(needle) && !IsRooted(await Put<StartBud>()), "graft crossed combats");
        Panel(army, "Hits", 2);
        await Use(await Put<MuBenGu>(), 1);
        await Put<StartRoot>(PileType.Discard);          // Wood and rooted: only once.
        await Put<SanBuFangCaoGu>(PileType.Discard);    // Wood only.
        await Put<StartStoneSkin>(PileType.Discard);    // Arrived too late for the graft.
        await CreatureCmd.Add<BigDummy>(combat);
        Panel(army, "Hits", 5);
        await Use(army, 2, 8, 8, 8, 8, 8);
        Check(combat.Enemies.Count() == 2 && Bonus(needle) == 1 && player.Deck.Cards.SequenceEqual(deck), "army hits, graft or deck");
        GD.Print("[CombatCheck] Wood: fresh fight, Army 2 -> 5 hits of 8 against each of two enemies passed");
    }
}
#endif
