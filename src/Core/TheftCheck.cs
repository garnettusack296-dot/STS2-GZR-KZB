#if COMBAT_CHECK
using Godot;
using GZR_KZB.Cards;
using GZR_KZB.Powers;
using GZR_KZB.Shazhao;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Encounters.Mocks;
using MegaCrit.Sts2.Core.Models.Monsters;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.MonsterMoves.MonsterMoveStateMachine;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.ValueProps;

namespace GZR_KZB.Core;

internal static class TheftCheck
{
    private static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException("Theft: " + message);
    }

    internal static async Task Run(Player player, CombatState combat, RunState run)
    {
        var deck = player.Deck.Cards.ToArray();
        var stolen = player.Character.CardPool.AllCards.OfType<StolenMove>().ToArray();
        Check(stolen.Length == 3 && stolen.All(c => !c.CanBeGeneratedByModifiers && !c.IsAllowedInBlitz &&
            !c.IsUpgradable && c.Rarity == CardRarity.Token && c.Keywords.Contains(CardKeyword.Exhaust) &&
            c.Keywords.Contains(CardKeyword.Ethereal)), "token identities or keywords");
        Check(!CardFactory.FilterForCombat(stolen).Any() &&
            !CardCreationOptions.ForRoom(player, RoomType.Monster).GetPossibleCards(player).OfType<StolenMove>().Any(), "reward leak");
        var options = CardCreationOptions.ForNonCombatWithUniformOdds([player.Character.CardPool], c => c is StolenMove or WuXiangShou);
        Check(CardFactory.CreateForReward(player, 3, options).Single().Card is WuXiangShou, "uniform reward leak");
        var all = ModelDb.AllCards.Where(c => c.GetType().Assembly == typeof(Entry).Assembly && c.Tags.Contains(GuZhenRenTags.TouDao)).ToArray();
        Check(all.Count(MainDaoResonanceSystem.IsStandardDroppableCard) == 11, "ordinary card count");
        foreach (var model in all)
        {
            var card = model.ToMutable();
            for (var rank = 0; rank <= card.MaxUpgradeLevel; rank++)
            {
                if (rank > 0) { card.UpgradeInternal(silent: true); card.FinalizeUpgradeInternal(); }
                var (title, text) = CombatSmokeCheck.DisplayCard(card, PileType.None);
                Check(!string.IsNullOrWhiteSpace(title) && !string.IsNullOrWhiteSpace(text) && !text.Contains('{') &&
                    !text.Contains("GZR_KZB_") && card.Portrait.GetWidth() > 0, $"{card.Id} +{rank}: {text}");
                if (card is QieXiGu or StartDust or WuXiangShou or DaDaoXianGu or ImmortalGhostHand)
                    Check(card.HoverTips.OfType<HoverTip>().Any(t => t.Id.Contains("GZR_KZB_CANON_SNATCH.title") &&
                          !t.Description.Contains('{')), "missing Snatch explanation " + card.Id);
            }
        }
        Check(ModelDb.Power<SnatchedHitPower>().Icon?.GetWidth() == 88 && ModelDb.Power<ThiefDenPower>().Icon?.GetWidth() == 88, "icons");
        GD.Print("[CombatCheck] Theft: 11 regular cards, 3 exclusive tokens, real panels, hover tips and icons passed");
        await Hands(player, combat);
        var next = await CombatSmokeCheck.EnterEncounter<MockMonsterEncounter>(run);
        Check(!player.PlayerCombatState!.AllCards.Any(c => c is StolenMove) && !player.Creature.HasPower<ThiefDenPower>() &&
            !player.Creature.HasPower<StrengthPower>() && deck.SequenceEqual(player.Deck.Cards), "carryover to next combat or deck");
        await SnatchedHitCheck.Run(player, next);
        await StealLifeCheck.Run(player, run);
    }

    private static async Task Hands(Player player, CombatState combat)
    {
        var ctx = new ThrowingPlayerChoiceContext();
        var body = player.Creature;
        var enemy = combat.Enemies.Single();
        var monster = enemy.Monster!;
        var original = monster.NextMove;
        var state = player.PlayerCombatState!;
        var hand = state.Hand;
        int Strength(Creature unit) => unit.GetPowerAmount<StrengthPower>();
        void Intent(params AbstractIntent[] intents) => monster.SetMoveImmediate(
            new MoveState("THEFT_PROBE", _ => Task.CompletedTask, intents), forceTransition: true);

        async Task<T> Put<T>(PileType pile = PileType.Hand) where T : CardModel
        {
            var c = combat.CreateCard<T>(player);
            await CardPileCmd.Add(c, pile, skipVisuals: true);
            Check(c.Pile?.Type == pile, $"failed to place {c.Id}");
            return c;
        }
        async Task Reset(int draws = 0)
        {
            monster.SetMoveImmediate(original, forceTransition: true);
            await CardPileCmd.RemoveFromCombat(state.AllCards.ToArray(), skipVisuals: true);
            foreach (var unit in new[] { body, enemy })
            {
                foreach (var power in unit.Powers.ToArray())
                    if (unit.Powers.Contains(power)) await PowerCmd.Remove(power);
                if (unit.Block > 0) await CreatureCmd.LoseBlock(ctx, unit, unit.Block, null);
                if (unit.CurrentHp < unit.MaxHp) await CreatureCmd.SetCurrentHp(unit, unit.MaxHp);
            }
            state.ResetEnergy();
            for (var i = 0; i < draws; i++) await Put<StartStoneSkin>(PileType.Draw);
        }
        async Task Use(CardModel c, int cost, Creature? victim = null)
        {
            var target = c.TargetType == TargetType.AnyEnemy ? victim ?? enemy : null;
            Check(c.Pile == hand && c.CanPlayTargeting(target), "unplayable " + c.Id);
            var (energy, stars) = await c.SpendResources();
            Check(energy == cost, $"{c.Id}: paid {energy} wanted {cost}");
            var paid = new ResourceInfo {EnergySpent=energy, EnergyValue=energy, StarsSpent=stars, StarValue=stars};
            await c.OnPlayWrapper(ctx, target, false, paid, true).WaitAsync(TimeSpan.FromSeconds(4));
            Check(c.Pile != state.PlayPile && (c is not StolenMove || c.Pile == state.ExhaustPile), "wrong destination " + c.Id);
        }
        async Task Play<T>(int cost = 1) where T : CardModel => await Use(await Put<T>(), cost);

        await Reset(10);
        await Play<StartPurse>();
        Check(Strength(enemy) == -1 && Strength(body) == 1 && body.Block == 0, "empty pockets must give temporary Strength");
        await CombatSmokeCheck.NextPlayerTurn(player, combat);
        Check(Strength(enemy) == 0 && Strength(body) == 0, "temporary theft leaked across turns");
        await Reset(4);
        await Play<DaDaoGuiShou>();
        Check(Strength(enemy) == -1 && Strength(body) == 1 && enemy.MaxHp - enemy.CurrentHp == 16 && body.Block == 0,
            "unguarded fragment must deal 9+7, steal one Strength and grant no Block");
        await Play<DaoQuXianGu>();
        Check(Strength(enemy) == -3 && Strength(body) == 3 && hand.Cards.Count == 2, "stealing below zero");
        Intent(new BuffIntent());
        await Play<QieXiGu>();
        Check(state.Energy == 1 && hand.Cards.OfType<StolenEdge>().Count() == 1, "pre-existing negative Strength refund");
        await Reset();
        await PowerCmd.Apply<ArtifactPower>(ctx, enemy, 1, enemy, null);
        await Play<DaDaoGuiShou>();
        Check(Strength(body) == 0 && Strength(enemy) == 0 && !enemy.HasPower<ArtifactPower>(), "Artifact minted Strength");
        await Reset();
        Intent(new DefendIntent());
        await CreatureCmd.GainBlock(enemy, 3, ValueProp.Unpowered, null);
        await Play<ImmortalGhostHand>();
        Check(body.Block == 3 && enemy.Block == 0 && Strength(body) == 3 && Strength(enemy) == -3,
            "finisher: partial Block or zero Strength");
        await Use(hand.Cards.OfType<StolenGuard>().Single(), 0);
        Check(body.Block == 10 && enemy.MaxHp - enemy.CurrentHp == 5, "only the empty guard should deal bonus damage");
        GD.Print("[CombatCheck] Theft: 0 -> -1 -> -3, real +3, Artifact, expiry, partial and empty Block passed");

        await Reset(12);
        var multi = new MultiAttackIntent(6, 3);
        Intent(new DefendIntent(), multi);
        var other = await CreatureCmd.Add<BigDummy>(combat);
        await Play<WuXiangShou>();
        var strike = hand.Cards.OfType<StolenStrike>().Single();
        Check(multi.GetTotalDamage([body], enemy) == 12 && strike.DynamicVars.Damage.IntValue == 6 &&
              enemy.MaxHp - enemy.CurrentHp == 8, "ordinary Formless Hand or mixed intent");
        await Play<StartExploit>();
        await Play<StartHide>();
        Check(enemy.MaxHp - enemy.CurrentHp == 19 && body.Block == 10 && state.Energy == 0, "held move setup");
        var hp = other.CurrentHp;
        await Use(strike, 0, other);
        Check(hp - other.CurrentHp == 6 && multi.GetTotalDamage([body], other) == 18, "redirected riposte");
        state.ResetEnergy();
        await Play<ShenBuZhi>();
        Check(strike.Pile == hand && state.AllCards.OfType<StolenStrike>().Count() == 1, "must recover the same move");
        await Play<GuiBuJue>(0);
        Check(enemy.HasPower<WeakPower>(), "holding did not enable Ghostly Concealment");
        await Play<JianMianBuXiangShi>();
        Check(hand.Cards.Count == 2 && enemy.HasPower<VulnerablePower>(), "held move did not draw");
        GD.Print("[CombatCheck] Theft: without Vital, 6x3 -> 6x2; 6 redirected, held bonuses 11/10; recovered original");

        await Reset(10);
        var single = new SingleAttackIntent(30);
        Intent(single);
        await Play<QieXiGu>();
        var counter = hand.Cards.OfType<StolenStrike>().Single();
        Check(state.Energy == 2 && Strength(enemy) == -2 && single.GetTotalDamage([body], enemy) == 28 &&
            counter.DynamicVars.Damage.IntValue == 12, "single-hit cap, timing or self-refund");
        var panel = CombatSmokeCheck.DisplayCard(counter, PileType.Hand).Text;
        Check(panel.Contains("12") && !panel.Contains('{'), "snapshot label " + panel);
        await Play<StartDust>(0);
        Check(Strength(enemy) == -4 && enemy.HasPower<WeakPower>() && counter.DynamicVars.Damage.IntValue == 12,
            "later debuffs changed an existing riposte");
        monster.SetMoveImmediate(original, forceTransition: true);
        await CombatSmokeCheck.NextPlayerTurn(player, combat);
        Check(Strength(enemy) == 0 && counter.Pile == state.ExhaustPile, "single attack or Ethereal expiry");
        await Reset();
        Intent(new SingleAttackIntent(1));
        var repeated = await Put<WuXiangShou>();
        repeated.BaseReplayCount = 1;
        await Use(repeated, 1);
        Check(hand.Cards.OfType<StolenStrike>().Single().DynamicVars.Damage.IntValue == 4 && Strength(enemy) == -2,
            "minimum riposte, duplicate steal or repeat");
        GD.Print("[CombatCheck] Theft: 30 -> 28, riposte 12; low hit floor 4, Ethereal, replay and expiry passed");

        await Reset(14);
        await Play<ZeiChao>(2);
        var edge = hand.Cards.OfType<StolenEdge>().Single();
        await Use(edge, 0);
        Check(Strength(body) == 2 && state.Energy == 2 && hand.Cards.Count == 2, "Den starter or double draw");
        Intent(new DefendIntent());
        await Play<WuXiangShou>();
        await CreatureCmd.GainBlock(enemy, 8, ValueProp.Unpowered, null);
        await Use(hand.Cards.OfType<StolenGuard>().Single(), 0);
        Check(enemy.Block == 3 && body.Block == 26 && state.Energy == 1 && hand.Cards.Count == 2, "guard or repeated Den");
        monster.SetMoveImmediate(original, forceTransition: true);
        await CombatSmokeCheck.NextPlayerTurn(player, combat);
        Check(Strength(body) == 0, "Edge failed to expire");
        Intent(new BuffIntent());
        await Play<StartDust>(0);
        await Use(hand.Cards.OfType<StolenEdge>().Single(), 0);
        Check(state.Energy == 4 && hand.Cards.Count == 7, "Den did not refresh");
        monster.SetMoveImmediate(original, forceTransition: true);
        GD.Print("[CombatCheck] Theft: Den, defend, buff, two uses in one round and refresh passed");
    }
}
#endif
