#if COMBAT_CHECK
using Godot;
using GuZhenRen.Characters;
using GZR_KZB.Cards;
using GZR_KZB.Powers;
using GZR_KZB.Recipes;
using GZR_KZB.Shazhao;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Commands.Builders;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Acts;
using MegaCrit.Sts2.Core.Models.Encounters.Mocks;
using MegaCrit.Sts2.Core.Multiplayer;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.TestSupport;
using MegaCrit.Sts2.Core.Unlocks;
using MegaCrit.Sts2.Core.ValueProps;

namespace GZR_KZB.Core;

internal static class CombatSmokeCheck
{
    // TestMode skips VFX. Check the real resource before the engine would play it.
    private static readonly HashSet<string> Missing = [];

    private static void ValidateHit(AttackCommand __instance)
    {
        if (__instance.HitVfx is not { } fx) return;
        var path = SceneHelper.GetScenePath(fx);
        if (ResourceLoader.Exists(path, "PackedScene") && ResourceLoader.Load<PackedScene>(path)?.CanInstantiate() == true) return;
        GD.Print($"[CombatCheck] missing hit: {__instance.ModelSource?.Id} {path}");
        Missing.Add(path);
    }

    internal static bool Schedule()
    {
        var filter = System.Environment.GetEnvironmentVariable("GZR_KZB_CHECK_COMBAT");
        if (string.IsNullOrEmpty(filter) || !OS.HasFeature("windows") ||
            DisplayServer.GetName() != "headless" || Engine.GetMainLoop() is not SceneTree tree) return false;
        GD.Print("[CombatCheck] scheduled");
        tree.CreateTimer(2).Timeout += async () =>
        {
            try
            {
                if (RunManager.Instance.IsInProgress) throw new InvalidOperationException("Active run");
                new Harmony("GZR_KZB.Test").Patch(AccessTools.Method(typeof(AttackCommand), nameof(AttackCommand.Execute)),
                    prefix: new HarmonyMethod(typeof(CombatSmokeCheck), nameof(ValidateHit)));
                // The game's test backend forbids live menu/UI subscriptions in this disposable process.
                AccessTools.Field(typeof(CombatStateTracker), "CombatStateChanged").SetValue(CombatManager.Instance.StateTracker, null);
                TestMode.IsOn = true;
                await Check(filter);
                GD.Print("[CombatCheck] PASS");
            }
            catch (Exception ex) { GD.Print($"[CombatCheck] FAIL: {ex}"); }
            finally { TestMode.IsOn = false; tree.Quit(); }
        };
        return true;
    }

    private static async Task Check(string filter)
    {
        GD.Print("[CombatCheck] player");
        var player = Player.CreateForNewRun<FangYuanCharacter>(UnlockState.all, 1);
        MegaCrit.Sts2.Core.Context.LocalContext.NetId = player.NetId;
        var run = RunState.CreateForTest([player], [ModelDb.Act<Overgrowth>()], seed: "SPRING");
        var manager = RunManager.Instance;
        GD.Print("[CombatCheck] set up");
        manager.SetUpTest(run, new NetSingleplayerGameService(), shouldSave: false);
        GD.Print("[CombatCheck] room");
        var room = new CombatRoom(ModelDb.Encounter<MockMonsterEncounter>().ToMutable(), run);
        await manager.EnterRoom(room).WaitAsync(TimeSpan.FromSeconds(4));
        var combat = room.CombatState;
        for (var i = 0; i < 80 && (!CombatManager.Instance.IsInProgress || CombatManager.Instance.PlayerActionsDisabled); i++)
            await Task.Delay(25);
        var target = combat.Enemies.First();
        if (!CombatManager.Instance.IsInProgress) throw new InvalidOperationException("No combat");
        var cards = ModelDb.AllCards.OfType<ExtensionShaZhaoCardBase>()
            .Where(c => c.Type == CardType.Attack && (filter == "all" || c.GetType().Name == filter))
            .OrderByDescending(c => c is ChunJian).ToList();
        if (cards.Count != (filter == "all" ? 11 : 1)) throw new InvalidOperationException($"Attack count: {cards.Count}");
        var blocked = false;
        var context = new ThrowingPlayerChoiceContext();
        if (filter == "all")
        {
            var owner = player.Creature;
            var shield = await PowerCmd.Apply<HouHuanShieldPower>(context, owner, 1, owner, null);
            for (var i = 0; i < 8; i++) shield!.ModifyDamageMultiplicative(owner, 10, ValueProp.Move, target, null, null);
            var health = owner.CurrentHp;
            await CreatureCmd.Damage(context, owner, 10, ValueProp.Move, target);
            await shield!.AfterSideTurnStart(CombatSide.Player, [owner], combat);
            var self = owner.Powers.OfType<HouHuanSelfDelayPower>().Single();
            var bomb = target.Powers.OfType<HouHuanEnemyDelayPower>().Single();
            GD.Print($"[CombatCheck] 8 previews, 1 hit: backlash {self.StoredDamage}, bomb {bomb.StoredDamage}");
            if (self.StoredDamage != 12 || bomb.StoredDamage != 10 || owner.CurrentHp != health || bomb.Applier != owner)
                throw new InvalidOperationException("Shield counted previews or lost caster");
            await PowerCmd.Remove(self);
            await PowerCmd.Remove(bomb);
        }
        foreach (var model in cards)
        {
            var card = combat.CreateCard(model, player);
            if (card is NianFuLiQiang)
                await CardPileCmd.Add(combat.CreateCard<SuiYingToken>(player), PileType.Hand, skipVisuals: true);
            if (card is ChunJian or BenLeiHuangNiaoBian) await CreatureCmd.GainBlock(target, 10m, ValueProp.Unpowered, null);
            var hp = target.CurrentHp;
            GD.Print($"[CombatCheck] playing {card.Id}: HP {hp}");
            await CardPileCmd.Add(card, PileType.Hand, skipVisuals: true);
            await card.OnPlayWrapper(context, card.TargetType == TargetType.AnyEnemy ? target : null,
                false, default, skipCardPileVisuals: true).WaitAsync(TimeSpan.FromSeconds(3));
            GD.Print($"[CombatCheck] {card.Id}: HP {hp} -> {target.CurrentHp}, pile {card.Pile?.Type}");
            if (card is ChunJian or BenLeiHuangNiaoBian)
            {
                if (target.Block != 10) { blocked = true; GD.Print($"[CombatCheck] {card.Id} consumed block"); }
                if (target.Block > 0) await CreatureCmd.LoseBlock(context, target, target.Block, player.Creature);
            }
            if (hp <= target.CurrentHp || card.Pile?.Type == PileType.Play)
                throw new InvalidOperationException($"{card.Id} stalled or dealt no damage");
            if (card is ChunJian)
            {
                if (hp - target.CurrentHp != 24) throw new InvalidOperationException("Expected 24 piercing damage");
                var delay = await PowerCmd.Apply<KeHenDelayPower>(context, target, 2, player.Creature, null);
                var upgraded = combat.CreateCard<ChunJian>(player);
                upgraded.UpgradeInternal(silent: true);
                upgraded.FinalizeUpgradeInternal();
                await CardPileCmd.Add(upgraded, PileType.Hand, skipVisuals: true);
                var prior = target.CurrentHp;
                await upgraded.OnPlayWrapper(context, target, false, default, true).WaitAsync(TimeSpan.FromSeconds(3));
                GD.Print($"[CombatCheck] upgraded scissors with delay: {prior - target.CurrentHp}");
                if (prior - target.CurrentHp != 48) throw new InvalidOperationException("Expected 48 boosted damage");
                await PowerCmd.Remove(delay!);
            }
        }
        if (filter == "all")
        {
            async Task Play(CardModel card)
            {
                var hand = PileType.Hand.GetPile(player);
                foreach (var extra in hand.Cards.Where(c => c != card).Skip(3).ToArray())
                    await CardPileCmd.Add(extra, PileType.Draw, skipVisuals: true);
                if (card.Pile != hand) await CardPileCmd.Add(card, hand, skipVisuals: true);
                await card.OnPlayWrapper(context, null, false, default, true).WaitAsync(TimeSpan.FromSeconds(3));
            }
            var anchor = combat.CreateCard<ZhouMaoXianGu>(player);
            await Play(anchor);
            var first = anchor.Pile?.Type;
            await Play(anchor);
            GD.Print($"[CombatCheck] anchor {first} -> {anchor.Pile?.Type}");
            var before = player.Creature.Block;
            await Play(combat.CreateCard<ChunGu>(player));
            await Play(combat.CreateCard<ChunGu>(player));
            var delays = player.Creature.Powers.OfType<ChunYiDelayPower>().Select(p => p.Amount).ToArray();
            GD.Print($"[CombatCheck] Spring Gu block +{player.Creature.Block-before}, delays {string.Join(',',delays)}");
            if (first != PileType.Discard || anchor.Pile?.Type != PileType.Exhaust ||
                player.Creature.Block <= before || !delays.SequenceEqual(new[]{2,2}))
                throw new InvalidOperationException("Anchor or spring delay");
            var energy = player.PlayerCombatState!.Energy;
            var triggered = await ZhouDaoDelayHelper.AdvanceAllDelaysAsync(context, player.Creature, 2, includeEnemies: false);
            if (triggered != 2 || player.PlayerCombatState.Energy != energy + 4) throw new InvalidOperationException("Spring triggers");
            var leopard = combat.CreateCard<HuLunLanBaoBian>(player);
            await CardPileCmd.Add(leopard, PileType.Hand, skipVisuals: true);
            await leopard.OnPlayWrapper(context, target, false, default, true).WaitAsync(TimeSpan.FromSeconds(3));
            await CreatureCmd.Damage(context, player.Creature, 10, ValueProp.Move, target);
            var bloat = player.Creature.GetPower<LanBaoBloatPower>();
            if (player.Creature.GetPower<LanBaoFormPower>() != null || bloat?.ModifyHandDraw(player, 5) != 4 ||
                bloat.ModifyHandDraw(player, 5) != 4) throw new InvalidOperationException("Blue leopard penalty");
            await bloat.AfterPlayerTurnStart(context, player);
            if (player.Creature.GetPower<LanBaoBloatPower>() != null) throw new InvalidOperationException("Lingering draw penalty");
            await Play(combat.CreateCard<YiHouXianGu>(player));
            var repeat = player.Creature.GetPower<YiHouRepeatPower>()!;
            await repeat.AfterSideTurnStart(CombatSide.Player, [player.Creature], combat);
            if (player.Creature.GetPower<YiHouRepeatPower>() != null) throw new InvalidOperationException("Empty repeat carried over");
            GD.Print("[CombatCheck] leopard and empty repeat expired");
            var vital = run.CreateCard<GuangYinGu>(player);
            var ri = run.CreateCard<RiGu>(player);
            ri.UpgradeInternal(silent: true);
            ri.FinalizeUpgradeInternal();
            await CardPileCmd.Add(vital, PileType.Deck, skipVisuals: true);
            await CardPileCmd.Add(ri, PileType.Deck, skipVisuals: true);
            var recipe = ModelDb.Relic<RecipeDuRiRuNian>();
            if (!ExtensionRecipeCraftSystem.CanMatchIngredients(recipe.Ingredients, [ri,vital], 0))
                throw new InvalidOperationException("Synthesis unavailable");
            var health = player.Creature.CurrentHp;
            await ExtensionRecipeCraftSystem.ConsumeIngredients([ri,vital]);
            GD.Print($"[CombatCheck] vital synthesis HP {health} -> {player.Creature.CurrentHp}");
            if (health != player.Creature.CurrentHp || player.Deck.Cards.Contains(vital) || player.Deck.Cards.Contains(ri))
                throw new InvalidOperationException("Vital synthesis penalty");
        }
        if (blocked || Missing.Count > 0) throw new InvalidOperationException($"Blocked={blocked}, missing={string.Join(',', Missing)}");
    }
}
#endif
