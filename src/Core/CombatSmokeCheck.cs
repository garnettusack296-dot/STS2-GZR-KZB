#if COMBAT_CHECK
using Godot;
using GZR_KZB.Cards;
using GZR_KZB.Powers;
using GZR_KZB.Recipes;
using GZR_KZB.Shazhao;
using HarmonyLib;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Commands.Builders;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.RestSite;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Acts;
using MegaCrit.Sts2.Core.Models.Encounters.Mocks;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Multiplayer;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.Relics;
using MegaCrit.Sts2.Core.Nodes.RestSite;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.TestSupport;
using MegaCrit.Sts2.Core.Unlocks;
using MegaCrit.Sts2.Core.ValueProps;

namespace GZR_KZB.Core;

internal static class CombatSmokeCheck
{
    // Read the actual reward/inspect labels, not the raw localization or hover tips.
    internal static (string Title, string Text) DisplayCard(CardModel card, PileType pile,
        CardPreviewMode mode = CardPreviewMode.Normal)
    {
        var previous = TestMode.IsOn;
        NCard? node = null;
        try
        {
            TestMode.IsOn = false;
            node = NCard.Create(card)!;
            ((SceneTree)Engine.GetMainLoop()).Root.AddChild(node);
            node.UpdateVisuals(pile, mode);
            return (node.GetNode<Label>("%TitleLabel").Text, node.GetNode<RichTextLabel>("%DescriptionLabel").GetParsedText());
        }
        finally
        {
            TestMode.IsOn = previous;
            node?.QueueFree();
        }
    }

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
        tree.CreateTimer(filter == "exhaust" ? 0.25 : 2).Timeout += async () =>
        {
            try
            {
                if (RunManager.Instance.IsInProgress) throw new InvalidOperationException("Active run");
                // Real inventory holders can only be created before enabling TestMode.
                if (filter == "exhaust") CheckRecipeRow(tree);
                new Harmony("GZR_KZB.Test").Patch(AccessTools.Method(typeof(AttackCommand), nameof(AttackCommand.Execute)),
                    prefix: new HarmonyMethod(typeof(CombatSmokeCheck), nameof(ValidateHit)));
                // The game's test backend forbids live menu/UI subscriptions in this disposable process.
                AccessTools.Field(typeof(CombatStateTracker), "CombatStateChanged").SetValue(CombatManager.Instance.StateTracker, null);
                TestMode.IsOn = true;
                // A fresh offline account has no UI to acknowledge the first shuffle.
                // Change only the in-memory flag; SetFtuesEnabled writes progress to disk.
                var progress = SaveManager.Instance.Progress;
                var tutorials = progress.EnableFtues;
                progress.EnableFtues = false;
                try { await Check(filter); }
                finally { progress.EnableFtues = tutorials; }
                GD.Print("[CombatCheck] PASS");
            }
            catch (Exception ex) { GD.Print($"[CombatCheck] FAIL: {ex}"); }
            finally { TestMode.IsOn = false; tree.Quit(); }
        };
        return true;
    }

    private static void CheckRecipeRow(SceneTree tree)
    {
        var inventory = new NRelicInventory();
        tree.Root.AddChild(inventory);
        var holders = (List<NRelicInventoryHolder>)inventory.RelicNodes;
        NRelicInventoryHolder Add(RelicModel relic)
        {
            var holder = NRelicInventoryHolder.Create(relic.ToMutable())!;
            holder.Inventory = inventory;
            holders.Add(holder);
            inventory.AddChild(holder);
            return holder;
        }
        var normal = Add(ModelDb.Relic<Relics.ShouPiGu>());
        var extension = Add(ModelDb.Relic<RecipeDuRiRuNian>());
        Parent.Patches.KillerMoveRelicRowPatch.Postfix(inventory);
        GD.Print($"[CombatCheck] extension alone: {extension.GetParent().Name}");
        if (extension.GetParent().Name != ParentMod.Id + "KillerMoveRelicRow" || normal.GetParent() != inventory)
            throw new InvalidOperationException("Missing standalone recipe row");
        Parent.Patches.KillerMoveRelicRowPatch.Prefix(inventory);
        var original = Add(ModelDb.AllRelics.OfType<Parent.Relics.AbstractRecipeRelic>().First());
        foreach (var relic in ExtensionRecipeRegistry.ResolveAll().Where(r => r is not RecipeDuRiRuNian)) Add(relic);
        Parent.Patches.KillerMoveRelicRowPatch.Postfix(inventory);
        var row = original.GetParent();
        GD.Print($"[CombatCheck] mixed: {row.GetChildCount()} recipes in {row.Name}, normal={normal.GetParent().Name}");
        // The independent registration check verifies the total. This fixture
        // has one ordinary relic, then a mix of workshop and extension recipes.
        if (row == inventory || normal.GetParent() != inventory || row.GetChildCount() != holders.Count - 1 ||
            !row.GetChildren().SequenceEqual(holders.Skip(1)))
            throw new InvalidOperationException("Incorrect recipe row");
        Parent.Patches.KillerMoveRelicRowPatch.Prefix(inventory);
        if (!inventory.GetChildren().SequenceEqual(holders)) throw new InvalidOperationException("Layout not restored");
        foreach (var holder in holders.Skip(1).ToArray())
        {
            holders.Remove(holder);
            inventory.RemoveChild(holder);
            holder.QueueFree();
        }
        Parent.Patches.KillerMoveRelicRowPatch.Postfix(inventory);
        if (inventory.GetChildCount() != 1 || normal.GetParent() != inventory) throw new InvalidOperationException("Empty recipe row");
        inventory.QueueFree();
    }

    private static async Task CheckExhaust(Player player, CombatState combat)
    {
        var context = new ThrowingPlayerChoiceContext();
        async Task Play(CardModel card)
        {
            if (card.Pile?.Type != PileType.Hand) await CardPileCmd.Add(card, PileType.Hand, skipVisuals: true);
            await card.OnPlayWrapper(context, null, false, default, true).WaitAsync(TimeSpan.FromSeconds(3));
        }
        var count = 0;
        var failed = 0;
        foreach (var model in ModelDb.AllCards.Where(c => c.GetType().Assembly == typeof(Entry).Assembly))
        {
            var card = combat.CreateCard(model, player);
            for (var i = 0; i <= card.MaxUpgradeLevel; i++)
            {
                if (i > 0) { card.UpgradeInternal(silent: true); card.FinalizeUpgradeInternal(); }
                if (!card.Keywords.Contains(CardKeyword.Exhaust)) continue;
                count++;
                var location = (CardLocation)AccessTools.Method(card.GetType(), "GetResultLocationForCardPlay").Invoke(card, null)!;
                if (location.pileType == PileType.Exhaust) continue;
                failed++;
                GD.Print($"[CombatCheck] {card.Title} {card.Type}: {location.pileType} {card.GetDescriptionForPile(PileType.Hand)}");
            }
        }
        GD.Print($"[CombatCheck] Exhaust destinations: {failed} wrong out of {count}");
        if (failed > 0 || count == 0) throw new InvalidOperationException("Incorrect exhaust destination");

        await Play(combat.CreateCard<YiHouXianGu>(player));
        var original = combat.CreateCard<LingTuGu>(player);
        await Play(original);
        var repeat = player.Creature.GetPower<YiHouRepeatPower>()!;
        await repeat.AfterSideTurnStart(CombatSide.Player, [player.Creature], combat);
        var copy = PileType.Hand.GetPile(player).Cards.OfType<LingTuGu>().Single();
        if (copy.EnergyCost.GetResolved() != 0) throw new InvalidOperationException("Repeat copy not free");
        await Play(copy);
        GD.Print($"[CombatCheck] original={original.Pile?.Type ?? PileType.None}, copy={copy.Pile?.Type ?? PileType.None}");
        if (original.Pile != null || !copy.Keywords.Contains(CardKeyword.Exhaust) || copy.Pile?.Type != PileType.Exhaust)
            throw new InvalidOperationException("Power copy did not exhaust");

        var discard = PileType.Discard.GetPile(player);
        foreach (var extra in discard.Cards.ToArray()) await CardPileCmd.Add(extra, PileType.Draw, skipVisuals: true);
        // Stage a discarded mortal Power directly; adding a second copy of the
        // Immortal Gu used above would also test the parent mod's uniqueness rule.
        var source = combat.CreateCard<TuBaWangGu>(player);
        discard.AddInternal(source);
        var selector = new TestCardSelector();
        selector.PrepareToSelect(new int[] { 0 });
        using (CardSelectorStack.SetTestSelector(selector))
            await Play(combat.CreateCard<LiLiZaiMu>(player));
        var hand = PileType.Hand.GetPile(player);
        var copies = hand.Cards.Where(c => c.CloneOf == source).ToArray();
        if (copies.Length != 2 || source.Pile != discard || source.Keywords.Contains(CardKeyword.Exhaust))
            throw new InvalidOperationException($"Vivid Memories: source={source.Pile?.Type}, copies={copies.Length}");
        foreach (var generated in copies)
        {
            if (generated.EnergyCost.GetResolved() != 0 || !generated.Keywords.Contains(CardKeyword.Exhaust))
                throw new InvalidOperationException("Incorrect copy cost or keyword");
            await Play(generated);
            if (generated.Pile?.Type != PileType.Exhaust) throw new InvalidOperationException("Vivid Memories did not exhaust");
        }
        GD.Print("[CombatCheck] Vivid Memories: both free copies exhausted, original in discard");
    }

    private static async Task CheckFiveFingerSword(Player player, CombatState combat)
    {
        var state = player.PlayerCombatState!;
        var context = new ThrowingPlayerChoiceContext();
        var target = combat.Enemies.Single();
        var sword = combat.CreateCard<Gu.WuZhiQuanXinJian>(player);
        await CardPileCmd.Add(sword, PileType.Hand, skipVisuals:true);
        var label = DisplayCard(sword, PileType.Hand).Text;
#if MY_GUZHENREN
        const PileType returnTo = PileType.Hand;
#else
        const PileType returnTo = PileType.Draw;
#endif
        if (label.Contains("随机放回抽牌堆") != (returnTo == PileType.Draw))
            throw new InvalidOperationException("Unexpected Five-Finger Sword text: " + label);
        var rest = state.DrawPile.Cards.ToArray();
        await PlayerCmd.GainEnergy(6, player);
        foreach (var damage in new[] { 9, 27, 81, 243, 729 })
        {
            if (sword.Pile == state.DrawPile) await CardPileCmd.Add(sword, PileType.Hand, skipVisuals:true);
            var uses = sword.RemainingUses;
            if (sword.Pile != state.Hand || sword.DynamicVars.Damage.BaseValue != damage || !sword.CanPlayTargeting(target))
                throw new InvalidOperationException($"Five-Finger Sword: expected {damage} before play, uses={uses}");
            await CreatureCmd.GainBlock(target, damage, ValueProp.Unpowered, null);
            var (energy, stars) = await sword.SpendResources();
            var paid = new ResourceInfo { EnergySpent=energy, EnergyValue=energy, StarsSpent=stars, StarValue=stars };
            await sword.OnPlayWrapper(context, target, false, paid, true).WaitAsync(TimeSpan.FromSeconds(4));
            var expected = uses == 1 ? PileType.Exhaust : returnTo;
            if (sword.RemainingUses != uses - 1 || sword.Pile?.Type != expected ||
                !state.DrawPile.Cards.Where(c => c != sword).SequenceEqual(rest))
                throw new InvalidOperationException($"Five-Finger Sword: {damage} went to {sword.Pile?.Type}, expected {expected}");
        }
        var unused = combat.CreateCard<Gu.WuZhiQuanXinJian>(player);
        await CardPileCmd.Add(unused, PileType.Play, skipVisuals:true);
        await unused.MoveToResultPileWithoutPlaying(context);
        if (unused.Pile != state.DiscardPile || unused.RemainingUses != 5)
            throw new InvalidOperationException("Unplayed Five-Finger Sword should discard normally");
        GD.Print($"[CombatCheck] Five-Finger Sword: 9/27/81/243 -> {returnTo}, 729 -> Exhaust, unplayed -> Discard");
    }

    private static void CheckCampfire(Player player)
    {
        var recipe = ModelDb.Relic<RecipeDuRiRuNian>().ToMutable();
        var other = ModelDb.AllRelics.OfType<Parent.Relics.AbstractRecipeRelic>().First().ToMutable();
        player.AddRelicInternal(recipe, silent: true);
        player.AddRelicInternal(other, silent: true);
        var options = RestSiteOption.Generate(player);
        var expansion = options.OfType<AssembleExtensionShaZhaoRestSiteOption>().Single();
        var original = options.OfType<Parent.RestSite.AssembleShaZhaoRestSiteOption>().Single();
        if (!ResourceLoader.Exists(ParentMod.Images + "ui/campfire_shazhao.png"))
            throw new InvalidOperationException("Missing campfire icon");
#if MY_GUZHENREN
        // Exercise Kai's real after-rest button filter on a detached room, not a live run.
        var prune = typeof(Parent.Patches.RestSiteOptionPrunePatch);
        var room = new NRestSiteRoom();
        try
        {
            var choices = new Control { Name = "ChoicesContainer" };
            room.AddChild(choices);
            choices.Owner = room;
            choices.UniqueNameInOwner = true;
            foreach (var option in new RestSiteOption[] { original, expansion, new HealRestSiteOption(player) })
                choices.AddChild(new NRestSiteButton { Option = option });
            AccessTools.Method(prune, "SetPruneActive").Invoke(null, [player]);
            AccessTools.Method(prune, "Postfix").Invoke(null, [room]);
            var kept = choices.GetChildren().OfType<NRestSiteButton>().Select(b => b.Option).ToArray();
            GD.Print($"[CombatCheck] Kai: after rest: {string.Join(',', kept.Select(o => o.OptionId))}");
            if (!kept.SequenceEqual([original, expansion])) throw new InvalidOperationException("Mixed campfire options");
        }
        finally
        {
            AccessTools.Method(prune, "ResetPrune").Invoke(null, null);
            room.Free();
        }
#endif
        player.RemoveRelicInternal(other, silent: true);
        player.RemoveRelicInternal(recipe, silent: true);
        GD.Print("[CombatCheck] Both campfire recipe options and icon passed");
    }

    private static void CheckOpeningChoices(Player player)
    {
        var coordinator = ParentMod.FindType("Systems.BenMingGuSelectionCoordinator")!;
        var choices = (List<CardModel>)AccessTools.Method(coordinator, "GetChoices").Invoke(null, [player])!;
        var rng = new MegaCrit.Sts2.Core.Random.Rng(player.RunState.Rng.Seed, $"guzhenren_ben_ming_gu_ext_{player.NetId}");
        if (!choices.SequenceEqual(BenMingGuBridge.Draft(rng, ModSettingsPage.PreferredTag())))
            throw new InvalidOperationException("Opening draft did not use the expansion pool");
        GD.Print($"[CombatCheck] {ParentMod.Id} draft: {string.Join(',', choices.Select(c => c.Id.Entry))}");
        CheckSparseRewards(player, ModelDb.Card<ShaGu>());
        var preferred = ModSettingsPage.ResolvePath("enslavement");
        if (ParentMod.FindType("Cards.NuLiGu") is not { } slaveType)
        {
#if MY_GUZHENREN
            if (preferred != null) throw new InvalidOperationException("Kai preference leaked");
#else
            if (preferred != ExpansionDaoTags.NuDao) throw new InvalidOperationException("Original wolf path missing");
            CheckSparseRewards(player, ModelDb.Card<YuLangGu>());
#endif
            return;
        }
        var slave = ModelDb.AllCards.OfType<AbstractBenMingGuCard>().Single(c => c.GetType() == slaveType);
        if (preferred != slave.Tags.Single()) throw new InvalidOperationException("Missing Enslavement preference");
        var reroll = AccessTools.Method(coordinator, "RerollChoices");
        var valid = AccessTools.Method(coordinator, "IsInitialChoice");
        var randomHits = 0;
        for (uint seed = 1; seed <= 32; seed++)
        {
            var random = BenMingGuBridge.Draft(new MegaCrit.Sts2.Core.Random.Rng(seed, "check"), null);
            if (random.Any(c => c.Id == slave.Id)) randomHits++;
            var draft = BenMingGuBridge.Draft(new MegaCrit.Sts2.Core.Random.Rng(seed, "check"), preferred);
            if (draft.Count != 3 || draft.DistinctBy(c => c.Id).Count() != 3 || draft.Count(c => c.Id == slave.Id) != 1)
                throw new InvalidOperationException($"NuLiGu missing or repeated in preferred draft {seed}: {string.Join(',', draft.Select(c => c.Id.Entry))}");
            var next = (List<CardModel>)reroll.Invoke(null, [player, draft, 1])!;
            if (next.Count != 3 || draft.Concat(next).DistinctBy(c => c.Id).Count() != 6 ||
                !draft.Concat(next).All(c => (bool)valid.Invoke(null, [c])!))
                throw new InvalidOperationException("Invalid or repeated opening choices after reroll");
        }
        if (randomHits is 0 or 32) throw new InvalidOperationException("NuLiGu absent or forced in random drafts");
        GD.Print($"[CombatCheck] Kai: NuLiGu in {randomHits}/32 random drafts, 32/32 preferred, no reroll duplicates");
        CheckSparseRewards(player, slave);
    }

    private static void CheckSparseRewards(Player player, CardModel vital)
    {
        // Three ordinary alternatives, no eligible card of the selected path.
        static bool Sample(CardModel c) => c is AbstractBenMingGuCard or SoulOrder or SoulDestiny or YanDiHaoLing or RetiredKillCard or QingTengGu or SanBuFangCaoGu or MuBenGu;
        var pool = player.Character.CardPool;
        var owned = player.RunState.CreateCard(vital, player);
        player.Deck.AddInternal(owned, silent: true);
        try
        {
            var encounter = CardCreationOptions.ForRoom(player, RoomType.Monster).WithFilter(Sample);
            var uniform = CardCreationOptions.ForNonCombatWithUniformOdds([pool], Sample);
            var options = pool.AllCards.Where(Sample).ToList();
            if (vital is ShaGu && MainDaoResonanceSystem.GetPlayerMainDaoTags(player) is not { Count: 0 })
                throw new InvalidOperationException("Kill Gu should not force a path on later offers");
            if (!options.Contains(vital) || CardFactory.FilterForCombat(options).Any(c => c is AbstractBenMingGuCard))
                throw new InvalidOperationException("Unexpected combat generation pool");
            foreach (var source in new[] { encounter, uniform })
            {
                var rewards = CardFactory.CreateForReward(player, 3, source).ToList();
                if (rewards.Any(r => r.HasBeenModified || r.Card is not (QingTengGu or SanBuFangCaoGu or MuBenGu)) ||
                    rewards.Select(r => r.Card.Id).Distinct().Count() != 3)
                    throw new InvalidOperationException($"Sparse {source.RarityOdds}: {string.Join(',', rewards.Select(r => r.Card.Id.Entry))}");
            }
            foreach (var source in new[] { encounter, uniform })
            {
                for (var size = 0; size < 3; size++)
                {
                    var allowed = options.Where(c => c is QingTengGu or SanBuFangCaoGu).Take(size).Select(c => c.Id).ToHashSet();
                    var narrow = (source with { }).WithFilter(c => c is AbstractBenMingGuCard or SoulOrder or SoulDestiny or YanDiHaoLing || allowed.Contains(c.Id));
                    var rewards = CardFactory.CreateForReward(player, 3, narrow).ToList();
                    if (rewards.Count != size || !allowed.SetEquals(rewards.Select(r => r.Card.Id)) || !narrow.CardPoolFilter!(vital))
                        throw new InvalidOperationException($"Padded or mutated sparse {source.RarityOdds} pool of {size}");
                }
            }
            var first = CardFactory.CreateForMerchant(player, options, [], CardType.Attack);
            var second = CardFactory.CreateForMerchant(player, options, [first.Card.CanonicalInstance], CardRarity.Common);
            if (first.Card.Id == second.Card.Id || first.HasBeenModified || second.HasBeenModified ||
                first.Card is AbstractBenMingGuCard or RetiredKillCard || second.Card is AbstractBenMingGuCard or RetiredKillCard)
                throw new InvalidOperationException("Sparse merchant offered a duplicate or a Vital Gu");
            GD.Print("[CombatCheck] Empty matching path: regular and uniform rewards, shop and combat generation passed");
        }
        finally { player.Deck.RemoveInternal(owned, silent: true); }
    }

    internal static async Task NextPlayerTurn(Player player, CombatState combat)
    {
        var manager = CombatManager.Instance;
        var round = combat.RoundNumber;
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        void OnTurn(CombatState state)
        {
            if (state == combat && state.CurrentSide == CombatSide.Player && state.RoundNumber == round + 1)
                started.TrySetResult();
        }
        manager.TurnStarted += OnTurn;
        try
        {
            manager.SetReadyToEndTurn(player, false);
            await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        }
        finally { manager.TurnStarted -= OnTurn; }
    }

    private static async Task CheckDaoHen(Player player, CombatState combat, string filter)
    {
        var context = new ThrowingPlayerChoiceContext();
        var owner = player.Creature;
        int Count<T>() where T : PowerModel => owner.GetPower<T>()?.Amount ?? 0;
        int Conversions() => DaoHenConversionTracker.GetConversionsThisCombat(owner);
        (int Wood, int Wind, int Food, int Change) Marks() => (Count<MuDaoDaoHenPower>(), Count<FengDaoDaoHenPower>(),
            Count<ShiDaoDaoHenPower>(), Count<BianHuaDaoDaoHenPower>());
        void Expect(bool ok, string description)
        {
            GD.Print($"[CombatCheck] {description}: wood/wind/food/change {Marks()}, conversions {Conversions()}");
            if (!ok) throw new InvalidOperationException(description);
        }
        async Task Play(CardModel card)
        {
            foreach (var extra in PileType.Hand.GetPile(player).Cards.Skip(4).ToArray())
                await CardPileCmd.Add(extra, PileType.Draw, skipVisuals: true);
            await CardPileCmd.Add(card, PileType.Hand, skipVisuals: true);
            await card.OnPlayWrapper(context, null, false, default, true).WaitAsync(TimeSpan.FromSeconds(3));
        }
        Task NextTurn() => NextPlayerTurn(player, combat);

        if (filter == "wood")
        {
            await PowerCmd.Apply<MuDaoDaoHenPower>(context, owner, 1, owner, null);
            await NextTurn();
            Expect(Marks() == (1, 0, 0, 0) && Conversions() == 0, "single direct wood after draw");
            return;
        }

        await Play(combat.CreateCard<TianYuanBaoHuangLian>(player));
        await Play(combat.CreateCard<ShanFengGu>(player));
        await Play(combat.CreateCard<JiuYanJiuChong>(player));
        Expect(Marks() == (1, 2, 2, 0), "three direct grants");
        var hp = combat.Enemies.First().CurrentHp;
        await NextTurn();
        Expect(Marks() == (1, 2, 2, 0) && Conversions() == 0 && combat.Enemies.First().CurrentHp < hp,
            "wind triggered during draw, no conversion");

        // The base game's lotus is a wood-tagged card, not a direct grant. Convert just one layer.
        await Play(combat.CreateCard<Gu.BianXing>(player));
        await Play(combat.CreateCard<Gu.TianYuanBaoLian>(player));
        Expect(Marks() == (2, 2, 2, 0) && Conversions() == 1, "temporary wood stacked on direct wood");
        await NextTurn();
        Expect(Marks() == (1, 2, 2, 1) && Conversions() == 2, "only temporary wood returned");

        await Play(combat.CreateCard<JingTieGuGu>(player));
        Expect(Count<GuDaoDaoHenPower>() == 2 && Count<ThornsPower>() == 4 && Conversions() == 3, "mixed bone");
        await NextTurn();
        Expect(Count<GuDaoDaoHenPower>() == 1 && Count<ThornsPower>() == 2 && Marks() == (1, 2, 2, 1) &&
            Conversions() == 4, "direct thorns retained");
        await PowerCmd.Remove<GuDaoDaoHenPower>(owner);
        Expect(Count<ThornsPower>() == 0, "bone cleanup");

        await Play(combat.CreateCard<ShangGuJianJiaoBian>(player));
        Expect(Count<JianDaoDaoHenPower>() == 5 && Count<BianHuaDaoDaoHenPower>() == 0, "explicit sword conversion");
        await NextTurn();
        Expect(Count<JianDaoDaoHenPower>() == 0 && Count<JianFengPower>() == 0 && Marks() == (1, 2, 2, 5) &&
            Conversions() == 6, "pure conversion and sword cleanup");

        await Play(combat.CreateCard<JinGangGu>(player));
        Expect(Count<JinDaoDaoHenPower>() == 7 && Count<PlatingPower>() == 7, "mixed metal");
        await NextTurn();
        Expect(Count<JinDaoDaoHenPower>() == 2 && Count<PlatingPower>() == 1 && Marks() == (1, 2, 2, 5),
            "plating decay not refunded");

        // Releasing a converted mark must not take away a later, permanent grant.
        await CardPileCmd.Add(combat.CreateCard<GuiXiGu>(player), PileType.Hand, CardPilePosition.Top, skipVisuals: true);
        await Play(combat.CreateCard<BuGuaGuiBei>(player));
#if MY_GUZHENREN
        var temporary = owner.GetPower<LinShiZhiDaoDaoHenPower>();
        Expect(temporary?.Amount == 7 && Count<BianHuaDaoDaoHenPower>() == 0, "Kai: temporary wisdom from turtle");
        await PowerCmd.Apply<ZhiDaoDaoHenPower>(context, owner, 1, owner, null);
        var block = owner.Block;
        await Play(combat.CreateCard<LingJiaGu>(player));
        Expect(owner.Block - block == 9 + 8 * 2, "Kai: shell counts both wisdom stacks");
        int Thoughts() => Count<NianPower>() + 3 * Count<YiPower>();
        var thoughts = Thoughts();
        await temporary!.AfterPlayerTurnStart(context, player);
        Expect(Count<LinShiZhiDaoDaoHenPower>() == 0 && Count<ZhiDaoDaoHenPower>() == 1 &&
            Count<BianHuaDaoDaoHenPower>() == 7 && Thoughts() == thoughts + 7,
            "Kai: converted wisdom generated thoughts and returned");
        if (owner.GetPower<NianPower>() is { } remainder) await PowerCmd.Remove(remainder);
#else
        var wisdom = await PowerCmd.Apply<ZhiDaoDaoHenPower>(context, owner, 1, owner, null);
        wisdom!.StoredEnergy = 2;
        var energy = player.PlayerCombatState!.Energy;
        await wisdom.AfterPlayerTurnStart(context, player);
        Expect(Count<ZhiDaoDaoHenPower>() == 1 && wisdom.StoredEnergy == 0 && player.PlayerCombatState.Energy == energy + 2 &&
            Count<BianHuaDaoDaoHenPower>() == 7, "wisdom retained energy and a later direct grant");
#endif

        // Check every installed base path, not just the cards in this expansion.
        var paths = ModelDb.AllPowers.OfType<AbstractDaoHenPower>()
#if MY_GUZHENREN
            .Where(p => p is not (LinShiZhiDaoDaoHenPower or LinShiLiDaoDaoHenPower))
#endif
            .Where(p => p.GetType().Assembly == typeof(AbstractDaoHenPower).Assembly).ToArray();
        var conversions = Conversions();
        foreach (var path in paths)
        {
            await PowerCmd.Apply(context, path.ToMutable(), owner, 1, owner, null);
            var mark = owner.GetPower(path.Id)!;
            var amount = mark.Amount;
            await mark.AfterPlayerTurnStart(context, player);
            if (amount < 1 || owner.GetPower(path.Id)?.Amount != amount || Conversions() != conversions)
                throw new InvalidOperationException($"Direct grant changed: {path.Id}");
        }
        Expect(paths.Length >= 17 && Count<BianHuaDaoDaoHenPower>() == 7, $"{paths.Length} direct paths");

        foreach (var power in owner.Powers.ToArray()) await PowerCmd.Remove(power);
        await PowerCmd.Apply<LiDaoDaoHenPower>(context, owner, 1, owner, null);
        await PowerCmd.Apply<WanWuDaTongBianPower>(context, owner, 1, owner, null);
        await PowerCmd.Apply<DexterityPower>(context, owner, 2, owner, null);
        var strengthMark = owner.GetPower<LiDaoDaoHenPower>()!;
#if MY_GUZHENREN
        Expect(strengthMark.Amount == 1 && Count<StrengthPower>() == 1 && Count<BianHuaDaoDaoHenPower>() == 2,
            "Kai: unity grants transformation directly");
        await PowerCmd.Remove<WanWuDaTongBianPower>(owner);
        var transient = await PowerCmd.Apply<LinShiLiDaoDaoHenPower>(context, owner, 1, owner, null);
        await transient!.AfterPlayerTurnStart(context, player);
        Expect(Count<LinShiLiDaoDaoHenPower>() == 0 && Count<LiDaoDaoHenPower>() == 1 &&
            Count<StrengthPower>() == 1 && Count<BianHuaDaoDaoHenPower>() == 3,
            "Kai: native temporary strength expires independently");
#else
        Expect(strengthMark.Amount == 3 && Count<StrengthPower>() == 3, "unity converted dexterity to strength marks");
        await strengthMark.AfterPlayerTurnStart(context, player);
        Expect(strengthMark.Amount == 1 && Count<StrengthPower>() == 1 && Count<BianHuaDaoDaoHenPower>() == 2,
            "unity returned only converted layers");
#endif
    }

    internal static async Task<CombatState> EnterEncounter<T>(RunState run) where T : EncounterModel
    {
        var room = new CombatRoom(ModelDb.Encounter<T>().ToMutable(), run);
        await RunManager.Instance.EnterRoom(room).WaitAsync(TimeSpan.FromSeconds(4));
        for (var i = 0; i < 80 && (!CombatManager.Instance.IsInProgress || CombatManager.Instance.PlayerActionsDisabled); i++)
            await Task.Delay(25);
        if (!CombatManager.Instance.IsInProgress || CombatManager.Instance.PlayerActionsDisabled)
            throw new InvalidOperationException("Combat did not start: " + typeof(T).Name);
        return room.CombatState;
    }

    private static void CheckPathPanels(CardTag path, int regularCount, PowerModel? power, string label)
    {
        var cards = ModelDb.AllCards.Where(c => c.GetType().Assembly == typeof(Entry).Assembly && c.Tags.Contains(path)).ToArray();
        if (cards.Count(MainDaoResonanceSystem.IsStandardDroppableCard) != regularCount || power != null && power.Icon?.GetWidth() != 88)
            throw new InvalidOperationException($"{label} pool or missing icon");
        foreach (var model in cards)
        {
            var card = model.ToMutable();
            for (var i = 0; i <= card.MaxUpgradeLevel; i++)
            {
                if (i > 0) { card.UpgradeInternal(silent: true); card.FinalizeUpgradeInternal(); }
                var (title, text) = DisplayCard(card, PileType.None);
                if (string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(text) || text.Contains('{') ||
                    text.Contains("GZR_KZB_") || card.Portrait.GetWidth() <= 0) throw new InvalidOperationException($"{model.Id}: {text}");
                bool Tip(string key) => card.HoverTips.OfType<MegaCrit.Sts2.Core.HoverTips.HoverTip>().Any(t =>
                    t.Id.Contains($"GZR_KZB_CANON_{key}.title") && !t.Description.Contains('{'));
                if (path == ExpansionDaoTags.RenDao && (!Tip("HUMAN") ||
                    text.Split('\n')[0].Split('。').Count(word => word == "人道") != 1 ||
                    card is ShuShengGu && !Tip("SCHOLAR")))
                    throw new InvalidOperationException($"Human header or tooltip: {model.Id} {text}");
                if (card is StartPrism or FenGuang or HongDun or BaoYueGuangWangGu && !Tip("REFRACT"))
                    throw new InvalidOperationException($"Refraction tip: {model.Id}");
                if (card is PinChang or JinXiuShiHeGu && !Tip("TASTE"))
                    throw new InvalidOperationException($"Taste tip: {model.Id}");
                if ((WoodGrowth.Natural(card) || card is MuBenGu or DiZangHuaGu or CaoMuJieBingGu or MuMeiGu) && !Tip("ROOT"))
                    throw new InvalidOperationException($"Rooted tip: {model.Id}");
                if (card is FengRenGu or StartTailwind or FengLiGu or ShanFengGu or LongJuanGu or FengHuaGu or FengDun or GangRouFengKui && !Tip("WIND"))
                    throw new InvalidOperationException($"Wind tip: {model.Id}");
                if (card is StartTailwind or LongJuanGu or FengHuaGu or FengDun && !Tip("CYCLE"))
                    throw new InvalidOperationException($"Cycle tip: {model.Id}");
                if (card is DiLiGu or ShaKengGu or PanShiGu or LingTuGu or StartPit or TianJiangSanShan && !Tip("EARTH_GUARD"))
                    throw new InvalidOperationException($"Earth Guard tip: {model.Id}");
                if (card is GuRouTuanYuanGu or BoneGu or SongGuGu or StartRibs or StartBamboo or StartToss or StartSpike or HuiXuanLongYa or BoneVolley && !Tip("BONE_SHELL"))
                    throw new InvalidOperationException($"Bone Shell tip: {model.Id}");
                if (card is StartLining or DianJinGu or JinGangGu or TieShouGu or TongPiGu or YanChiGu or JinLvYiGu or JinZhongZhaoGu or ArmorBladeToken && !Tip("ARMOR_FORGE"))
                    throw new InvalidOperationException($"Forge tip: {model.Id}");
                if (card is OpeningRoll or LuckRollCard or HongYunGu or ZhaoZaiGu or MingYunGu or ZhuanFuGu or
                    NaYun or SanYun or XiaoZai or PoYun or ZouYunGu or ShiYunGu or XueYunJinDao && !Tip("LUCK"))
                    throw new InvalidOperationException($"Luck tip: {model.Id}");
            }
        }
        GD.Print($"[CombatCheck] {label}: {cards.Length} panels, upgrades, tips, portraits and reward pool passed");
    }

    private static void CheckBattleToken<T, TControl>(Player player, bool upgradable) where T : CardModel where TControl : CardModel
    {
        var token = player.Character.CardPool.AllCards.OfType<T>().Single();
        if (token.Rarity != CardRarity.Token || token.CanBeGeneratedInCombat || token.CanBeGeneratedByModifiers ||
            token.IsAllowedInBlitz || token.IsUpgradable != upgradable || token.EnergyCost.Canonical != 0 ||
            !token.Keywords.Contains(CardKeyword.Ethereal) || !token.Keywords.Contains(CardKeyword.Exhaust) ||
            token.Portrait.GetWidth() != 500 || token.Portrait.GetHeight() != 380 ||
            CardFactory.FilterForCombat([token]).Any() ||
            CardCreationOptions.ForRoom(player, RoomType.Monster).GetPossibleCards(player).OfType<T>().Any())
            throw new InvalidOperationException($"{token.Id}: wrong keywords, artwork or combat/room pool");
        var choices = CardCreationOptions.ForNonCombatWithUniformOdds([player.Character.CardPool], c => c is T or TControl);
        if (CardFactory.CreateForReward(player, 3, choices).Single().Card is not TControl)
            throw new InvalidOperationException($"{token.Id} leaked into a uniform reward");
        GD.Print($"[CombatCheck] {token.Id}: exclusive token, Ethereal + Exhaust, three reward filters passed");
    }

    private static async Task Check(string filter)
    {
        if (filter is "act4" or "quicksl") { await ActFourCheck.Run(filter == "quicksl"); return; }
        if (filter == "opening") { await OpeningDeckCheck.Run(); return; }
        if (filter == "openroad") { await OpeningRoadCheck.Run(); return; }
        if (filter == "foodoffers") { FoodOffersCheck.Run(); return; }
        if (filter == "furnace") { await FurnaceCheck.Run(); return; }
        if (filter == "opportunity") { await EncounterPathsCheck.Run(); return; }
        if (filter == "market") { await MarketCheck.Run(); return; }
        if (filter == "trade") { await YellowMarketCheck.Run(); return; }
        if (filter == "journey") { await RealmJourneyCheck.Run(); return; }
        if (filter == "trails") { await Events.TrailEventCheck.Run(); return; }
        if (filter == "pace") { await CultivationPaceCheck.Run(); return; }
        if (filter is "refine" or "refinecamp" or "refineevents" or "refinepool" or "refinemoves" or "refinepaths" or "refineroad")
        {
            GD.Print($"[CombatCheck] {filter}");
            await RefinementCheck.Run(filter);
            if (Missing.Count > 0) throw new InvalidOperationException($"Missing effects: {string.Join(',', Missing)}");
            return;
        }
        GD.Print("[CombatCheck] player");
        var player = Player.CreateForNewRun<FangYuanCharacter>(UnlockState.all, 1);
        MegaCrit.Sts2.Core.Context.LocalContext.NetId = player.NetId;
        var run = RunState.CreateForTest([player], [ModelDb.Act<Overgrowth>()], seed: "SPRING");
        var manager = RunManager.Instance;
        GD.Print("[CombatCheck] set up");
        manager.SetUpTest(run, new NetSingleplayerGameService(), shouldSave: false);
        GD.Print("[CombatCheck] room");
        var combat = await EnterEncounter<MockMonsterEncounter>(run);
        var target = combat.Enemies.First();
        if (filter is "tribulation" or "parentcards")
        {
            if (filter == "tribulation") await TribulationBalanceCheck.Run(player, combat);
            else
            {
                await ParentCardBalanceCheck.Run(player);
                manager.CleanUp();
                await PeerPreviewCheck.Run();
            }
            if (Missing.Count > 0) throw new InvalidOperationException($"Missing effects: {string.Join(',', Missing)}");
            return;
        }
        if (filter == "ascend")
        {
            await AscensionCheck.Run(player, combat, run);
            if (Missing.Count > 0) throw new InvalidOperationException($"Missing effects: {string.Join(',', Missing)}");
            return;
        }
        if (filter is "human" or "humanroute")
        {
            if (filter == "human")
            {
                CheckPathPanels(ExpansionDaoTags.RenDao, 9, ModelDb.Power<HeroesPower>(), "Human");
                await HumanCheck.Run(player, combat, run);
            }
            else
            {
                await HumanRouteCheck.Run(player, combat, run);
                await RefiningWaiverCheck.Run(player, run, "human");
            }
            if (Missing.Count > 0) throw new InvalidOperationException($"Missing effects: {string.Join(',', Missing)}");
            return;
        }
        if (filter is "light" or "lightmoves")
        {
            if (filter == "light")
            {
                CheckPathPanels(GuZhenRenTags.GuangDao, 7, ModelDb.Power<RefractionPower>(), "Light");
                await LightCheck.Run(player, combat, run);
                await RefiningWaiverCheck.Run(player, run, filter);
            }
            else await LightMovesCheck.Run(player, combat, run);
            if (Missing.Count > 0) throw new InvalidOperationException($"Missing effects: {string.Join(',', Missing)}");
            return;
        }
        if (filter == "taste")
        {
            CheckPathPanels(GuZhenRenTags.ShiDao, 11, ModelDb.Power<AftertastePower>(), "Food");
            await TastingCheck.Run(player, combat, run);
            await RefiningWaiverCheck.Run(player, run, filter);
            if (Missing.Count > 0) throw new InvalidOperationException($"Missing effects: {string.Join(',', Missing)}");
            return;
        }
        if (filter == "roots")
        {
            CheckPathPanels(GuZhenRenTags.MuDao, 10, ModelDb.Power<WoodSpiritPower>(), "Wood");
            await WoodCheck.Run(player, combat, run);
            await RefiningWaiverCheck.Run(player, run, filter);
            if (Missing.Count > 0) throw new InvalidOperationException($"Missing effects: {string.Join(',', Missing)}");
            return;
        }
        if (filter == "luck")
        {
            var deck = player.Deck.Cards.ToArray();
            CheckPathPanels(GuZhenRenTags.YunDao, 22, ModelDb.Power<StoredLuckPower>(), "Luck");
            await LuckCheck.Native(player, combat);
            await LuckCheck.ManualRolls(player, run);
            await LuckCheck.Fate(player, run);
            await LuckCheck.Fortune(player, run);
            await RefiningWaiverCheck.Run(player, run, filter);
            if (!player.Deck.Cards.SequenceEqual(deck) || player.Creature.HasPower<SpareLuckPower>() || Missing.Count > 0)
                throw new InvalidOperationException($"Luck changed the deck or missed effects: {string.Join(',', Missing)}");
            return;
        }
        if (filter == "metal")
        {
            var deck = player.Deck.Cards.ToArray();
            CheckPathPanels(GuZhenRenTags.JinDao, 8, null, "Metal");
            CheckBattleToken<ArmorBladeToken, TieShouGu>(player, upgradable: true);
            await MetalCheck.Run(player, combat, run);
            await RefiningWaiverCheck.Run(player, run, filter);
            if (!player.Deck.Cards.SequenceEqual(deck) || player.PlayerCombatState!.AllCards.OfType<ArmorBladeToken>().Count() != 1)
                throw new InvalidOperationException("Armor Blade changed the deck or crossed combats");
            if (Missing.Count > 0) throw new InvalidOperationException($"Missing effects: {string.Join(',', Missing)}");
            return;
        }
        if (filter == "wilda") { await WildACombatCheck.Run(player, combat, run); return; }
        if (filter == "wildb") { await Relics.WildBCheck.Run(player, combat); return; }
        if (filter == "bone")
        {
            var deck = player.Deck.Cards.ToArray();
            CheckPathPanels(GuZhenRenTags.GuDao, 5, ModelDb.Power<BoneShellPower>(), "Bone");
            CheckBattleToken<BoneVolley, JingTieGuGu>(player, upgradable: false);
            await BoneCheck.Run(player, combat, run);
            await RefiningWaiverCheck.Run(player, run, filter);
            if (!player.Deck.Cards.SequenceEqual(deck) || player.Creature.HasPower<BoneShellPower>() ||
                player.PlayerCombatState!.AllCards.Any(c => c is BoneVolley))
                throw new InvalidOperationException("Bone Shell or Volley crossed combat boundaries");
            if (Missing.Count > 0) throw new InvalidOperationException($"Missing effects: {string.Join(',', Missing)}");
            return;
        }
        if (filter == "earth")
        {
            CheckPathPanels(GuZhenRenTags.TuDao, 7, ModelDb.Power<EarthGuardPower>(), "Earth");
            await EarthCheck.Run(player, combat, run);
            await RefiningWaiverCheck.Run(player, run, filter);
            if (Missing.Count > 0) throw new InvalidOperationException($"Missing effects: {string.Join(',', Missing)}");
            return;
        }
        if (filter == "wind")
        {
            CheckPathPanels(GuZhenRenTags.FengDao, 10, ModelDb.Power<WindFlowPower>(), "Wind");
            await WindCheck.Run(player, combat, run);
            if (Missing.Count > 0) throw new InvalidOperationException($"Missing effects: {string.Join(',', Missing)}");
            return;
        }
        if (filter == "theft")
        {
            await TheftCheck.Run(player, combat, run);
            if (Missing.Count > 0) throw new InvalidOperationException($"Missing effects: {string.Join(',', Missing)}");
            return;
        }
        if (filter == "sanqi")
        {
            await ThreeQiPlayCheck.Solo(player, combat, run);
            await ThreeQiEffectsCheck.Run(player, run);
            await ThreeQiRecipeCheck.Run(player, run);
            await ThreeQiPlayCheck.Party();
            if (Missing.Count > 0) throw new InvalidOperationException($"Missing effects: {string.Join(',', Missing)}");
            return;
        }
        if (filter is "qiarts" or "qifruit" or "qilegacy" or "qiitems" or "qigu")
        {
            await (filter switch
            {
                "qiarts" => QiArtsCheck.Run(player, combat, run),
                "qifruit" => QiHarvestCheck.Run(player, combat, run),
                "qilegacy" => QiLegacyMoveCheck.Run(player, combat, run),
                "qiitems" => QiHeirloomCheck.Run(player, combat, run),
                _ => QiImmortalsCheck.Run(player, combat, run)
            });
            if (Missing.Count > 0) throw new InvalidOperationException($"Missing effects: {string.Join(',', Missing)}");
            return;
        }
        if (filter is "qi" or "qimoves")
        {
            if (filter == "qi")
            {
                CheckPathPanels(ExpansionDaoTags.QiDao, 20, ModelDb.Power<QiDaoDaoHenPower>(), "Qi");
                await QiSeaCheck.Run(player, combat, run);
                await RefiningWaiverCheck.Run(player, run, "qi");
            }
            else await QiMoveCheck.Run(player, combat, run);
            if (Missing.Count > 0) throw new InvalidOperationException($"Missing effects: {string.Join(',', Missing)}");
            return;
        }
        if (filter == "rule")
        {
            await RulePathCheck.Run(player, combat, run);
            await PartySealCheck.Run();
            if (Missing.Count > 0) throw new InvalidOperationException($"Missing effects: {string.Join(',', Missing)}");
            return;
        }
        if (filter == "openplay")
        {
            await OpeningPlayCheck.Run(player, combat);
            if (Missing.Count > 0) throw new InvalidOperationException($"Missing effects: {string.Join(',', Missing)}");
            return;
        }
        if (filter == "soului") { await SoulSelectionCheck.Run(player, combat); return; }
        if (filter == "time")
        {
            TimeOffersCheck.Run();
            await BorrowedTurnCheck.Run(player, combat, run);
            return;
        }
        if (filter is "duke" or "party" or "slaves" or "qiduke")
        {
            await CourtChallengeSmokeCheck.Run(player, combat, run, filter);
            return;
        }
        if (filter == "future") { await FutureCampCheck.Run(player, combat, run); return; }
        if (filter == "voice") { await RankVoiceCheck.Run(player, combat, run); return; }
        if (filter is "crown" or "seal")
        {
            await new ComfortSmokeCheck(player, combat).Capstone(run, filter == "crown");
            return;
        }
        if (filter is "arts" or "court" or "moves" or "realm" or "soulgrowth")
        {
            switch (filter)
            {
                case "arts": await SoulArtsSmokeCheck.Run(player, combat); break;
                case "court": await SoulBeastSmokeCheck.Run(player, combat); break;
                case "moves": await SoulMovesSmokeCheck.Run(player, combat); break;
                case "realm": await RealmSmokeCheck.Run(player, combat, run); break;
                case "soulgrowth":
                    CheckPathPanels(ExpansionDaoTags.HunDao, 16, ModelDb.Power<HumanSoulPower>(), "Soul");
                    await SoulGrowthCheck.Run(player, combat, run);
                    break;
            }
            if (Missing.Count > 0) throw new InvalidOperationException($"Missing effects: {string.Join(',', Missing)}");
            return;
        }
#if !MY_GUZHENREN
        if (filter is "retinue" or "retinuebook")
        {
            if (filter == "retinue") await RetinueCheck.Run(player, combat, run);
            else await RetinueBookCheck.Run(player, combat, run);
            if (Missing.Count > 0) throw new InvalidOperationException($"Missing effects: {string.Join(',', Missing)}");
            return;
        }
#endif
        if (filter is "road" or "tempo" or "wolves")
        {
            CardModel vital = ModelDb.Card<HunGu>();
#if !MY_GUZHENREN
            if (filter == "wolves") vital = ModelDb.Card<YuLangGu>();
#endif
            await new ComfortSmokeCheck(player, combat).Road(run, vital, filter == "tempo");
            return;
        }
        if (filter == "comfort")
        {
            await new ComfortSmokeCheck(player, combat).Run(run);
            if (Missing.Count > 0) throw new InvalidOperationException($"Missing effects: {string.Join(',', Missing)}");
            return;
        }
        if (filter == "soul")
        {
            await new SoulSmokeCheck(player, combat).Run(run);
            if (Missing.Count > 0) throw new InvalidOperationException($"Missing effects: {string.Join(',', Missing)}");
            return;
        }
        if (filter == "canon")
        {
            await new CanonSmokeCheck(player, combat).Run();
            if (Missing.Count > 0) throw new InvalidOperationException($"Missing effects: {string.Join(',', Missing)}");
            return;
        }
        if (filter is "feast" or "renewal")
        {
            var check = new FoodWoodSmokeCheck(player, combat);
            if (filter == "feast") await check.Feast(run);
            else await check.Renewal();
            if (Missing.Count > 0) throw new InvalidOperationException($"Missing effects: {string.Join(',', Missing)}");
            return;
        }
        if (filter == "exhaust")
        {
            CheckOpeningChoices(player);
            CheckCampfire(player);
            await CheckExhaust(player, combat);
            KillPoolCheck.Run(player);
            await CheckFiveFingerSword(player, combat);
            await EmberCheck.Run(player, await EnterEncounter<MockMonsterEncounter>(run), run);
            manager.CleanUp();
            await LoveGuCheck.Run();
            return;
        }
        if (filter == "balance")
        {
            await BalanceSmokeCheck.Run(player, combat);
            if (Missing.Count > 0) throw new InvalidOperationException($"Missing effects: {string.Join(',', Missing)}");
            return;
        }
        if (filter is "marks" or "wood")
        {
            await CheckDaoHen(player, combat, filter);
            return;
        }
        var cards = ModelDb.AllCards.OfType<ExtensionShaZhaoCardBase>()
            .Where(c => c.Type == CardType.Attack && (filter == "all" || c.GetType().Name == filter))
            .OrderByDescending(c => c is ChunJian).ToList();
        if (cards.Count != (filter == "all" ? 22 : 1)) throw new InvalidOperationException($"Attack count: {cards.Count}");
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
            if (card is HuAng)
            {
                // The general attack sweep bypasses CanPlay. Provide Hu Land
                // and fuel just as the Luck blade below needs three stacks.
                if (!HuAng.HasDomain(player)) player.AddRelicInternal(ModelDb.Relic<Relics.HuDi>().ToMutable(), silent: true);
                await CardPileCmd.Add(combat.CreateCard<StartStoneSkin>(player), PileType.Draw, skipVisuals: true);
            }
            if (card is NianFuLiQiang)
                await CardPileCmd.Add(combat.CreateCard<SuiYingToken>(player), PileType.Hand, skipVisuals: true);
            // The attack sweep calls OnPlayWrapper directly. Supply the Blade's
            // actual cost here; FortuneCheck also tests the empty and replay cases.
            if (card is XueYunJinDao)
            {
                await PowerCmd.Apply<StoredLuckPower>(context, player.Creature, 3, player.Creature, null);
                if (LuckRoll.Stock(player) < 3) throw new InvalidOperationException("Golden Blade fixture lacks Luck");
            }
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
            if (card is XueYunJinDao && LuckRoll.Stock(player) != 0)
                throw new InvalidOperationException("Golden Blade must spend all Luck");
            if (card is ChunJian)
            {
                if (hp - target.CurrentHp != 30) throw new InvalidOperationException("Expected 30 piercing damage");
                var delay = await PowerCmd.Apply<KeHenDelayPower>(context, target, 2, player.Creature, null);
                var upgraded = combat.CreateCard<ChunJian>(player);
                upgraded.UpgradeInternal(silent: true);
                upgraded.FinalizeUpgradeInternal();
                await CardPileCmd.Add(upgraded, PileType.Hand, skipVisuals: true);
                var prior = target.CurrentHp;
                await upgraded.OnPlayWrapper(context, target, false, default, true).WaitAsync(TimeSpan.FromSeconds(3));
                GD.Print($"[CombatCheck] upgraded scissors with delay: {prior - target.CurrentHp}");
                if (prior - target.CurrentHp != 57) throw new InvalidOperationException("Expected 57 boosted damage");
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
