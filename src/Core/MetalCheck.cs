#if COMBAT_CHECK
using Godot;
using GZR_KZB.Cards;
using GZR_KZB.Shazhao;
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

namespace GZR_KZB.Core;

internal static class MetalCheck
{
    internal static async Task Run(Player player, CombatState combat, RunState run)
    {
        var ctx = new ThrowingPlayerChoiceContext();
        var body = player.Creature;
        var state = player.PlayerCombatState!;
        var enemy = combat.Enemies.Single();
        int Loss() => enemy.MaxHp - enemy.CurrentHp;
        int Blades() => state.AllCards.OfType<ArmorBladeToken>().Count();
        void Check(bool ok, string reason)
        {
            if (!ok) throw new InvalidOperationException($"Metal: {reason}; round={combat.RoundNumber}, energy={state.Energy}, " +
                $"block={body.Block}, enemy block={enemy.Block}, HP lost={Loss()}, blades={Blades()}");
        }
        async Task Deal(int draws = 0, bool first = false)
        {
            if (!first)
            {
                combat = await CombatSmokeCheck.EnterEncounter<MockMonsterEncounter>(run);
                body = player.Creature;
                state = player.PlayerCombatState!;
                enemy = combat.Enemies.Single();
            }
            Check(Blades() == 0 && !body.HasPower<JinDaoDaoHenPower>() && body.Block == 0 && state.Energy == 3, "carryover");
            await CardPileCmd.RemoveFromCombat(state.AllCards.ToArray(), skipVisuals: true);
            for (var i = 0; i < draws; i++)
                await CardPileCmd.Add(combat.CreateCard<StartStoneSkin>(player), PileType.Draw, skipVisuals: true);
        }
        static Task Guard(Creature unit, int amount) => CreatureCmd.GainBlock(unit, amount, ValueProp.Unpowered, null);
        void Hits(CardModel card, Creature target, params int[] expected)
        {
            var actual = CombatManager.Instance.History.Entries.OfType<DamageReceivedEntry>()
                .Where(e => e.CardSource == card && e.Receiver == target).Select(e => e.Result.TotalDamage).ToArray();
            Check(actual.SequenceEqual(expected), $"{card.Id}: expected [{string.Join(',', expected)}], got [{string.Join(',', actual)}]");
        }
        async Task Use(CardModel card, int? cost, params int[] hits)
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
            await card.OnPlayWrapper(ctx, target, cost == null, paid, true).WaitAsync(TimeSpan.FromSeconds(4));
            Check(state.PlayPile.IsEmpty && (card is not ArmorBladeToken || card.Pile == state.ExhaustPile), "pile " + card.Id);
            Hits(card, enemy, hits);
        }
        Task Play<T>(int? cost, params int[] hits) where T : CardModel => Use(combat.CreateCard<T>(player), cost, hits);
        ArmorBladeToken Blade(int spend, int damage, bool plus = false)
        {
            var hand = state.Hand.Cards.OfType<ArmorBladeToken>().ToArray();
            Check(hand.Length == 1 && hand[0].IsUpgraded == plus, $"expected one blade, upgraded={plus}");
            var panel = CombatSmokeCheck.DisplayCard(hand[0], PileType.Hand).Text;
            // Match the live spend and hit on either side of the printed cap; a loose Contains
            // would accept a stale preview just because the rules also mention 4 or 10.
            Check(System.Text.RegularExpressions.Regex.IsMatch(panel, $@"(?<!\d){spend}\D+10\D+{damage}(?!\d)") &&
                !panel.Contains('{'), "panel: " + panel);
            return hand[0];
        }

        // Check raw hits AND HP: shaving Block after the attack would leave the wrong HP.
        await Deal(10, first: true);
        await Guard(enemy, 6);
        await Play<TieShouGu>(1, 8);
        Check(body.Block == 7 && Loss() == 6 && enemy.Block == 0, "Iron Hand without Vital");
        var blade = Blade(3, 10);
        await Guard(enemy, 4);
        await Use(blade, 0, 10);
        Check(body.Block == 4 && Loss() == 15 && enemy.Block == 0, "odd Block or wrong shave order");
        await Play<StartLining>(0);
        Check(body.Block == 8 && Blades() == 1 && blade.Pile == state.ExhaustPile, "replaced a spent blade");
        await CombatSmokeCheck.NextPlayerTurn(player, combat);
        await Play<TongPiGu>(0);
        var unused = Blade(2, 8);
        Check(body.Block == 5 && body.GetPower<DexterityPower>()?.Amount == 1 && unused != blade, "Copper or turn reset");
        // Observe after Ethereal, before the enemy acts or next turn clears Block.
        var defended = -1;
        void Observe(CombatState s) { if (s == combat && s.CurrentSide != CombatSide.Player) defended = body.Block; }
        CombatManager.Instance.TurnStarted += Observe;
        try { await CombatSmokeCheck.NextPlayerTurn(player, combat); }
        finally { CombatManager.Instance.TurnStarted -= Observe; }
        Check(unused.Pile == state.ExhaustPile && defended == 5, $"unused blade, enemy turn Block={defended}");
        GD.Print("[CombatCheck] Metal: Iron Hand 7 -> 4, shave before damage, no replacement, reset and Ethereal passed");

        await Deal(3);
        await Play<JinLvYiGu>(2);
        blade = Blade(10, 24);
        Check(body.Block == 20 && body.GetPower<JinDaoDaoHenPower>()?.Amount == 2, "Golden Coat");
        await Play<YanChiGu>(1);
        Check(body.Block == 29 && state.Hand.Cards.OfType<StartStoneSkin>().Count() == 2 &&
            Blade(10, 34, true) == blade && Blades() == 1, "Wing draw or in-place upgrade");
        await Guard(enemy, 10);
        await Use(blade, 0, 34);
        Check(state.Energy == 0 && body.Block == 19 && enemy.Block == 0 && Loss() == 34, "heavy armor cap");
        GD.Print("[CombatCheck] Metal: 2+1+0 Energy, 20 -> 29 Block, 24 -> 34 panel, shaved 10 and kept 19");

        await Deal();
        await Play<DianJinGu>(1, 12);
        await Guard(enemy, 2);
        await Use(Blade(0, 4), 0, 4);
        Check(body.Block == 0 && Loss() == 14 && body.GetPower<JinDaoDaoHenPower>()?.Amount == 1, "bare blade shaved Block");

        await Deal();
        var lining = combat.CreateCard<StartLining>(player);
        await CardPileCmd.Add(lining, PileType.Hand, skipVisuals: true);
        await Play<StartLining>(null);
        await Use(lining.CreateClone(), 0);
        Check(body.Block == 8 && Blades() == 0, "auto or clone forged");
        lining.BaseReplayCount = 1;
        await Use(lining, 0);
        blade = Blade(8, 20);
        await Guard(enemy, 2);
        await Use(blade.CreateClone(), 0, 4);
        await Guard(enemy, 2);
        await Use(blade, null, 4);
        Check(body.Block == 16 && Loss() == 4, "auto or clone spent armor or shaved Block");

        await Deal();
        await Play<JinGangGu>(1);
        blade = Blade(5, 14);
        blade.BaseReplayCount = 1;
        await PowerCmd.Apply<StrengthPower>(ctx, body, 2, body, null);
        Check(Blade(5, 16) == blade && body.Block == 10, "preview spent armor or missed Strength");
        await Use(blade, 0, 16, 6);
        Check(body.Block == 5 && Loss() == 22, "unshielded target, Strength or replay charged twice");
        GD.Print("[CombatCheck] Metal: no Block, no enemy Block, autoplay, clones and replay with Strength passed");

        foreach (var (block, hit, loss) in new[] { (7, 21, 9), (8, 35, 33) })
        {
            await Deal();
            await Guard(body, block);
            await Guard(enemy, 12);
            await Play<JinLongGu>(2, hit);
            Check(body.Block == block && Loss() == loss, "Dragon threshold");
        }
        await Deal();
        var other = await CreatureCmd.Add<BigDummy>(combat);
        var hp = other.CurrentHp;
        await Guard(body, 8);
        await Guard(enemy, 8);
        await Guard(other, 11);
        var rain = combat.CreateCard<JinDingNiuMao>(player);
        await Use(rain, 2, 6, 6, 6, 6, 6);
        Hits(rain, other, 6, 6, 6, 6, 6);
        Check(Loss() == 28 && hp - other.CurrentHp == 25, "shave six from each enemy before the flurry");

        await Deal();
        await Play<StartAssay>(1, 7);
        await Guard(enemy, 5);
        await Play<StartAssay>(1, 9);
        await Guard(body, 15);
        await Play<StartRivet>(1, 11);
        Check(Loss() == 26, "Assay or heavy Rivet");
        GD.Print("[CombatCheck] Metal: Dragon at 7/8, two armored targets, Assay and Rivet passed");

        await Deal();
        await Play<StartLining>(0);
        blade = Blade(2, 8);
        await Play<StartIronSkin>(1);
        Check(Blade(6, 16) == blade && body.Block == 12, "generic Block should change the preview without reforging");
        await CreatureCmd.LoseBlock(ctx, body, 11, null);
        Check(Blade(0, 4) == blade && body.Block == 1, "one Block must round down, not up");
        await Use(blade, 0, 4);
        Check(body.Block == 1, "last Block was spent");

        await Deal();
        await PowerCmd.Apply<JinDaoDaoHenPower>(ctx, body, 1, body, null);
        await Play<JinZhongZhaoGu>(2);
        blade = Blade(10, 24);
        Check(body.Block == 36 && Blades() == 1 && !blade.IsUpgraded, "two guards on Bell must only forge once");
        await Guard(enemy, 5);
        await Play<JinZhenGu>(1, 4, 4, 4, 4);
        Check(Loss() == 14 && enemy.Block == 0 && body.Block == 36 && body.GetPower<PlatingPower>()?.Amount == 1,
            "Needle must sunder only once and must not consume plating");
        GD.Print("[CombatCheck] Metal: live Block 4/12/1, double guard single forge, Needle 3 then 4x4 and Plating passed");
    }
}
#endif
