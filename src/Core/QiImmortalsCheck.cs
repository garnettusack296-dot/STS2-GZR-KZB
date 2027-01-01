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
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Encounters.Mocks;
using MegaCrit.Sts2.Core.Models.Monsters;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.TestSupport;
using Whirlwind = MegaCrit.Sts2.Core.Models.Cards.Whirlwind;

namespace GZR_KZB.Core;

internal static class QiImmortalsCheck
{
    private static void Check(bool ok, string detail)
    {
        if (!ok) throw new InvalidOperationException("Qi immortals: " + detail);
    }

    private static void Models(Player p)
    {
        QiCard[] cards = [ModelDb.Card<TianQiXianGu>(), ModelDb.Card<DiQiXianGu>(), ModelDb.Card<RenQiXianGu>(),
            ModelDb.Card<ShangQiXianGu>(), ModelDb.Card<XiaQiXianGu>(), ModelDb.Card<QiNangGu>(),
            ModelDb.Card<TuQiRuLanFragment>(), ModelDb.Card<QiQunYunBaoFragment>(), ModelDb.Card<LongQiFragment>()];
        ExtensionRecipeIngredient[] any = [new("GZR_KZB_QI_SAC", static _ => true)];
        foreach (var model in cards)
        {
            Check(p.Character.CardPool.AllCards.Contains(model) && model.Tags.Contains(ExpansionDaoTags.QiDao) &&
                MainDaoResonanceSystem.IsStandardDroppableCard(model) && model.MaxUpgradeLevel == 1, "registration: " + model.Id);
            var card = model.ToMutable();
            for (var i = 0; i <= 1; i++)
            {
                if (i == 1) { card.UpgradeInternal(silent:true); card.FinalizeUpgradeInternal(); }
                var text = card.GetDescriptionForPile(PileType.None);
                Check(!string.IsNullOrWhiteSpace(text) && !text.Contains('{') && !text.Contains("GZR_KZB_"), card.Id + ": " + text);
                if (model.Type == CardType.Power)
                    Check(model.Rank == 8 && card.EnergyCost.GetResolved() == 1 - i && card.HoverTips.OfType<HoverTip>()
                        .Any(t => t.Id.Contains("GZR_KZB_CANON_QI_DUKE.title")), "three qi upgrade or Duke tip: " + model.Id);
                if (model.Rank == 0)
                    Check(!card.CanBeGeneratedInCombat && !card.CanBeGeneratedByModifiers && !card.IsAllowedInBlitz &&
                        card.HoverTips.OfType<HoverTip>().Any(t => t.Id.Contains("GZR_KZB_CANON_QI_FRAGMENT.title")) &&
                        !ExtensionRecipeCraftSystem.CanMatchIngredients(any, [card], 0), "fragment leaked: " + model.Id);
            }
        }
        Check(cards.Count(c => c.Rank == 0) == 3 && cards.Count(c => c.Rank == 7) == 2 && cards[5].Rank == 3 &&
            cards.Count(MainDaoResonanceSystem.IsUniqueImmortalGu) == 5, "five immortals, one mortal, three fragments");
    }

    internal static async Task Run(Player p, CombatState combat, RunState run)
    {
        Models(p);
        var ctx = new ThrowingPlayerChoiceContext();
        var picker = new TestCardSelector();
        using var selection = CardSelectorStack.SetTestSelector(picker);
        var body = p.Creature;
        var state = p.PlayerCombatState!;
        var enemy = combat.Enemies.Single();
        async Task Clear()
        {
            if (state.AllCards.Any()) await CardPileCmd.RemoveFromCombat(state.AllCards.ToArray(), skipVisuals:true);
            if (body.Block > 0) await CreatureCmd.LoseBlock(ctx, body, body.Block, body);
            await PlayerCmd.GainEnergy(15, p);
        }
        async Task<T> Put<T>(PileType pile = PileType.Hand, bool plus = false) where T : CardModel
        {
            var card = combat.CreateCard<T>(p);
            if (plus) { card.UpgradeInternal(silent:true); card.FinalizeUpgradeInternal(); }
            await CardPileCmd.Add(card, pile, CardPilePosition.Bottom, skipVisuals:true);
            Check(card.Pile?.Type == pile, "failed to place " + card.Id);
            return card;
        }
        async Task Play(CardModel card, int price)
        {
            var target = card.TargetType == TargetType.AnyEnemy ? enemy : null;
            Check(card.Pile == state.Hand && card.CanPlayTargeting(target), "unplayable " + card.Id);
            var (energy, stars) = await card.SpendResources();
            Check(energy == price, $"{card.Id} paid {energy}, expected {price}");
            var paid = new ResourceInfo { EnergySpent = energy, EnergyValue = energy, StarsSpent = stars, StarValue = stars };
            await card.OnPlayWrapper(ctx, target, false, paid, true).WaitAsync(TimeSpan.FromSeconds(4));
        }

        await Clear();
        var spare = await Put<StartQiGuard>();
        var sac = await Put<QiNangGu>();
        picker.PrepareToSelect(Array.Empty<int>());
        await Play(sac, 0);
        Check(sac.Pile == state.ExhaustPile && spare.Pile == state.Hand && QiSea.Count(p) == 0 && body.Block == 0,
            "canceling optional storage moved a card");
        var stored = await Put<QiNangGu>();
        var upgraded = await Put<QiNangGu>(plus:true);
        picker.PrepareToSelect(new[] {1});
        await Play(upgraded, 0);
        Check(upgraded.Pile == state.ExhaustPile && body.Block == 4 && spare.Pile == state.Hand &&
            QiSea.Held(p).SequenceEqual([stored]) && QiSea.Depth(p) == 4, "selected hand card, upgrade or depth");
        await QiSea.Release(ctx, p, [stored]);
        await QiSea.Swallow(ctx, p, [stored]);
        Check(QiSea.Depth(p) == 4, "the same sac triggered twice in one turn");
        var newSac = await Put<QiNangGu>(PileType.Draw);
        var upper = await Put<ShangQiXianGu>(PileType.Draw);
        var guard = await Put<StartQiGuard>(PileType.Draw);
        var selected = await Put<StartStoneSkin>(PileType.Draw);
        picker.PrepareToSelect(Array.Empty<int>());
        await QiSea.Inhale(ctx, p);
        Check(QiSea.Depth(p) == 4 && state.DrawPile.Cards.SequenceEqual([newSac, upper, guard, selected]), "cancel spent depth");
        picker.PrepareToSelect(new[] {3});
        await QiSea.Inhale(ctx, p);
        Check(QiSea.Held(p).SequenceEqual([stored, newSac, upper, guard]) && QiSea.Depth(p) == 4 &&
            selected.Pile == state.Hand && selected.EnergyCost.GetResolved() == 0, "same Inhale: new sac or Upper Qi timing");
        await Play(selected, 0);
        Check(selected.EnergyCost.GetResolved() == 1, "Upper Qi did not expire on play");
        var normal = await Put<StartStoneSkin>(PileType.Draw);
        await QiSea.Inhale(ctx, p);
        Check(QiSea.Depth(p) == 2 && normal.Pile == state.Hand && normal.EnergyCost.GetResolved() == 1,
            "depth carried past the next Inhale or second discount in one turn");
        await QiSea.Release(ctx, p, [upper]);
        await CardPileCmd.Add(upper, PileType.Hand, skipVisuals:true);
        var block = body.Block;
        await Play(upper, 1);
        Check(body.Block == block + 8, "Upper Qi Block");
        await CardPileCmd.Add(upper, PileType.Hand, skipVisuals:true);
        CardCmd.Upgrade(upper);
        await Play(upper, 1);
        Check(body.Block == block + 19, "Upper Qi upgrade");
        await QiSea.Swallow(ctx, p, [await Put<LongQiFragment>()]);
        Check(body.GetPowerAmount<StrengthPower>() == 1, "Dragon Qi temporary Strength");
        await CombatSmokeCheck.NextPlayerTurn(p, combat);
        Check(body.GetPowerAmount<StrengthPower>() == 0, "Dragon Qi lasted beyond the turn");
        await Clear();

        await QiSea.Swallow(ctx, p, [await Put<ShangQiXianGu>()]);
        var x = await Put<Whirlwind>(PileType.Draw);
        await QiSea.Inhale(ctx, p);
        var free = await Put<StartQiBreath>(PileType.Draw);
        await QiSea.Inhale(ctx, p);
        var costly = await Put<DaQiXianGu>(PileType.Draw);
        await QiSea.Inhale(ctx, p);
        Check(x.Pile == state.Hand && x.EnergyCost.CostsX && free.EnergyCost.GetResolved() == 0 &&
            costly.Pile == state.Hand && costly.EnergyCost.GetResolved() == 1, "X or zero consumed Upper Qi / turn reset");
        await Clear();
        await CreatureCmd.SetCurrentHp(enemy, 200);
        var lower = await Put<XiaQiXianGu>();
        await Play(lower, 1);
        await CardPileCmd.Add(lower, PileType.Hand, skipVisuals:true);
        CardCmd.Upgrade(lower);
        await Play(lower, 1);
        Check(enemy.CurrentHp == 176, "Lower Qi 10/14");
        await Play(await Put<QiQunYunBaoFragment>(), 1);
        await Play(await Put<QiQunYunBaoFragment>(plus:true), 1);
        Check(enemy.CurrentHp == 155, "random 3x3 / 3x4 on a single target");
        await Play(await Put<LongQiFragment>(), 1);
        await Play(await Put<LongQiFragment>(plus:true), 1);
        Check(enemy.CurrentHp == 135, "Dragon Qi 2x4 / 2x6");
        var second = await CreatureCmd.Add<BigDummy>(combat);
        await CreatureCmd.SetCurrentHp(second, 200);
        await QiSea.Swallow(ctx, p, [lower, await Put<QiQunYunBaoFragment>()]);
        Check(enemy.CurrentHp == 132 && second.CurrentHp == 192, "highest HP target followed by unpowered area damage");
        await CreatureCmd.SetCurrentHp(body, body.MaxHp);
        await QiSea.Swallow(ctx, p, [await Put<TuQiRuLanFragment>()]);
        await CreatureCmd.SetCurrentHp(body, body.MaxHp - 6);
        var orchid = await Put<TuQiRuLanFragment>();
        await Play(orchid, 1);
        Check(orchid.Pile == state.ExhaustPile && body.Block == 7 && body.CurrentHp == body.MaxHp - 5, "orchid play");
        await QiSea.Swallow(ctx, p, [await Put<TuQiRuLanFragment>(), await Put<TuQiRuLanFragment>(), await Put<TuQiRuLanFragment>()]);
        await Play(await Put<TuQiRuLanFragment>(plus:true), 1);
        Check(body.CurrentHp == body.MaxHp - 3 && body.Block == 17, "shared 3 HP cap, full HP exception, or upgraded Block");

        await Play(await Put<TianQiXianGu>(), 1);
        await Play(await Put<DiQiXianGu>(plus:true), 0);
        await Play(await Put<RenQiXianGu>(plus:true), 0);
        bool Single<T>() where T : PowerModel => body.GetPower<T>() is { Amount: 1, StackType: PowerStackType.Single };
        Check(Single<TianQiPower>() && Single<DiQiPower>() && Single<RenQiPower>(), "three non-stacking permissions");
        await CombatSmokeCheck.NextPlayerTurn(p, combat);
        Check(Single<TianQiPower>() && Single<DiQiPower>() && Single<RenQiPower>(), "three qi expired early");
        await Clear();
        await QiSea.Swallow(ctx, p, [await Put<QiNangGu>(), await Put<TuQiRuLanFragment>()]);
        Check(QiEntry.BonusDepth(p) == 2 && body.CurrentHp == body.MaxHp - 3, "healing limit reset each turn");
        combat = await CombatSmokeCheck.EnterEncounter<MockMonsterEncounter>(run);
        state = p.PlayerCombatState!;
        await Clear();
        Check(!body.HasPower<TianQiPower>() && !body.HasPower<DiQiPower>() && !body.HasPower<RenQiPower>() &&
            QiEntry.BonusDepth(p) == 0, "three qi or sac carried between combats");
        await CreatureCmd.SetCurrentHp(body, body.MaxHp - 4);
        await QiSea.Swallow(ctx, p, [await Put<TuQiRuLanFragment>()]);
        Check(body.CurrentHp == body.MaxHp - 3, "orchid limit carried between combats");
        GD.Print("[CombatCheck] Qi immortals: 9 cards, sac timing/cancel, Upper Qi X/zero/once, Lower Qi, 3 fragments, 3 permissions and combat reset passed");
    }
}
#endif
