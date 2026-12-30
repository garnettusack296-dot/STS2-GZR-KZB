#if COMBAT_CHECK
using Godot;
using GZR_KZB.Cards;
using GZR_KZB.Powers;
using GZR_KZB.Relics;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.TestSupport;
using MegaCrit.Sts2.Core.ValueProps;
using Strike = MegaCrit.Sts2.Core.Models.Cards.StrikeIronclad;

namespace GZR_KZB.Core;

internal static class SoulArtsSmokeCheck
{
    private static void Check(bool ok, string reason)
    {
        if (!ok) throw new InvalidOperationException("Soul arts: " + reason);
    }

    internal static async Task Run(Player player, CombatState combat)
    {
        var context = new ThrowingPlayerChoiceContext();
        var state = player.PlayerCombatState!;
        var body = player.Creature;
        var enemy = combat.Enemies.Single();
        int Soul() => SoulPower.Current(body);
        int Damage() => enemy.MaxHp - enemy.CurrentHp;
        int Held() => state.Hand.Cards.Count;

        async Task Reset(int souls = 0, int draw = 0)
        {
            await CardPileCmd.RemoveFromCombat(state.AllCards.ToArray(), skipVisuals: true);
            foreach (var unit in new[] { body, enemy })
            {
                foreach (var power in unit.Powers.ToArray())
                    if (unit.Powers.Contains(power)) await PowerCmd.Remove(power);
                if (unit.Block > 0) await CreatureCmd.LoseBlock(context, unit, unit.Block, null);
                if (unit.CurrentHp < unit.MaxHp) await CreatureCmd.SetCurrentHp(unit, unit.MaxHp);
            }
            state.ResetEnergy();
            await SoulPower.Gain(context, body, souls, null);
            for (int i = 0; i < draw; i++)
                await CardPileCmd.Add(combat.CreateCard<Strike>(player), PileType.Draw, skipVisuals: true);
        }

        async Task<T> Play<T>(int cost, bool upgrade = false, int? expectedHit = null) where T : SoulCard
        {
            var card = combat.CreateCard<T>(player);
            if (upgrade) { card.UpgradeInternal(silent: true); card.FinalizeUpgradeInternal(); }
            await CardPileCmd.Add(card, PileType.Hand, skipVisuals: true);
            var target = card.TargetType == TargetType.AnyEnemy ? enemy : null;
            Check(card.Pile == state.Hand && card.CanPlayTargeting(target) && card.IsUpgraded == upgrade &&
                card.Tags.Contains(ExpansionDaoTags.HunDao), $"unplayable, wrong upgrade or tag: {card.Id}");
            if (expectedHit is { } hit)
            {
                var souls = Soul();
                card.UpdateDynamicVarPreview(CardPreviewMode.Normal, null, card.DynamicVars);
                var hand = card.DynamicVars.Damage.PreviewValue;
                card.UpdateDynamicVarPreview(CardPreviewMode.Normal, target, card.DynamicVars);
                var aimed = card.DynamicVars.Damage.PreviewValue;
                Check((int)hand == hit && (int)aimed == hit && Soul() == souls,
                    $"{card.Id} at {souls}: hand/target {hand}/{aimed}, expected {hit}");
            }
            var start = state.Energy;
            var (energy, stars) = await card.SpendResources();
            Check(energy == cost && state.Energy == start - cost, $"{card.Id} paid {energy}, expected {cost}");
            var paid = new ResourceInfo { EnergySpent = energy, EnergyValue = energy, StarsSpent = stars, StarValue = stars };
            await card.OnPlayWrapper(context, target, false, paid, skipCardPileVisuals: true).WaitAsync(TimeSpan.FromSeconds(3));
            Check(card.Pile?.Type != PileType.Play, "stalled " + card.Id);
            return card;
        }

        Check(SoulPower.Threshold(body) == 3 && player.GetRelic<SoulLedger>() == null, "requires a fresh monster combat");
        await Reset(draw: 3);
        var drawPile = PileType.Draw.GetPile(player);
        var top = drawPile.Cards.ToArray();
        var selector = new TestCardSelector();
        selector.PrepareToSelect(new[] { 1 });
        using (CardSelectorStack.SetTestSelector(selector)) await Play<SouHunGu>(1);
        Check(Soul() == 2 && body.Block == 5 && Held() == 1 && top[1].Pile == state.Hand &&
            drawPile.Cards.SequenceEqual(new[] { top[0], top[2] }), "search selection changed draw order");
        await Reset(draw: 1);
        await Play<SouHunGu>(1, true);
        Check(Soul() == 2 && body.Block == 8 && Held() == 1, "search short-pile fallback");

        await Reset();
        await Play<GuiHuoGu>(0);
        Check(Soul() == 2 && Damage() == 4 && Held() == 0, "ghost fire baseline");
        await Play<GuiHuoGu>(0, true, expectedHit: 8);
        Check(Soul() == 4 && Damage() == 12 && Held() == 0, "ghost fire must gain Soul before the hit");
        await Reset();
        await Play<GuiLianGu>(1);
        Check(Damage() == 9 && !enemy.HasPower<VulnerablePower>(), "unpressured ghost face");
        await Reset(3);
        await Play<GuiLianGu>(1, true);
        Check(Damage() == 17 && Soul() == 3 && enemy.GetPower<VulnerablePower>()?.Amount == 1, "ghost face pressure");

        foreach (var upgrade in new[] { false, true })
        {
            await Reset(draw: 1);
            await CreatureCmd.GainBlock(body, 4, ValueProp.Unpowered, null);
            var essence = await Play<LianJingHuaShenGu>(0, upgrade);
            Check(body.CurrentHp == body.MaxHp - 2 && body.Block == 4 && SoulPower.Capacity(body) == 7 &&
                Soul() == (upgrade ? 7 : 5) && essence.Pile?.Type == PileType.Exhaust && Held() == 1, "essence HP payment");
        }
        foreach (int hp in new[] { 1, 2 })
        {
            await Reset(draw: 1);
            await CreatureCmd.SetCurrentHp(body, hp);
            await Play<LianJingHuaShenGu>(0);
            Check(body.CurrentHp == hp && Soul() == 2 && SoulPower.Capacity(body) == 6 && Held() == 1, "unsafe low-HP payment");
        }
        await Reset(2, 4);
        var before = state.Energy;
        var store = await Play<ZangHunChan>(0);
        Check(store.Pile?.Type == PileType.Exhaust && Soul() == 5 && Held() == 1 && state.Energy == before, "toad partial store");
        await Reset(3, 4);
        before = state.Energy;
        var release = await Play<ZangHunChan>(0, true);
        Check(release.Pile?.Type == PileType.Exhaust && Soul() == 0 && Held() == 3 && state.Energy == before + 1 &&
            !enemy.Powers.Any(), "toad release or leaked enemy status");
        GD.Print("[CombatCheck] Soul arts: selection, ghost fire, face, HP safety and both toad branches passed");

        await Reset();
        var coat = await Play<QianHunShouYiGu>(1);
        Check(coat.CanonicalKeywords.Contains(CardKeyword.Retain) && Soul() == 2 && body.Block == 9 &&
            !body.HasPower<BlockNextTurnPower>(), "coat fallback");
        await Reset(6);
        await Play<QianHunShouYiGu>(1, true);
        Check(Soul() == 6 && body.Block == 12 && body.GetPower<BlockNextTurnPower>()?.Amount == 6, "coat pressure");
        await Reset();
        await Play<SheHunGu>(1);
        Check(Soul() == 3 && Damage() == 12 && enemy.GetPower<WeakPower>()?.Amount == 2 &&
            !enemy.HasPower<VulnerablePower>(), "capture counted its own Soul towards pressure");
        await Reset(5);
        await Play<SheHunGu>(1, true, expectedHit: 25);
        Check(Soul() == 6 && Damage() == 25 && enemy.GetPower<WeakPower>()?.Amount == 2 &&
            enemy.GetPower<VulnerablePower>()?.Amount == 2, "capture control or cap");
        await Reset();
        var dragon = await Play<LongHunGu>(1);
        Check(dragon.Tags.Contains(GuZhenRenTags.BianHuaDao) && Damage() == 10 && Soul() == 2 &&
            body.GetPower<BianHuaDaoDaoHenPower>()?.Amount == 1, "dragon first hit or dual tag");
        await Play<LongHunGu>(1, true);
        Check(Damage() == 32 && Soul() == 4, "dragon failed to use existing transformation mark");
        await Play<LongHunGu>(1);
        Check(Damage() == 56 && Soul() == 6, "dragon double-counted mark and pressure");
        await Reset(3);
        await Play<LongHunGu>(1);
        Check(Damage() == 21 && Soul() == 5, "dragon failed without a transformation deck");

        await Reset(draw: 9);
        await Play<LingChiGu>(1);
        var ledger = player.GetRelic<SoulLedger>();
        Check(Damage() == 8 && Soul() == 0 && body.HasPower<SoulRefinePower>() &&
            ledger is { Pending: true, Sessions: 0 }, "lingchi failed to start from zero");
        await Play<LingChiGu>(1, true);
        await Play<JingHunGu>(1);
        Check(Damage() == 20 && Soul() == 3 && body.GetPower<SoulRefinePower>()?.Amount == 1,
            "lingchi and cleanse double-charged a pending session");
        await CombatSmokeCheck.NextPlayerTurn(player, combat);
        Check(Soul() == 6 && SoulPower.Capacity(body) == 7 && !body.HasPower<SoulRefinePower>() &&
            ledger is { Pending: false, Sessions: 1 } && Held() >= 6, "lingchi next-turn settlement");
        GD.Print("[CombatCheck] Soul arts: coat, capture, dragon, lingchi + cleanse settlement; nine paid and upgraded cards passed");
    }
}
#endif
