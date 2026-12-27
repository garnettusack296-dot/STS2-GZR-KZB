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
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.ValueProps;
using BaseCards = MegaCrit.Sts2.Core.Models.Cards;

namespace GZR_KZB.Core;

internal static class HumanCheck
{
    internal static async Task Run(Player player, CombatState combat, RunState run)
    {
        var ctx = new ThrowingPlayerChoiceContext();
        var deck = player.Deck.Cards.Select(c => (c, c.CurrentUpgradeLevel)).ToArray();
        var body = player.Creature;
        var state = player.PlayerCombatState!;
        var enemy = combat.Enemies.Single();
        void Check(bool ok, string reason)
        {
            if (!ok) throw new InvalidOperationException($"Human: {reason}; round={combat.RoundNumber}, energy={state.Energy}, " +
                $"hp={body.CurrentHp}, block={body.Block}, enemy={enemy.CurrentHp}/{enemy.Block}, hand={state.Hand.Cards.Count}");
        }
        async Task<T> Put<T>(PileType pile = PileType.Hand, bool plus = false) where T : CardModel
        {
            var card = combat.CreateCard<T>(player);
            if (plus) { card.UpgradeInternal(silent: true); card.FinalizeUpgradeInternal(); }
            await CardPileCmd.Add(card, pile, CardPilePosition.Bottom, skipVisuals: true);
            Check(card.Pile?.Type == pile && card.IsUpgraded == plus, "placement " + card.Id);
            return card;
        }
        async Task Deal(int stock = 0, bool first = false)
        {
            if (!first)
            {
                combat = await CombatSmokeCheck.EnterEncounter<MockMonsterEncounter>(run);
                state = player.PlayerCombatState!;
                body = player.Creature;
                enemy = combat.Enemies.Single();
            }
            Check(state.Energy == 3 && body.Block == 0 && !body.HasPower<PassTorchPower>() && !body.HasPower<HeroesPower>() &&
                player.Deck.Cards.Select(c => (c, c.CurrentUpgradeLevel)).SequenceEqual(deck), "carryover or permanent upgrade");
            await CardPileCmd.RemoveFromCombat(state.AllCards.ToArray(), skipVisuals: true);
            for (var i = 0; i < stock; i++) await Put<StartStoneSkin>(PileType.Draw);
        }
        void Preview(CardModel card, int value)
        {
            var key = card is Cards.DaXiaGu or LiangBaiJuShang ? "CalculatedDamage" : card.Type == CardType.Attack ? "Damage" : "Block";
            card.UpdateDynamicVarPreview(CardPreviewMode.Normal, null, card.DynamicVars);
            var hand = card.DynamicVars[key].PreviewValue;
            if (card.Type == CardType.Attack) card.UpdateDynamicVarPreview(CardPreviewMode.Normal, enemy, card.DynamicVars);
            var targeted = card.DynamicVars[key].PreviewValue;
            Check(hand == value && targeted == value, $"{card.Id} preview {hand}/{targeted}, expected {value}");
        }
        async Task Use(CardModel card, int? cost, int draws = 0, params int[] hits)
        {
            if (card.Pile == null) await CardPileCmd.Add(card, PileType.Hand, skipVisuals: true);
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
            var hp = body.CurrentHp;
            await card.OnPlayWrapper(ctx, target, cost == null, paid, true).WaitAsync(TimeSpan.FromSeconds(4));
            var events = history.Entries.Skip(start).ToArray();
            var damage = events.OfType<DamageReceivedEntry>().ToArray();
            var actual = damage.Where(e => e.Receiver == enemy).Select(e => e.Result.UnblockedDamage).ToArray();
            var drawn = events.OfType<CardDrawnEntry>().Count();
            Check(state.PlayPile.IsEmpty && drawn == draws && actual.SequenceEqual(hits),
                $"{card.Id}: expected {draws} draws [{string.Join(',', hits)}], got {drawn} [{string.Join(',', actual)}]");
            if (card is XiWangGu or FuShangXianGu or QingShang or ZhongWangSuoGui)
                Check(card.Pile == state.ExhaustPile, "not exhausted " + card.Id);
            if (card is QingShang && hp > 1)
                Check(damage.Length == 2 && damage[0].Receiver == body && body.CurrentHp == Math.Max(1, hp - 2), "wound before attack");
        }

        await Deal(10, first: true);
        var vital = await Put<FengRenGu>();
        var charge = await Put<StartCharge>();
        var defend = await Put<BaseCards.DefendIronclad>();
        await Use(await Put<XiWangGu>(), 0, 1);
        var drawnGuard = state.Hand.Cards.OfType<StartStoneSkin>().Single();
        Check(body.Block == 5 && body.HasPower<PassTorchPower>() && !vital.IsUpgraded && charge.IsUpgraded &&
            !defend.IsUpgraded && !drawnGuard.IsUpgraded, "Hope: expected only the leftmost non-Vital");
        await PlayerCmd.GainEnergy(1, player);
        await Use(await Put<BaseCards.StrikeIronclad>(), 1, 0, 6);
        await Use(charge.CreateClone(), 1, 0, 10);
        await Use(await Put<StartCharge>(plus: true), null, 0, 10);
        Check(!defend.IsUpgraded, "unupgraded, clone or automatic play spent Torch");
        charge.BaseReplayCount = 1;
        await Use(charge, 1, 0, 10, 10);
        Check(defend.IsUpgraded && !vital.IsUpgraded && !drawnGuard.IsUpgraded, "replay upgraded twice or chose a Vital");
        await Use(defend, 1);
        Check(!drawnGuard.IsUpgraded, "second upgraded play spent Torch twice");
        await CombatSmokeCheck.NextPlayerTurn(player, combat);
        await CardPileCmd.RemoveFromCombat(state.Hand.Cards.ToArray(), skipVisuals: true);
        vital = await Put<FengRenGu>();
        await Use(await Put<RenZhongHaoJie>(plus: true), 1, 1);
        Check(body.HasPower<HeroesPower>() && !vital.IsUpgraded && state.Hand.Cards.Count == 2, "Torch refresh or fallback draw");
        GD.Print("[CombatCheck] Human: Hope, manual origin, replay, turn refresh and fallback passed");

        // The copy should precede both draws, filling the last three hand slots.
        await Deal();
        await Put<StartCharge>(PileType.Draw);
        await Put<StartCharge>(PileType.Draw);
        await Put<ShuShengGu>();
        await Put<XiWangGu>();
        await Put<LongXingBingXue>();
        await Put<BaseCards.Malaise>();
        await Put<FenGuang>();
        var source = await Put<StartStoneSkin>(plus: true);
        await Put<BaseCards.DefendIronclad>();
        await Use(await Put<ShuShengGu>(), 1, 2);
        var copy = state.Hand.Cards.Single(c => c.IsClone);
        Check(copy.Id == source.Id && copy.IsUpgraded && copy.Keywords.Contains(CardKeyword.Exhaust) &&
            state.Hand.Cards.TakeLast(3).First() == copy, "Scholar target or draw order");
        await Use(copy, 0);
        Check(body.Block == 9 && copy.Pile == state.ExhaustPile && source.Pile == state.Hand &&
            source.EnergyCost.GetResolved() == 1 && !source.Keywords.Contains(CardKeyword.Exhaust), "Scholar changed the original");
        await Deal(3);
        await Put<YanDiHaoLing>();
        var clone = (await Put<StartStoneSkin>(PileType.Discard)).CreateClone();
        await CardPileCmd.Add(clone, PileType.Hand, skipVisuals: true);
        await Use(await Put<ShuShengGu>(plus: true), 1, 3);
        Check(state.Hand.Cards.Count == 5 && state.Hand.Cards.Single(c => c.IsClone) == clone, "copied a token, clone or new draw");
        await Deal(6);
        var scholar = await Put<ShuShengGu>();
        await Put<StartStoneSkin>();
        await Use(scholar.CreateClone(), 1, 2);
        Check(!state.Hand.Cards.Any(c => c.IsClone), "a copied Scholar created another copy");
        scholar.BaseReplayCount = 1;
        await Use(scholar, 1, 4);
        Check(state.Hand.Cards.Count(c => c.IsClone) == 1, "Scholar replay duplicated the imitation");
        GD.Print("[CombatCheck] Human: Scholar exclusions, order, cost, upgrade and Exhaust passed");

        await Deal(2);
        await Use(await Put<RenZhongHaoJie>(), 2);
        Check(body.HasPower<HeroesPower>(), "Heroes missing");
        await PlayerCmd.GainEnergy(3, player);
        var hero = await Put<Cards.DaXiaGu>(plus: true);
        await Put<XiWangGu>(plus: true);
        Preview(hero, 14);
        var blade = await Put<DaoGuangGu>(plus: true);
        var guard = await Put<StartStoneSkin>(plus: true);
        await Put<StartStoneSkin>(plus: true);
        await Put<BaiHongLueYing>(plus: true);
        Check(HumanWill.Count(hero) == 4, "two identical skills, attack and Power; exclude self and Vital");
        var plain = await Put<Cards.DaXiaGu>();
        Preview(plain, 30);
        await Use(plain, 1, 0, 30);
        Preview(hero, 38);
        await Use(hero, 1, 0, 38);
        await Use(await Put<FenGuang>(), 0, 1);
        Preview(blade, 14);
        await Use(blade, 1, 1, 14, 14);
        Check(body.Block == 7, "fixed Refraction Block gained Heroes");
        Preview(guard, 13);
        await Use(guard, 1);
        Check(body.Block == 20 && state.Energy == 0, "off-path block or payment");
        GD.Print("[CombatCheck] Human: live previews, 30/38, 14x2, fixed 7 and active 13 Block passed");

        await Deal();
        var ordinary = await Put<StartCharge>(PileType.Draw);
        var held = await Put<XiWangGu>(PileType.Draw, true);
        var free = await Put<HongDun>(PileType.Draw, true);
        var x = await Put<BaseCards.Malaise>(PileType.Draw, true);
        guard = await Put<StartStoneSkin>(PileType.Draw, true);
        var later = await Put<StartCharge>(PileType.Draw, true);
        await Use(await Put<ZhongWangSuoGui>(plus: true), 1);
        Check(state.Hand.Cards.SequenceEqual([free, x, guard]) && state.DrawPile.Cards.SequenceEqual([ordinary, held, later]) &&
            x.EnergyCost.CostsX && later.EnergyCost.GetResolved() == 1, "Rally: priority, order, Vital or X");
        await Use(guard, 0);
        await CardPileCmd.Add(guard, PileType.Hand, skipVisuals: true);
        Check(guard.EnergyCost.GetResolved() == 1, "Rally discount survived first play");
        await Deal();
        ordinary = await Put<StartCharge>(PileType.Draw);
        free = await Put<HongDun>(PileType.Draw, true);
        await Use(await Put<ZhongWangSuoGui>(), 1, 1);
        Check(state.Hand.Cards.SequenceEqual([free, ordinary]) && ordinary.EnergyCost.GetResolved() == 1, "discounted fallback draw");
        var costly = await Put<LiangBaiJuShang>(PileType.Draw, true);
        later = await Put<StartCharge>(PileType.Draw, true);
        await Use(await Put<ZhongWangSuoGui>(), 1);
        Check(later.Pile == state.Hand && later.EnergyCost.GetResolved() == 1, "Rally discounted a second positive cost");
        await Use(costly, 1, 0, 28);
        GD.Print("[CombatCheck] Human: ordered retrieval, waived play, X, shortfall and ordinary draw passed");

        await Deal(2);
        var startHp = body.CurrentHp;
        var strike = await Put<LiangBaiJuShang>();
        Preview(strike, 20);
        await CreatureCmd.GainBlock(body, 4, ValueProp.Unpowered, null);
        await CreatureCmd.Damage(ctx, body, 3, ValueProp.Move, enemy);
        await CreatureCmd.Damage(ctx, body, 8, ValueProp.Move, enemy);
        await Use(await Put<QingShang>(), 0, 1, 8);
        Check(body.CurrentHp == startHp - 9, "expected seven unblocked plus two self-damage");
        await Put<StartCharge>(plus: true);
        await Put<StartStoneSkin>(plus: true);
        await Use(await Put<FuShangXianGu>(), 1);
        Check(body.CurrentHp == startHp - 1 && body.Block == 10, "heal eight and block ten");
        await CreatureCmd.GainBlock(enemy, 40, ValueProp.Unpowered, null);
        var enemyHp = enemy.CurrentHp;
        Preview(strike, 29);
        await Use(strike, 2, 0, 29);
        Check(enemy.CurrentHp == enemyHp - 29 && enemy.Block == 40 && strike.Pile == state.DiscardPile, "piercing or reuse");
        await PlayerCmd.GainEnergy(2, player);
        await CardPileCmd.Add(strike, PileType.Hand, skipVisuals: true);
        await Use(strike, 2, 0, 29);
        Check(enemy.Block == 40 && strike.Pile == state.DiscardPile, "spent loss, counted enemy damage or broke Block");

        // Start wounded, not freshly damaged. Neither the prior encounter nor missing HP is a loss here.
        await CreatureCmd.SetCurrentHp(body, 2);
        await Deal(2);
        strike = await Put<LiangBaiJuShang>(plus: true);
        Preview(strike, 28);
        await Use(await Put<QingShang>(plus: true), 0, 1, 11);
        await Use(await Put<QingShang>(), 0, 1, 8);
        Check(body.CurrentHp == 1, "wounds must leave one HP");
        await Use(await Put<FuShangXianGu>(plus: true), 1);
        Check(body.CurrentHp == 7 && body.Block == 14, "upgraded heal counted itself or lost the held attack");
        Preview(strike, 29);
        await Use(strike, 2, 0, 29);
        await CreatureCmd.SetCurrentHp(body, startHp);
        GD.Print("[CombatCheck] Human: blocked, actual and healed losses, repeat piercing, combat reset and 1 HP floor passed");
    }
}
#endif
