#if COMBAT_CHECK
using Godot;
using GZR_KZB.Cards;
using GZR_KZB.Powers;
using GZR_KZB.Recipes;
using GZR_KZB.Relics;
using GZR_KZB.Shazhao;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Combat.History.Entries;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Encounters.Mocks;
using MegaCrit.Sts2.Core.Models.Monsters;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.TestSupport;
using Strike = MegaCrit.Sts2.Core.Models.Cards.StrikeIronclad;

namespace GZR_KZB.Core;

internal static class SoulGrowthCheck
{
    internal static async Task Run(Player player, CombatState combat, RunState run)
    {
        var context = new ThrowingPlayerChoiceContext();
        var selector = new TestCardSelector();
        using var choices = CardSelectorStack.SetTestSelector(selector);
        var ledger = await RelicCmd.Obtain<SoulLedger>(player);
        var state = player.PlayerCombatState!;
        var body = player.Creature;
        var enemy = combat.Enemies.Single();
        int Souls() => SoulPower.Current(body);
        int Draws() => CombatManager.Instance.History.Entries.OfType<CardDrawnEntry>().Count();
        CardModel New<T>() where T : CardModel => combat.CreateCard<T>(player);
        void Check(bool ok, string why)
        {
            if (!ok) throw new InvalidOperationException($"Soul growth: {why}; round={combat.RoundNumber}, soul={Souls()}, " +
                $"energy={state.Energy}, block={body.Block}, hand={state.Hand.Cards.Count}, enemy={enemy.CurrentHp}");
        }
        async Task Play(CardModel card, int? cost)
        {
            if (card.Pile != state.Hand) await CardPileCmd.Add(card, PileType.Hand, skipVisuals: true);
            var target = card.TargetType == TargetType.AnyEnemy ? enemy : null;
            Check(card.Pile == state.Hand && card.CanPlayTargeting(target), "cannot play " + card.Id);
            ResourceInfo paid = default;
            if (cost != null)
            {
                var (energy, stars) = await card.SpendResources();
                Check(energy == cost, $"{card.Id} paid {energy}, expected {cost}");
                paid = new ResourceInfo { EnergySpent = energy, EnergyValue = energy, StarsSpent = stars, StarValue = stars };
            }
            await card.OnPlayWrapper(context, target, cost == null, paid, true).WaitAsync(TimeSpan.FromSeconds(4));
        }
        async Task Open(int legacy, int form = 0)
        {
            ledger.Sessions = form == 0 ? 10 : 15;
            ledger.Legacy = legacy;
            ledger.SoulForm = form;
            combat = await CombatSmokeCheck.EnterEncounter<MockMonsterEncounter>(run);
            state = player.PlayerCombatState!;
            enemy = combat.Enemies.Single();
            Check(!ledger.SettledThisCombat && !state.AllCards.OfType<ExtensionShaZhaoCardBase>().Any(), "repeated trial or stale settlement");
            await CardPileCmd.RemoveFromCombat(state.AllCards.ToArray(), skipVisuals: true);
            for (int i = 0; i < 12; i++) await CardPileCmd.Add(New<Strike>(), PileType.Draw, skipVisuals: true);
        }
        // Natural hand draw comes before settlement. Pin the next cards by reference, not just ID.
        async Task Next(params CardModel[] afterDraw)
        {
            foreach (var card in afterDraw.Reverse()) await CardPileCmd.Add(card, PileType.Draw, CardPilePosition.Top, skipVisuals: true);
            for (int i = 0; i < 5; i++) await CardPileCmd.Add(New<Strike>(), PileType.Draw, CardPilePosition.Top, skipVisuals: true);
            await CombatSmokeCheck.NextPlayerTurn(player, combat);
        }

        ledger.Sessions = 6;
        var deck = player.Deck.Cards.ToArray();
        selector.PrepareToSelect(Array.Empty<int>());
        await ledger.AfterPlayerTurnStartLate(context, player);
        Check(!ledger.Inherited && !state.AllCards.OfType<ExtensionShaZhaoCardBase>().Any() &&
            !player.Relics.OfType<ExtensionRecipeRelicBase>().Any(), "deferring awarded a trial or recipe");
        for (int i = 0; i < 7; i++)
        {
            // Fork the unchosen milestone, keeping prior recipes to exercise each remaining option.
            ledger.Inherited = false;
            if (i == 6)
                for (int n = state.Hand.Cards.Count; n < CardPile.MaxCardsInHand; n++)
                    await CardPileCmd.Add(New<Strike>(), PileType.Hand, skipVisuals: true);
            selector.PrepareToSelect(new[] { 0 });
            await ledger.AfterPlayerTurnStartLate(context, player);
            await ledger.AfterPlayerTurnStartLate(context, player);
            var trial = state.AllCards.OfType<ExtensionShaZhaoCardBase>().Single();
            var recipes = player.Relics.OfType<ExtensionRecipeRelicBase>().ToArray();
            var recipe = recipes.Single(r => r.RewardCard.Id == trial.Id);
            Check(ledger.Inherited && recipes.Length == i + 1 && !recipe.IsCrafted && trial.DeckVersion == null && !trial.IsUpgraded &&
                trial.Keywords.Contains(CardKeyword.Exhaust) && trial.EnergyCost.GetResolved() == recipe.RewardCard.EnergyCost.Canonical &&
                (i == 6 ? state.DrawPile.Cards.First() == trial : trial.Pile == state.Hand) && player.Deck.Cards.SequenceEqual(deck),
                "trial ownership, destination or cost: " + trial.Id);
            await CardPileCmd.RemoveFromCombat(new[] { trial }, skipVisuals: true);
        }
        GD.Print("[CombatCheck] Soul growth: deferred, seven distinct uncrafted trials, full hand -> draw top, no duplicate");

        // Reach 10 during play, not from a prefabricated ten-point save. Choose
        // Qin after settling and receive the lesson before control returns.
        ledger.Sessions = 9;
        combat = await CombatSmokeCheck.EnterEncounter<MockMonsterEncounter>(run);
        state = player.PlayerCombatState!;
        enemy = combat.Enemies.Single();
        await CardPileCmd.RemoveFromCombat(state.AllCards.ToArray(), skipVisuals: true);
        var firstLesson = New<JinZhongZhaoGu>();
        var secondBell = New<JinZhongZhaoGu>();
        await Play(New<JingHunGu>(), 1);
        selector.PrepareToSelect(new[] { 2 });
        await Next(New<Strike>(), firstLesson, secondBell);
        Check(ledger.Sessions == 10 && ledger.Legacy == 3 && firstLesson.Pile == state.Hand &&
            firstLesson.EnergyCost.GetResolved() == 1 && secondBell.Pile == state.DrawPile,
            "lesson missed the turn that unlocked Qin");
        await ledger.AfterPlayerTurnStartLate(context, player);
        Check(secondBell.Pile == state.DrawPile, "duplicate lesson on the choice turn");
        GD.Print("[CombatCheck] Soul growth: 9 -> 10, immediate first lesson and one remaining Bell passed");

        await Open(1);
        var cleanse = New<JingHunGu>();
        var preview = cleanse.HoverTips.OfType<HoverTip>().Single(t => t.Id.Contains("GZR_KZB_CANON_SOUL.title")).Description;
        Check(preview.Contains("4/7") && preview.Contains("4/3") && preview.Contains("失去魂压") && Souls() == 4,
            "incorrect pre-payment warning: " + preview);
        await Play(cleanse, 1);
        var sword = New<CangFengGu>();
        var lower = New<CangFengGu>();
        var skip = New<ShaXinGu>();
        await Next(New<Strike>(), skip, sword, lower);
        Check(ledger.Sessions == 11 && sword.Pile == state.Hand && sword.EnergyCost.GetResolved() == 0 &&
            state.DrawPile.Cards.Take(2).SequenceEqual(new[] { skip, lower }), "sword order or discount");
        await Play(cleanse, 1);
        await Next(New<Strike>());
        Check(ledger.Sessions == 11 && sword.Pile == state.Hand && sword.EnergyCost.GetResolved() == 1 &&
            state.DrawPile.Cards.First() == skip && lower.Pile == state.DrawPile, "retained discount or repeated lesson");
        await Open(2);
        await Play(New<JingHunGu>(), 1);
        var wisdom = New<BaiShaGu>();
        await Next(wisdom, New<Strike>());
        Check(wisdom.Pile == state.Hand && wisdom.EnergyCost.GetResolved() == 1, "wisdom must precede the extra draw");
        await Open(3);
        await Play(New<JingHunGu>(), 1);
        int draws = Draws();
        await Next();
        Check(Draws() == draws + 7 && state.Hand.Cards.Count == 7, "missing metal must draw 5 + 2");

        await Open(3, 1);
        await Play(New<JingHunGu>(), 1);
        Check(Souls() == 2 && ledger.Pending && SoulPower.Pressure(body) && body.Block == 16 && state.Hand.Cards.Count == 1,
            "locked Soul, pressure or first human guard");
        foreach (var power in new PowerModel[] {body.GetPower<SoulPower>()!, body.GetPower<SoulRefinePower>()!})
        {
            var tip = power.HoverTips.OfType<HoverTip>().First().Description;
            Check(tip.Contains("2/8") && tip.Contains("5/3") && tip.Contains("暂扣") && tip.Contains("40%") && !tip.Contains('{'),
                "sealed amount missing in power tooltip: " + tip);
        }
        Check(await SoulPower.Spend(context, body, 2) && !body.HasPower<SoulPower>() && SoulPower.Pressure(body) &&
            SoulPower.CrushPercent(body) == 0 && CanonTips.Meter(body).Contains("3/3"), "Human Soul lost pressure at zero free Soul");
        var fire = New<GuiHuoGu>();
        await CardPileCmd.Add(fire, PileType.Hand, skipVisuals: true);
        fire.UpdateDynamicVarPreview(CardPreviewMode.Normal, enemy, fire.DynamicVars);
        Check((int)fire.DynamicVars.Damage.PreviewValue == 5 && Souls() == 0 && ledger.Pending,
            "the seal must preview +40% after Ghost Fire gains two Soul");
        var beforeFire = enemy.CurrentHp;
        await Play(fire, 0);
        Check(beforeFire - enemy.CurrentHp == 5 && Souls() == 2 && ledger.Pending,
            "restoring free Soul lost or doubled the seal multiplier");
        await Play(New<HunYa>(), 1);
        Check(body.Block == 28 && enemy.GetPower<WeakPower>()?.Amount == 2 && state.Hand.Cards.Count == 1, "locked Soul added to guard or missed Weak");
        var beforeArmy = enemy.CurrentHp;
        await Play(New<BaiBaShiNu>(), 2);
        Check(beforeArmy - enemy.CurrentHp == 23 && enemy.GetPower<VulnerablePower>()?.Amount == 2 && Souls() == 2,
            "army missed locked pressure or applied +40% twice");
        await Play(New<ZangHunChan>(), 0);
        Check(ledger.Pending && body.HasPower<SoulRefinePower>() && Souls() == 5 && state.Energy == 0,
            "toad must store 3 at 2 spendable Soul, not release the 3 held by refinement");
        var needle = New<JinZhenGu>();
        var bell = New<JinZhongZhaoGu>();
        await Next(needle, bell);
        Check(ledger.Sessions == 15 && ledger.SettledThisCombat && Souls() == 8 && needle.Pile == state.Hand && bell.Pile == state.Hand &&
            needle.EnergyCost.GetResolved() == 0 && bell.EnergyCost.GetResolved() == 2, "capped Qin lesson drew first or discounted both");
        enemy = await CreatureCmd.Add<BigDummy>(combat);
        int hp = enemy.CurrentHp, block = body.Block;
        await Play(New<GuiLianGu>(), 1);
        Check(hp - enemy.CurrentHp == 28 && enemy.HasPower<VulnerablePower>() && body.Block == block + 8, "pressured face or human reset");
        await Play(needle, 0);
        await Play(bell, 2);
        Check(hp - enemy.CurrentHp == 52 && body.Block == block + 44 && state.Energy == 0 && needle.EnergyCost.GetResolved() == 1,
            $"Qin: face + needle dealt {hp - enemy.CurrentHp}, guard {body.Block - block}");
        GD.Print($"[CombatCheck] Soul growth: sword retained, wisdom 2->1, fallback 5+2, Qin 1+0+2 dealt {hp - enemy.CurrentHp}, guard {body.Block - block}");

        await Open(3, 2);
        var other = await CreatureCmd.Add<BigDummy>(combat);
        hp = other.CurrentHp;
        await Play(New<Strike>(), 1);
        await Play(New<ZangHunChan>(), 0);
        Check(Souls() == 2 && other.CurrentHp == hp - 16, "toad burn after attack");
        await Play(New<RanHunBaoYun>(), 0);
        await Play(New<DanShiGu>(), 0);
        await Next();
        Check(Souls() == 4 && other.CurrentHp == hp - 16, "second manual or automatic burn after toad");
        await Play(New<JingHunGu>(), 1);
        var howl = New<HunXiaoGu>();
        selector.PrepareToSelect(Array.Empty<int>());
        await Play(howl, 1);
        Check(Souls() == 1 && ledger.Pending && other.CurrentHp == hp - 23, "locking or declining counted as a burn");
        selector.PrepareToSelect(new[] { 0 });
        await Play(howl, 1);
        Check(Souls() == 1 && !ledger.Pending && other.CurrentHp == hp - 56, "broken seal must deal 17 + 16");
        await Open(3, 2);
        hp = enemy.CurrentHp;
        await Play(New<ZangHunChan>(), null);
        var replay = New<ZangHunChan>();
        replay.BaseReplayCount = 1;
        await Play(replay, 0); // store at 2 -> 5, then burn on replay only
        Check(Souls() == 2 && enemy.CurrentHp == hp, "autoplay or replay triggered pursuit");
        await Play(New<HunShouLingGu>(), 1);
        Check(Souls() == 0 && body.GetPower<SoulBeastPower>()?.Amount == 3 && enemy.CurrentHp == hp - 16, "two-Soul order");
        GD.Print("[CombatCheck] Soul growth: toad, no duplicate, reserved vs broken seal, autoplay, replay and paid extra beast passed");
    }
}
#endif
