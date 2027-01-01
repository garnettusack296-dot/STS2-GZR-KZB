#if COMBAT_CHECK
using Godot;
using GZR_KZB.Cards;
using GZR_KZB.Powers;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Encounters.Mocks;
using MegaCrit.Sts2.Core.Runs;
using Defend = MegaCrit.Sts2.Core.Models.Cards.DefendIronclad;
using Strike = MegaCrit.Sts2.Core.Models.Cards.StrikeIronclad;

namespace GZR_KZB.Core;

internal static class RefineVitalCheck
{
    private static void Check(bool ok, string reason)
    {
        if (!ok) throw new InvalidOperationException("Refinement Vital: " + reason);
    }

    private static void Panel(RefinementToken card, int expected)
    {
        Check(card.Rarity == CardRarity.Token && card.Pile?.Type == PileType.Hand && !card.IsUpgradable &&
            !card.CanBeGeneratedInCombat && !card.CanBeGeneratedByModifiers && card.Keywords.Contains(CardKeyword.Exhaust),
            "unexpected product properties: " + card.Id);
        // The same card must change in hand when another Mark arrives after it was made.
        card.UpdateDynamicVarPreview(CardPreviewMode.Normal, null, card.DynamicVars);
        var preview = card is ChiRenToken ? card.DynamicVars.Damage.PreviewValue : card.DynamicVars.Block.PreviewValue;
        var (title, text) = CombatSmokeCheck.DisplayCard(card, PileType.Hand);
        Check(preview == expected && !string.IsNullOrWhiteSpace(title) && !text.Contains('{') && text.Contains(expected.ToString()),
            $"{title}: wanted {expected}, preview {preview}, label {text}");
    }

    internal static async Task Run(Player player, CombatState combat, RunState run)
    {
        var context = new ThrowingPlayerChoiceContext();
        var moves = ModelDb.AllCards.OfType<Shazhao.ExtensionShaZhaoCardBase>().ToArray();
        Check(moves.Length == 56 && moves.All(c => ShengLianPower.Kindling(c.ToMutable())) &&
            ShengLianPower.Kindling(ModelDb.Card<YueMangGu>().ToMutable()) &&
            ModelDb.AllCards.OfType<BranchGu>().All(c => !ShengLianPower.Kindling(c.ToMutable())),
            "old moves, Moonlight upgrades or double kindling for a forged branch");
        var deck = player.Deck.Cards.ToArray();
        CardModel? stale = null;
        foreach (var (rank, upgrades, marks) in new[] { (1, 1, 1), (4, 1, 2), (6, 2, 2), (8, 2, 3), (9, 3, 3) })
        {
            if (rank != 1) combat = await CombatSmokeCheck.EnterEncounter<MockMonsterEncounter>(run);
            var body = player.Creature;
            var state = player.PlayerCombatState!;
            var enemy = combat.Enemies.Single();
            int Heat() => Refine.Heat(body);
            int Marks() => Refine.Marks(body);

            // Inspect the new fight before removing any fixture cards or powers.
            if (stale != null)
            {
                await Refine.Mark(context, stale, 1);
                await Refine.Add(context, stale, 1);
            }
            Check(Heat() == 0 && Marks() == 0 && !body.HasPower<ShengLianPower>() &&
                !state.AllCards.OfType<RefinementToken>().Any() && player.Deck.Cards.SequenceEqual(deck),
                $"rank {rank}: a product, old source or power crossed combats");
            await CardPileCmd.RemoveFromCombat(state.AllCards.ToArray(), skipVisuals: true);
            state.ResetEnergy();

            async Task Play(CardModel card, int cost)
            {
                if (card.Pile == null) await CardPileCmd.Add(card, PileType.Hand, skipVisuals: true);
                var target = card.TargetType == TargetType.AnyEnemy ? enemy : null;
                Check(card.Pile == state.Hand && card.CanPlayTargeting(target), $"rank {rank}: unplayable {card.Id}");
                var before = state.Energy;
                var (energy, stars) = await card.SpendResources();
                Check(energy == cost && state.Energy == before - cost, $"{card.Id}: spent {energy} instead of {cost}");
                var paid = new ResourceInfo { EnergySpent = energy, EnergyValue = energy, StarsSpent = stars, StarValue = stars };
                await card.OnPlayWrapper(context, target, false, paid, skipCardPileVisuals: true).WaitAsync(TimeSpan.FromSeconds(4));
                Check(card.Pile != state.PlayPile && (card is not (ShengLianGu or RefinementToken) || card.Pile == state.ExhaustPile),
                    $"{card.Id}: stalled or not exhausted, pile {card.Pile?.Type}");
            }

            var vital = combat.CreateCard<ShengLianGu>(player);
            for (int i = 1; i < rank; i++) { vital.UpgradeInternal(silent: true); vital.FinalizeUpgradeInternal(); }
            Check(vital.Rank == rank && vital.Keywords.Contains(CardKeyword.Innate) == (rank >= 8) &&
                vital.Keywords.Contains(CardKeyword.Exhaust) && vital.Tags.SequenceEqual([ExpansionDaoTags.LianDao]),
                $"rank {rank}: growth, Innate or tag");
            var materials = Enumerable.Range(0, 4).Select(_ => combat.CreateCard<Strike>(player)).ToArray();
            foreach (var material in materials) await CardPileCmd.Add(material, PileType.Hand, skipVisuals: true);
            var start = state.Energy;
            var hp = enemy.CurrentHp;
            await Play(vital, 0);
            stale = vital;
            Check(vital.Type == CardType.Skill && hp == enemy.CurrentHp && state.Energy == start + (rank == 9 ? 1 : 0) &&
                materials.Count(c => c.IsUpgraded) == upgrades && Marks() == marks && body.HasPower<ShengLianPower>() && Heat() == (rank < 6 ? 2 : 0),
                $"rank {rank}: upgraded {materials.Count(c => c.IsUpgraded)}, net cost {start - state.Energy}, marks {Marks()}, heat {Heat()}");
            await CardPileCmd.RemoveFromCombat(materials, skipVisuals: true);

            if (rank < 6)
            {
                Check(!state.AllCards.OfType<RefinementToken>().Any(), "forged below three Heat");
                // The first real off-path Gu must still qualify after a generated ordinary Gu,
                // a clone, and a replay callback that did not include the original play.
                var generated = combat.CreateCard<GuiHuoGu>(player);
                await CardPileCmd.AddGeneratedCardToCombat(generated, PileType.Hand, player);
                await Play(generated, 0);
                var ordinary = combat.CreateCard<GuiHuoGu>(player);
                await CardPileCmd.Add(ordinary, PileType.Hand, skipVisuals: true);
                await Play(ordinary.CreateClone(), 0);
                await body.GetPower<ShengLianPower>()!.AfterCardPlayed(context, new CardPlay
                {
                    Card = ordinary, Player = player, Target = enemy, ResultPile = PileType.Discard,
                    Resources = default, IsAutoPlay = false, PlayIndex = 1, PlayCount = 2
                });
                Check(Heat() == 2 && !state.AllCards.OfType<RefinementToken>().Any(), "generated Gu, clone or replay kindled");
                await Play(ordinary, 0);
            }

            Check(Heat() == 0 && state.AllCards.OfType<RefinementToken>().Count() == 1,
                $"rank {rank}: missing or duplicate product");
            var product = state.Hand.Cards.OfType<RefinementToken>().Single();
            Check(rank < 6 ? product is ChiRenToken : product is YuYiToken, "wrong card finished the first batch");
            Panel(product, (rank < 6 ? 8 : 7) + marks);
            await Refine.Add(context, product, 3);
            await Refine.Mark(context, product, 1);
            Check(Marks() == marks && state.AllCards.OfType<RefinementToken>().Count() == 1, "product fed its own furnace");
            hp = enemy.CurrentHp;
            var initialBlock = body.Block;
            await Play(product, 0);
            Check(Heat() == 0 && (rank < 6 ? hp - enemy.CurrentHp == 8 + marks : body.Block - initialBlock == 7 + marks),
                $"rank {rank}: wrong product effect or self-kindling");
            await Play(combat.CreateCard<Strike>(player), 1);
            Check(Heat() == (rank < 6 ? 0 : 1), $"rank {rank}: missed first Basic or double trigger");
            if (rank != 1) continue;

            await Refine.Add(context, vital, 2);
            for (int i = 0; i < 5; i++) await CardPileCmd.Add(combat.CreateCard<Strike>(player), PileType.Draw, skipVisuals: true);
            await CombatSmokeCheck.NextPlayerTurn(player, combat);
            Check(Heat() == 2 && Marks() == 1, "unused Heat or Marks expired at turn end");
            var defend = combat.CreateCard<Defend>(player);
            await Play(defend, 1);
            var robe = state.Hand.Cards.OfType<YuYiToken>().Single();
            Check(Heat() == 0, "first Basic did not pay exactly three Heat next turn");
            Panel(robe, 8);
            await Refine.Mark(context, defend, 99);
            await Refine.Mark(context, defend, 1);
            Check(Marks() == 5 && body.GetPower<LianDaoHenPower>()?.Amount == 5, "mark cap must apply to the actual power");
            Panel(robe, 12);
            var block = body.Block;
            await Play(robe, 0);
            Check(body.Block == block + 12 && Heat() == 0, "robe displayed a different amount than it blocked");
            await Play(state.Hand.Cards.OfType<Strike>().First(), 1);
            Check(Heat() == 0, "second Basic triggered in the same turn");

            for (int i = state.Hand.Cards.Count; i < CardPile.MaxCardsInHand; i++)
                await CardPileCmd.Add(combat.CreateCard<Strike>(player), PileType.Hand, skipVisuals: true);
            await Refine.Add(context, defend, 2);
            await Refine.Add(context, defend, 6);
            Check(Heat() == 2 && state.Hand.Cards.Count == CardPile.MaxCardsInHand &&
                PileType.Discard.GetPile(player).Cards.OfType<YuYiToken>().Count(c => c.Owner == player) == 2 &&
                !state.Hand.Cards.OfType<RefinementToken>().Any(), "2+6 Heat: expected two discarded robes and two Heat");
        }
        Check(player.Deck.Cards.SequenceEqual(deck), "battle products leaked into the permanent deck");
        await RefiningWaiverCheck.Run(player, run);
        GD.Print("[CombatCheck] Refinement Vital: ranks 1/4/6/8/9, free upgrades, live panels, off-path trigger, overflow and combat reset passed");
    }
}
#endif
