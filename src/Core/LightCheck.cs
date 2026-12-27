#if COMBAT_CHECK
using System.Text.RegularExpressions;
using Godot;
using GZR_KZB.Cards;
using GZR_KZB.Powers;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Combat.History.Entries;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Encounters.Mocks;
using MegaCrit.Sts2.Core.Models.Monsters;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.ValueProps;
using BaseCards = MegaCrit.Sts2.Core.Models.Cards;

namespace GZR_KZB.Core;

internal static class LightCheck
{
    internal static async Task Run(Player player, CombatState combat, RunState run)
    {
        var ctx = new ThrowingPlayerChoiceContext();
        var deck = player.Deck.Cards.ToArray();
        var body = player.Creature;
        var state = player.PlayerCombatState!;
        var enemy = combat.Enemies.Single();
        int Stacks<T>() where T : PowerModel => body.GetPower<T>()?.Amount ?? 0;
        int Rays() => Stacks<RefractionPower>();
        int Shine() => Stacks<ShanYaoPower>();
        int Steps() => Stacks<RainbowStepPower>();
        void Check(bool ok, string why)
        {
            if (!ok) throw new InvalidOperationException($"Light: {why}; energy={state.Energy}, block={body.Block}, " +
                $"refraction={Rays()}, shine={Shine()}, step={Steps()}, round={combat.RoundNumber}");
        }
        async Task<T> Put<T>(PileType pile = PileType.Hand, bool plus = false) where T : CardModel
        {
            var card = combat.CreateCard<T>(player);
            await CardPileCmd.Add(card, pile, CardPilePosition.Bottom, skipVisuals: true);
            if (plus) CardCmd.Upgrade(card);
            Check(card.Pile?.Type == pile, "placement " + card.Id);
            return card;
        }
        async Task Deal(bool first = false)
        {
            if (!first)
            {
                combat = await CombatSmokeCheck.EnterEncounter<MockMonsterEncounter>(run);
                body = player.Creature;
                state = player.PlayerCombatState!;
                enemy = combat.Enemies.Single();
            }
            Check(state.Energy == 3 && body.Block == 0 && Rays() == 0 && Shine() == 0 && Steps() == 0 &&
                player.Deck.Cards.SequenceEqual(deck), "carryover");
            await CardPileCmd.RemoveFromCombat(state.AllCards.ToArray(), skipVisuals: true);
            for (var i = 0; i < 9; i++) await Put<StartStoneSkin>(PileType.Draw);
        }
        void Panel(CardModel card, int value, string word)
        {
            var text = CombatSmokeCheck.DisplayCard(card, PileType.Hand).Text;
            Check(!text.Contains('{') && text.Contains(word) && Regex.IsMatch(text, $@"(?<!\d){value}(?!\d)"), $"{card.Id}: {text}");
            card.UpdateDynamicVarPreview(CardPreviewMode.Normal, card.Type == CardType.Attack ? enemy : null, card.DynamicVars);
            var preview = card.DynamicVars[card.Type == CardType.Attack ? "Damage" : "Block"].PreviewValue;
            Check(preview == value, $"{card.Id} preview {preview}, expected {value}");
        }
        async Task Use(CardModel card, int? cost, int draws = 0, params (Creature target, int damage)[] hits)
        {
            var target = card.TargetType == TargetType.AnyEnemy ? enemy : null;
            Check(card.Pile == state.Hand && card.CanPlayTargeting(target), "unplayable " + card.Id);
            ResourceInfo paid = default;
            if (cost != null)
            {
                var before = state.Energy;
                var (energy, stars) = await card.SpendResources();
                Check(energy == cost && state.Energy == before - cost, $"{card.Id} paid {energy}, expected {cost}");
                paid = new ResourceInfo { EnergySpent = energy, EnergyValue = energy, StarsSpent = stars, StarValue = stars };
            }
            var history = CombatManager.Instance.History;
            var start = history.Entries.Count();
            await card.OnPlayWrapper(ctx, target, cost == null, paid, true).WaitAsync(TimeSpan.FromSeconds(4));
            Check(state.PlayPile.IsEmpty && (card is not (FenGuang or HongDun) || card.Pile == state.ExhaustPile), "pile " + card.Id);
            var events = history.Entries.Skip(start).ToArray();
            var drawn = events.OfType<CardDrawnEntry>().Count();
            Check(drawn == draws, $"{card.Id} drew {drawn}, expected {draws}");
            // Include fixed damage with no CardSource and targets that died during this play.
            var actual = events.OfType<DamageReceivedEntry>().ToArray();
            Check(actual.Length == hits.Length && hits.GroupBy(h => h.target).All(group =>
                actual.Where(e => e.Receiver == group.Key).Select(e => e.Result.TotalDamage).SequenceEqual(group.Select(h => h.damage))),
                $"{card.Id} expected [{string.Join(',', hits.Select(h => h.damage))}], got [{string.Join(',', actual.Select(e => e.Result.TotalDamage))}]");
        }

        await Deal(first: true);
        var beam = await Put<StartBeam>();
        var prism = await Put<StartPrism>();
        var blade = await Put<DaoGuangGu>();
        Panel(beam, 7, "闪耀");
        Panel(prism, 6, "折射");
        Panel(blade, 6, "技能");
        var hp = enemy.CurrentHp;
        await Use(beam, 1, 0, (enemy, 7));
        Check(Shine() == 1, "Beam grant");
        await Use(prism, 1);
        Check(body.Block == 6 && Shine() == 1 && Rays() == 1, "Prism spent Shine or drew");
        await Use(blade, 1, 1, (enemy, 9), (enemy, 9));
        Check(hp - enemy.CurrentHp == 25 && body.Block == 10 && Rays() == 0 && Shine() == 0 && state.Energy == 0 &&
            state.Hand.Cards.Count == 1, "Beam / Prism / Blade");
        GD.Print("[CombatCheck] Light: 3 Energy, 7 + 9x2, 6 + 4 Block, draw 1 passed");

        await Deal();
        var older = await Put<BaseCards.StrikeIronclad>(PileType.Discard);
        beam = await Put<StartBeam>(PileType.Discard);
        await Put<StartPrism>(PileType.Discard);
        var recall = await Put<HuiGuang>();
        Panel(recall, 8, "闪耀");
        await Use(recall, 1);
        Check(body.Block == 8 && Shine() == 1 && older.Pile == state.DiscardPile && beam.Pile == state.Hand &&
            beam.EnergyCost.GetResolved() == 1, "Recall must recover only the last attack at full cost");
        await Use(beam, 1, 0, (enemy, 10));
        Check(Shine() == 1, "Beam lost or stacked its replacement Shine");
        await Use(await Put<BaseCards.DefendIronclad>(), null);
        await Use(await Put<DaoGuangGu>(), 1, 0, (enemy, 9), (enemy, 9));
        Check(Shine() == 0, "Blade left Shine");

        await Deal();
        var spare = await CreatureCmd.Add<BigDummy>(combat);
        var low = await CreatureCmd.Add<BigDummy>(combat);
        await CreatureCmd.SetCurrentHp(enemy, 29);
        await CreatureCmd.SetCurrentHp(spare, 100);
        await CreatureCmd.SetCurrentHp(low, 38);
        await CreatureCmd.GainBlock(enemy, 12, ValueProp.Unpowered, null);
        await CreatureCmd.GainBlock(low, 2, ValueProp.Unpowered, null);
        await PowerCmd.Apply<StrengthPower>(ctx, body, 2, body, null);
        await PowerCmd.Apply<WeakPower>(ctx, body, 1, enemy, null);
        await PowerCmd.Apply<VulnerablePower>(ctx, low, 1, body, null);
        await Use(await Put<FenGuang>(), 0, 1);
        await Use(await Put<FenGuang>(plus: true), 0, 2);
        await Use(await Put<HuiGuang>(), 1);
        Check(Rays() == 2 && Shine() == 1, "stacking");
        // The primary is the weakest. (6 + 2) * .75 * 1.5 = 9; floor((9 + 9) / 2) once, not 4 twice.
        await Use(await Put<DaoGuangGu>(), 1, 1, (enemy, 9), (enemy, 9), (low, 9));
        Check(enemy.CurrentHp == 23 && low.CurrentHp == 31 && low.Block == 0 && spare.CurrentHp == 100 && Rays() == 1 &&
            body.Block == 8 && Shine() == 0, "wrong target, rounding, Block, recursion or repeat modifiers");
        await Use(await Put<BaseCards.StrikeIronclad>(), 1, 0, (enemy, 6), (low, 3));
        Check(Rays() == 0 && low.CurrentHp == 28, "native Strike");
        GD.Print("[CombatCheck] Light: Recall, Shine replacement, manual order, stacked 3-target 9 + 9 -> 9 and native 6 -> 3 passed");

        await Deal();
        var survivor = enemy;
        enemy = await CreatureCmd.Add<BigDummy>(combat);
        await CreatureCmd.SetCurrentHp(enemy, 3);
        await CreatureCmd.GainBlock(enemy, 2, ValueProp.Unpowered, null);
        await Use(await Put<StartPrism>(), 1);
        await Use(await Put<BaseCards.StrikeIronclad>(), 1, 0, (enemy, 5), (survivor, 2));
        Check(enemy.IsDead && Rays() == 0 && body.Block == 6, "kill: counted overkill or switched to solo");

        await Deal();
        var other = await CreatureCmd.Add<BigDummy>(combat);
        await Use(await Put<FenGuang>(), 0, 1);
        await Use(await Put<BaoYueGuangWangGu>(), 2, 0, (enemy, 20), (other, 20));
        Check(Rays() == 2 && Stacks<GuangDaoDaoHenPower>() == 1, "Moon King consumed a charge or lost its mark");
        await CreatureCmd.SetCurrentHp(other, 3);
        await Use(await Put<BaseCards.StrikeIronclad>(), 1, 0, (enemy, 6), (other, 3));
        Check(other.IsDead && Rays() == 1 && body.Block == 0, "secondary kill spent another charge");

        await Deal();
        await Use(await Put<HongDun>(), 0);
        Check(Rays() == 1 && Steps() == 1, "Rainbow");
        await Use(await Put<BaseCards.StrikeIronclad>(), 1, 0, (enemy, 6));
        await Use(await Put<FenGuang>(), 0, 1);
        var waived = await Put<BaseCards.DefendIronclad>();
        waived.EnergyCost.SetThisTurnOrUntilPlayed(0);
        await Use(waived, 0);
        await Use(await Put<BaseCards.Malaise>(), 2);
        prism = await Put<StartPrism>();
        var big = await Put<BaseCards.Impervious>();
        Check(Steps() == 1 && prism.EnergyCost.GetResolved() == 0 && big.EnergyCost.GetResolved() == 1 && Steps() == 1,
            "attack, zero, waived, X or previews spent Rainbow");
        await Use(prism, 0);
        Check(Steps() == 0 && big.EnergyCost.GetResolved() == 2, "one-to-zero discount repeated");
        await PlayerCmd.GainEnergy(1, player);
        await Use(await Put<HongDun>(plus: true), 0, 1);
        await Use(big, 1);
        Check(Steps() == 0 && Rays() == 3, "two-to-one discount");

        await Deal();
        await Use(await Put<HongDun>(), 0);
        await CombatSmokeCheck.NextPlayerTurn(player, combat);
        Check(Steps() == 0 && Rays() == 1 && body.Block == 0, "turn expiry");
        await PowerCmd.Apply<DexterityPower>(ctx, body, 3, body, null);
        blade = await Put<DaoGuangGu>(plus: true);
        Panel(blade, 8, "技能");
        await Use(blade, 1, 0, (enemy, 8), (enemy, 8));
        Check(body.Block == 4 && Rays() == 0, "fixed Block or previous-turn skill");
        for (var i = 0; i < 3; i++) await Use(await Put<FenGuang>(), 0, 1);
        await Use(await Put<DaoGuangGu>(), null, 0, (enemy, 6), (enemy, 6));
        Check(Rays() == 2 && body.Block == 7, "automatic Blade must not draw or replace the previous manual skill");
        blade = await Put<DaoGuangGu>();
        blade.BaseReplayCount = 1;
        await Use(blade, 1, 1, (enemy, 6), (enemy, 6), (enemy, 6), (enemy, 6));
        Check(Rays() == 1 && body.Block == 10, "replay must not spend a second charge");
        Check(player.Deck.Cards.SequenceEqual(deck), "modified deck");
        GD.Print("[CombatCheck] Light: both kills, AoE, Rainbow 1->0 / 2->1, X, rollover, auto-play and replay passed");
    }
}
#endif
