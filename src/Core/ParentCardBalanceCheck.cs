#if COMBAT_CHECK
using System.Text.RegularExpressions;
using Godot;
using GZR_KZB.Cards;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;

namespace GZR_KZB.Core;

internal static class ParentCardBalanceCheck
{
    // Independent expectations. The last column is the parent's upgrade, not a second buff.
    private sealed record Sample(CardModel Model, int Cost, string Field, int Kai, int OriginalWithMod, int Upgrade);

    private static Sample[] Samples() =>
    [
        new(ModelDb.Card<Gu.YuPiGu>(),          1, "Block",   5,  7, 3),
        new(ModelDb.Card<Gu.MuJiaGu>(),         1, "Block",   8,  9, 2),
        new(ModelDb.Card<Gu.LeiGuDunGu>(),      1, "Block",   6,  8, 3),
        new(ModelDb.Card<Gu.TuQiangGu>(),       2, "Block",  12, 16, 3),
        new(ModelDb.Card<Gu.ShiGuiFuLiGu>(),    2, "Block",  11, 17, 3),
        new(ModelDb.Card<Gu.BaiXiangYuanLiGu>(),2, "Damage", 10, 13, 4),
        new(ModelDb.Card<Gu.JianYingGu>(),      1, "Damage",  4,  6, 0),
        new(ModelDb.Card<Gu.ZhanNianGu>(),      1, "Damage",  9, 10, 2),
        new(ModelDb.Card<Gu.RongYanZhaLieGu>(), 2, "Damage",  7, 11, 2),
        new(ModelDb.Card<Gu.ChiLi>(),           2, "Damage",  9, 12, 3),
        new(ModelDb.Card<Gu.ShiZhen>(),         1, "Damage",  4,  6, 0),
#if MY_GUZHENREN
        new(ModelDb.Card<Gu.QingNiuLaoLiGu>(),  1, "VigorPower", 5, 0, 2),
#else
        new(ModelDb.Card<Gu.QingNiuLaoLiGu>(),  1, "Damage",  0,  8, 2),
        new(ModelDb.Card<Gu.XueYueGu>(),        1, "Damage",  0,  7, 2),
#endif
        // Controls: an old unmodified card and the expansion's opening guard.
        new(ModelDb.Card<Gu.YueGuangGu>(),      1, "Damage",  6,  6, 3),
        new(ModelDb.Card<StartStoneSkin>(),     1, "Block",   7,  7, 2)
    ];

    internal static async Task Run(Player player)
    {
        var ctx = new ThrowingPlayerChoiceContext();
        var body = player.Creature;
        var combat = body.CombatState!;
        var state = player.PlayerCombatState!;
        var enemy = combat.Enemies.Single();
        var deck = player.Deck.Cards.ToArray();
        var samples = Samples();

        async Task Reset()
        {
            await CardPileCmd.RemoveFromCombat(state.AllCards.ToArray(), skipVisuals: true);
            foreach (var unit in new[] { body, enemy })
            {
                foreach (var power in unit.Powers.ToArray())
                    if (unit.Powers.Contains(power)) await PowerCmd.Remove(power);
                if (unit.Block > 0) await CreatureCmd.LoseBlock(ctx, unit, unit.Block, null);
                if (unit.CurrentHp < unit.MaxHp) await CreatureCmd.SetCurrentHp(unit, unit.MaxHp);
            }
            state.ResetEnergy();
        }

        foreach (var row in samples)
        foreach (var plus in new[] { false, true })
        {
            await Reset();
            var model = row.Model;
            var initial = ParentMod.Id == "GuZhenRen" ? row.OriginalWithMod : row.Kai;
            var printed = initial + (plus ? row.Upgrade : 0);
            void Check(bool ok, string message)
            {
                if (!ok) throw new InvalidOperationException($"Parent cards: {model.Id} plus={plus}: {message}");
            }
            void Values(CardModel c, int value, string stage)
            {
                Check(c.Id == model.Id && c.DynamicVars[row.Field].BaseValue == value &&
                      (c is not Gu.ShiZhen || c.DynamicVars.Block.BaseValue == value),
                    $"{stage}: expected {row.Field}={value}, got {c.DynamicVars[row.Field].BaseValue}");
            }

            Values(model, initial, "canonical");
            var card = combat.CreateCard(model, player);
            if (plus) { card.UpgradeInternal(silent: true); card.FinalizeUpgradeInternal(); }
            Values(card, printed, "create/upgrade");
            var saved = card;
            for (int i = 0; i < 2; i++)
            {
                saved = CardModel.FromSerializable(saved.ToSerializable());
                Check(saved.IsUpgraded == plus, "save changed upgrade");
                Values(saved, printed, "save round trip");
            }

            // The Hour Hand grows on real draws, not when copied or inspected.
            int expected = printed;
            if (card is Gu.ShiZhen)
            {
                await CardPileCmd.Add(card, PileType.Draw, skipVisuals: true);
                await CardPileCmd.Draw(ctx, 1, player);
                expected += plus ? 2 : 1;
            }
            else await CardPileCmd.Add(card, PileType.Hand, skipVisuals: true);
            var clone = card.CreateClone();
            Values(clone, expected, "combat clone");
            await CardPileCmd.Add(clone, PileType.Discard, skipVisuals: true);
            var target = card.TargetType == TargetType.AnyEnemy ? enemy : null;
            var text = CombatSmokeCheck.DisplayCard(card, PileType.Hand).Text;
            Check(!text.Contains('{') && Regex.IsMatch(text, $@"(?<!\d){expected}(?!\d)"), "panel: " + text);
            card.UpdateDynamicVarPreview(CardPreviewMode.Normal, target, card.DynamicVars);
            Check(card.DynamicVars[row.Field].PreviewValue == expected &&
                  (card is not Gu.ShiZhen || card.DynamicVars.Block.PreviewValue == expected), "target preview");
            Values(card, expected, "after inspection");

            Check(card.Pile == state.Hand && card.CanPlayTargeting(target), "unplayable");
            var (cost, stars) = await card.SpendResources();
            Check(cost == row.Cost && state.Energy == 3 - cost, $"paid {cost}");
            var paid = new ResourceInfo { EnergySpent = cost, EnergyValue = cost, StarsSpent = stars, StarValue = stars };
            await card.OnPlayWrapper(ctx, target, false, paid, true).WaitAsync(TimeSpan.FromSeconds(4));

            int burn = card switch { Gu.RongYanZhaLieGu => plus ? 9 : 7, Gu.MuJiaGu => plus ? 7 : 5, _ => 0 };
            if (burn > 0) Check(enemy.GetPower<FenShaoPower>()?.Amount == burn, "opening burn stacks");
            int damage = (row.Field == "Damage" ? expected : 0) + burn;
            int block = row.Field == "Block" || card is Gu.ShiZhen ? expected : 0;
            Check(enemy.MaxHp - enemy.CurrentHp == damage && body.Block == block && state.PlayPile.IsEmpty,
                $"expected {damage}/{block}, got {enemy.MaxHp - enemy.CurrentHp}/{body.Block}");
            Check(body.MaxHp - body.CurrentHp == (card is Gu.LeiGuDunGu ? 1 : 0), "HP cost");
            if (card is Gu.BaiXiangYuanLiGu) Check(body.GetPower<StrengthPower>()?.Amount == 2, "elephant strength");
            if (card is Gu.TuQiangGu) Check(body.GetPower<JiTuPower>()?.Amount == (plus ? 5 : 4), "retention");
            if (card is Gu.JianYingGu) Check(enemy.GetPower<JianHenPower>()?.Amount == (plus ? 5 : 2) &&
                state.Hand.Cards.OfType<Gu.JianYing>().Count() == 1, "sword marks / shadow");
#if MY_GUZHENREN
            if (card is Gu.QingNiuLaoLiGu) Check(card.Type == CardType.Skill && body.GetPower<VigorPower>()?.Amount == expected,
                "Kai ox must stay a Vigor skill");
#else
            if (card is Gu.XueYueGu) Check(enemy.GetPower<XueLiuBuZhiPower>()?.Amount == (plus ? 4 : 3), "bleed");
#endif
            Values(model, initial, "canonical after play");
            Check(player.Deck.Cards.SequenceEqual(deck), "changed deck");
        }
        GD.Print($"[CombatCheck] Parent cards: {ParentMod.Id} {samples.Length} models x 2 levels, including controls; previews, clones, saves and play passed");
    }
}
#endif
