#if COMBAT_CHECK
using Godot;
using GZR_KZB.Cards;
using GZR_KZB.Powers;
using GZR_KZB.Relics;
using GZR_KZB.Shazhao;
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
using BaseCards = MegaCrit.Sts2.Core.Models.Cards;

namespace GZR_KZB.Core;

internal static class TastingCheck
{
    internal static async Task Run(Player player, CombatState combat, RunState run)
    {
        var ctx = new ThrowingPlayerChoiceContext();
        var body = player.Creature;
        var state = player.PlayerCombatState!;
        var enemy = combat.Enemies.Single();
        var maxHp = body.MaxHp;
        var deck = player.Deck.Cards.Select(c => (c, c.CurrentUpgradeLevel)).ToArray();
        int Stacks<T>() where T : PowerModel => body.GetPower<T>()?.Amount ?? 0;
        int Vigor() => Stacks<VigorPower>();
        void Check(bool ok, string why)
        {
            if (!ok) throw new InvalidOperationException($"Tasting: {why}; energy={state.Energy}, vigor={Vigor()}, " +
                $"block={body.Block}, hand={state.Hand.Cards.Count}, exhaust={state.ExhaustPile.Cards.Count}");
        }
        void Unchanged() => Check(player.GetRelic<ShiDaoDiYun>() == null && body.MaxHp == maxHp &&
            player.Deck.Cards.Select(c => (c, c.CurrentUpgradeLevel)).SequenceEqual(deck), "permanent meal, HP or deck change");
        async Task<T> Put<T>(PileType pile = PileType.Hand) where T : CardModel
        {
            var card = combat.CreateCard<T>(player);
            await CardPileCmd.Add(card, pile, CardPilePosition.Bottom, skipVisuals: true);
            Check(card.Pile?.Type == pile, "could not place " + card.Id);
            return card;
        }
        async Task Deal(int stock, bool first = false)
        {
            if (!first)
            {
                combat = await CombatSmokeCheck.EnterEncounter<MockMonsterEncounter>(run);
                body = player.Creature;
                state = player.PlayerCombatState!;
                enemy = combat.Enemies.Single();
            }
            Unchanged();
            Check(state.Energy == 3 && body.Block == 0 && Vigor() == 0 && Stacks<StrengthPower>() == 0 &&
                Stacks<AftertastePower>() == 0 && Stacks<ShiDaoDaoHenPower>() == 0, "carryover");
            await CardPileCmd.RemoveFromCombat(state.AllCards.ToArray(), skipVisuals: true);
            for (int i = 0; i < stock; i++) await Put<StartStoneSkin>(PileType.Draw);
        }
        async Task Use(CardModel card, int cost, params int[] hits)
        {
            var target = card.TargetType == TargetType.AnyEnemy ? enemy : null;
            Check(card.Pile == state.Hand && card.CanPlayTargeting(target), "unplayable " + card.Id);
            if (hits.Length > 0)
            {
                card.UpdateDynamicVarPreview(CardPreviewMode.Normal, target, card.DynamicVars);
                Check(card.DynamicVars.Damage.PreviewValue == hits[0], $"{card.Id} preview {card.DynamicVars.Damage.PreviewValue}, expected {hits[0]}");
            }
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
                int[] expected = target == null || target == foe ? hits : [];
                Check(actual.SequenceEqual(expected), $"{card.Id} expected [{string.Join(',', expected)}], got [{string.Join(',', actual)}]");
            }
        }
        async Task Taste(PinChang taste, CardModel? food, int draws, bool firstEligible = false)
        {
            Check(taste.Type == CardType.Skill && taste.Tags.Contains(GuZhenRenTags.ShiDao), "wrong Tasting class or path");
            var kept = state.Hand.Cards.Where(c => c != taste && c != food).ToArray();
            var stock = state.DrawPile.Cards.Count;
            var selector = new TestCardSelector();
            if (firstEligible) selector.PrepareToSelect(new[] { 0 });
            else selector.PrepareToSelect(food == null ? Array.Empty<CardModel>() : new[] { food });
            using (CardSelectorStack.SetTestSelector(selector)) await Use(taste, 0);
            Check(taste.Pile == state.ExhaustPile && (food == null || food.Pile == state.ExhaustPile) &&
                kept.All(c => c.Pile == state.Hand) && state.Hand.Cards.Count == kept.Length + draws &&
                state.DrawPile.Cards.Count == stock - draws, $"{food?.Type.ToString() ?? "skip"}: exhaust, selection or draw {draws}");
            Unchanged();
        }

        await Deal(10, first: true);
        // Put every protected category before the two legal options. Select by filtered index, not identity.
        await Put<QiXiangJiuChong>();
        await Put<XueBenGu>();
        await Put<TunShiTianDi>();
        await Put<ZeiChao>();
        await Put<BaseCards.ByrdonisEgg>();
        var attack = await Put<BaseCards.StrikeIronclad>();
        var skill = await Put<StartStoneSkin>();
        await Taste(await Put<PinChang>(), attack, 1, firstEligible: true);
        Check(Vigor() == 5 && body.Block == 0 && state.Energy == 3, "attack reward");
        await PowerCmd.Apply<DexterityPower>(ctx, body, 2, body, null);
        var plus = await Put<PinChang>();
        CardCmd.Upgrade(plus);
        await Taste(plus, skill, 2);
        Check(body.Block == 6 && Vigor() == 5, "fixed Block with Dexterity or skill spent Vigor");
        await Use(await Put<BaseCards.StrikeIronclad>(), 1, 11);
        Check(Vigor() == 0, "refund without Nine Eyes");
        await CardPileCmd.RemoveFromCombat(state.Hand.Cards.ToArray(), skipVisuals: true);
        var curse = await Put<BaseCards.Injury>();
        await Taste(await Put<PinChang>(), await Put<BaseCards.Wound>(), 3);
        await Taste(await Put<PinChang>(), curse, 1);
        Check(Stacks<StrengthPower>() == 1 && state.Energy == 2 && Vigor() == 0, "curse or status reward");
        GD.Print("[CombatCheck] Tasting: five protections, Attack +5, Skill +6 fixed, Status draw 3, Curse +1 Strength passed");

        await Deal(6);
        var power = await Put<BaseCards.Inflame>();
        await Use(await Put<QiXiangJiuChong>(), 0);
        var sip = state.Hand.Cards.OfType<PinChang>().Single();
        Check(!sip.IsUpgraded && !state.AllCards.Any(c => c is ChiKu) && state.Energy == 4 && Vigor() == 5 &&
            Stacks<ShiDaoDaoHenPower>() == 1, "Seven Fragrances");
        await Taste(sip, null, 1);
        Check(state.Energy == 4 && body.Block == 0 && Vigor() == 5, "skipping granted a reward");
        await Use(await Put<JinXiuShiHeGu>(), 1);
        sip = state.Hand.Cards.OfType<PinChang>().Single();
        Check(!sip.IsUpgraded && !state.AllCards.Any(c => c is ChiKui) && state.DrawPile.Cards.Count == 3 &&
            state.Hand.Cards.Count == 5 && state.Energy == 5, "Brocade Box draw, generation or refund");
        await Taste(sip, power, 1);
        Check(state.Energy == 6 && Vigor() == 5, "power reward");

        await Use(await Put<JiuYanJiuChong>(), 1);
        Check(Stacks<AftertastePower>() == 1 && Stacks<ShiDaoDaoHenPower>() == 3 && Vigor() == 5, "Nine Eyes");
        var nine = await Put<JiuYanJiuChong>();
        CardCmd.Upgrade(nine);
        await Use(nine, 1);
        Check(Stacks<AftertastePower>() == 1 && Stacks<ShiDaoDaoHenPower>() == 5 && Vigor() == 9 &&
            Stacks<StrengthPower>() == 0 && Stacks<EnergyNextTurnPower>() == 0 && state.Energy == 4, "duplicate Nine Eyes+");
        await Use(await Put<BaseCards.StrikeIronclad>(), 1, 15);
        Check(Vigor() == 4, "9 -> 4");
        await Use(await Put<JinZhenGu>(), 1, 8, 8, 8);
        Check(Vigor() == 2, "4 -> 2 once per Needle");
        await CreatureCmd.Add<BigDummy>(combat);
        await Use(await Put<CaoMuJieBingGu>(), 2, 10, 10);
        Check(combat.Enemies.Count() == 2 && Vigor() == 1 && state.Energy == 0, "2 -> 1 once across all targets");
        await Use(await Put<CuiHuoGu>(), 0, 5);
        Check(Vigor() == 0, "1 -> 0");
        await Use(await Put<CuiHuoGu>(), 0, 4);
        Check(Vigor() == 0, "refund without Vigor");
        await PowerCmd.Apply<VigorPower>(ctx, body, 7, body, null);
        await PowerCmd.ModifyAmount(ctx, body.GetPower<VigorPower>()!, -4, body, null);
        Check(Vigor() == 3, "non-attack loss refunded");
        await Deal(0);
        GD.Print("[CombatCheck] Tasting: Seven, skip, Box, Power +1, Nine Eyes x2, Vigor 9/4/2/1/0, two targets and fresh combat passed");
    }
}
#endif
