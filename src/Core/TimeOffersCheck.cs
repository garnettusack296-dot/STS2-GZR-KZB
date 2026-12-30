#if COMBAT_CHECK
using Godot;
using GZR_KZB.Cards;
using GZR_KZB.Recipes;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Acts;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Unlocks;
using STS2RitsuLib.Data;

namespace GZR_KZB.Core;

// A paired supply benchmark, NOT a playthrough, recipe drop rate or win rate.
// Run unchanged before/after the patch, once per parent. Never edit the user's settings.
internal static class TimeOffersCheck
{
    private const int Seeds = 64;

    private static bool TimeCard(CardModel c) => GuZhenRenTagRules.HasEffectiveTag(c, GuZhenRenTags.ZhouDao);
    private static bool Material(CardModel c) => c is not AbstractBenMingGuCard && (TimeCard(c) || c is FangWeiGu);

    private static void Check(bool ok, string detail)
    {
        if (!ok) throw new InvalidOperationException("TimeOffers: " + detail);
    }

    private static CardModel Upgrade(CardModel c)
    {
        c.UpgradeInternal(silent: true);
        c.FinalizeUpgradeInternal();
        return c;
    }

    // Matching destroys its working list on success. Use a fresh list each time.
    // A subset is feasible iff all its slots match together, using each physical card once.
    // At most 10 formulas; try the full subset first, with constrained ingredients first.
    private static (int Ready, int Max) Capacity(IEnumerable<ZhouDaoRecipeRelicBase> formulas, List<CardModel> stock)
    {
        var ready = formulas.Where(r => ExtensionRecipeCraftSystem.CanMatchIngredients(r.Ingredients, [.. stock], 0)).ToArray();
        int best = 0;
        for (int mask = (1 << ready.Length) - 1; mask > 0; mask--)
        {
            int size = System.Numerics.BitOperations.PopCount((uint)mask);
            if (size <= best) continue;
            var slots = ready.Where((_, i) => (mask & (1 << i)) != 0).SelectMany(r => r.Ingredients)
                .OrderBy(slot => stock.Count(slot.Matches)).ToList();
            if (slots.Count <= stock.Count && ExtensionRecipeCraftSystem.CanMatchIngredients(slots, [.. stock], 0))
            {
                best = size;
                if (best == ready.Length) break;
            }
        }
        return (ready.Length, best);
    }

    private static void CheckExamples()
    {
        var later = ModelDb.Card<YiHouXianGu>();
        var one = Upgrade(later.ToMutable());
        ZhouDaoRecipeRelicBase[] shared = [ModelDb.Relic<RecipeSanXiHouXian>(), ModelDb.Relic<RecipeHouHuanWuQiong>()];
        List<CardModel> stock = [one, ModelDb.Card<YueGu>(), ModelDb.Card<KeGu>(), ModelDb.Card<JiangRuGu>()];
        Check(Capacity(shared, stock) == (2, 1), "one upgraded Later cannot pay for both recipes");
        stock[3] = Upgrade(ModelDb.Card<FangWeiGu>().ToMutable());
        Check(Capacity(shared, stock) == (2, 2), "one upgraded wildcard pays for the second core");
        var scale = ModelDb.Card<NianShouLinGu>();
        var eye = ModelDb.Card<NianShouTongGu>();
        Check(TimeCard(scale) && TimeCard(eye) && GuZhenRenTagRules.HasEffectiveTag(scale, GuZhenRenTags.BianHuaDao)
            && GuZhenRenTagRules.HasEffectiveTag(eye, GuZhenRenTags.BianHuaDao)
            && Capacity([ModelDb.Relic<RecipeShangGuNianShouBian>()], [Upgrade(scale.ToMutable()), eye]) == (1, 1),
            "dual-path year beasts");
        Check(MainDaoResonanceSystem.CanTakeSlot(later, false, []) &&
            !MainDaoResonanceSystem.CanTakeSlot(later, false, [later.Id]) &&
            !MainDaoResonanceSystem.CanTakeSlot(later, true, [later.Id]), "owned immortal reintroduced by resonance");
        var p = Player.CreateForNewRun<FangYuanCharacter>(UnlockState.all, 1);
        var run = RunState.CreateForTest([p], [ModelDb.Act<Overgrowth>()], seed: "FOCUS");
        var formula = (RecipeSanXiHouXian)shared[0].ToMutable();
        var before = new TimeMaterialFocus(p).Weight(later);
        p.AddRelicInternal(formula, silent: true);
        var wanted = new TimeMaterialFocus(p).Weight(later);
        Check(wanted > before, "missing core not weighted");
        formula.IsCrafted = true;
        Check(new TimeMaterialFocus(p).Weight(later) == before, "crafted recipe still weighted");
        formula.IsCrafted = false;
        p.Deck.AddInternal(run.CreateCard(later, p), silent: true);
        Check(new TimeMaterialFocus(p).Weight(later) < before, "unupgraded core counted as missing");
        Check(!TimeMaterialFocus.Enabled(p, [ExpansionDaoTags.HunDao]), "weights leaked into Soul");
    }

    private sealed class Offers
    {
        private int _groups, _rawZero, _zero, _seenOnly, _ownedOnly, _rareCore, _ownedImmortal;
        internal int Repeats => _ownedOnly;
        internal int Zero => _zero;

        internal void Count(CardCreationResult[] roll, CardModel[] time, HashSet<ModelId> seen,
            HashSet<ModelId> owned, HashSet<ModelId> rare)
        {
            _groups++;
            if (!roll.Any(r => TimeCard(r.originalCard))) _rawZero++;
            if (time.Length == 0) { _zero++; return; }
            if (time.All(c => seen.Contains(c.Id))) _seenOnly++;
            if (time.All(c => owned.Contains(c.Id))) _ownedOnly++;
            if (time.Any(c => rare.Contains(c.Id))) _rareCore++;
            if (time.Any(c => c is GuZhenRenCardTemplate { Rank: >= 6 } && owned.Contains(c.Id))) _ownedImmortal++;
        }

        internal void Print(string room) => GD.Print($"[TimeOffers] {room} groups={_groups} rawZero={_rawZero} finalZero={_zero} " +
            $"seenOnly={_seenOnly}/{_groups - _zero} ownedOnly={_ownedOnly}/{_groups - _zero} rareCoreGroups={_rareCore} ownedImmortalGroups={_ownedImmortal}");
    }

    internal static void Run()
    {
        Check(ModSettingsPage.EnableMainDaoCardResonance &&
            (ModSettingsPage.PreferredTag() is not { } path || path == GuZhenRenTags.ZhouDao), "need solo resonance on, auto or Time");
        CheckExamples();
        var settings = ModDataStore.For(Entry.ModId).Get<GzrKzbSettings>("settings");
        var previous = settings.EnableTimeMaterials;
        try
        {
            settings.EnableTimeMaterials = false;
            var baseline = Sample(false);
            settings.EnableTimeMaterials = true;
            var focused = Sample(true);
            GD.Print($"[CombatCheck] Time: off={baseline}; on={focused} (Ke, attack, repeats, zero, disjoint)");
            Check(focused.Ke > baseline.Ke && focused.Attack >= baseline.Attack && focused.Repeats < baseline.Repeats &&
                focused.Zero <= baseline.Zero && focused.Disjoint > baseline.Disjoint, "insufficient benefit over paired baseline");
        }
        finally { settings.EnableTimeMaterials = previous; }
    }

    private static (int Ke, int Attack, int Repeats, int Zero, int Disjoint) Sample(bool focus)
    {
        var recipes = ExtensionRecipeRegistry.ResolveAll().OfType<ZhouDaoRecipeRelicBase>()
            .OrderBy(r => r.Id.Entry, StringComparer.Ordinal).ToArray();
        Check(recipes.Length == 11 && recipes.DistinctBy(r => r.Id).Count() == 11 &&
            recipes.Any(r => r is RecipeTouDeGuangYin), "expected eleven distinct Time recipes");

        // Direct primary matches after one upgrade, independent of whether the recipe has dropped yet.
        var cores = new Dictionary<ModelId, HashSet<ModelId>>();
        var rare = new HashSet<ModelId>();
        foreach (var model in ModelDb.AllCards.OfType<GuZhenRenCardTemplate>().Where(TimeCard)
                     .Where(MainDaoResonanceSystem.IsStandardDroppableCard))
        {
            var preview = model.ToMutable();
            if (preview.IsUpgradable) Upgrade(preview);
            var fits = recipes.Where(r => r.Ingredients[0].Matches(preview)).Select(r => r.Id).ToHashSet();
            if (fits.Count == 0) continue;
            cores.Add(model.Id, fits);
            if (model.Rarity == CardRarity.Rare) rare.Add(model.Id);
        }
        Check(rare.Contains(ModelDb.Card<YiHouXianGu>().Id) && cores.ContainsKey(ModelDb.Card<NianShouLinGu>().Id), "missing primary materials");

        var total = new Offers();
        var rooms = new[] { RoomType.Monster, RoomType.Elite, RoomType.Boss }.ToDictionary(t => t, _ => new Offers());
        var byCore = cores.Keys.ToDictionary(id => id, _ => 0);
        var histogram = new int[recipes.Length + 1];
        int ke = 0, attack = 0, wild = 0, smiths = 0, readySum = 0, maxSum = 0, rareSeen = 0, scarce = 0;
        GD.Print($"[TimeOffers] parent={ParentMod.Id} focus={focus} TIME-000..063; A0 all unlocks + GuangYin; each act 6M/2E/1B; " +
            "grant one shuffled Time recipe after picks 2/4/5/7/9; smith a core after 4/8; no shops/events/rerolls; retain vital; material ceiling only");
        for (int seed = 0; seed < Seeds; seed++)
        {
            var p = Player.CreateForNewRun<FangYuanCharacter>(UnlockState.all, 1);
            var trial = RunState.CreateForTest([p], [ModelDb.Act<Overgrowth>(), ModelDb.Act<Hive>()], seed: $"TIME-{seed:D3}");
            p.Deck.AddInternal(trial.CreateCard<GuangYinGu>(p), silent: true);
            Check(p.Deck.Cards.Count(c => c is AbstractBenMingGuCard) == 1, "unexpected starting vital");
            if (seed == 0) GD.Print("[TimeOffers] start=" + string.Join(',', p.Deck.Cards.GroupBy(c => c.Id).Select(g => $"{g.Key.Entry}x{g.Count()}")));

            // Recipe order has its own deterministic stream and never advances Rewards RNG.
            var order = recipes.ToArray();
            new System.Random(17000 + seed).Shuffle(order);
            int granted = 0;
            var seen = new HashSet<ModelId>();
            bool ke6 = false, attack6 = false, wildcard = false;
            for (int n = 1; n <= 18; n++)
            {
                int step = (n - 1) % 9 + 1;
                trial.CurrentActIndex = (n - 1) / 9;
                trial.ActFloor = step;
                var room = step switch { 5 or 7 => RoomType.Elite, 9 => RoomType.Boss, _ => RoomType.Monster };
                var owned = p.Deck.Cards.Select(c => c.Id).ToHashSet();
                var roll = CardFactory.CreateForReward(p, 3, CardCreationOptions.ForRoom(p, room)).ToArray();
                var choices = roll.Select(r => r.Card).ToArray();
                Check(choices.Length == 3 && choices.DistinctBy(c => c.Id).Count() == 3 &&
                    !choices.Any(c => c is AbstractBenMingGuCard or AbstractShaZhaoCard), $"{seed}:{n} invalid choices");
                Check(!roll.Any(r => r.originalCard.Id != r.Card.Id && TimeCard(r.Card) &&
                    r.Card is GuZhenRenCardTemplate { Rank: >= 6 } && owned.Contains(r.Card.Id)), $"{seed}:{n} swapped in owned immortal");
                if (focus)
                {
                    var swapped = roll.Where(r => r.Card.Id != r.originalCard.Id).ToArray();
                    Check(swapped.Length <= 1 && swapped.All(r => r.originalCard is not FangWeiGu &&
                        r.Card.Rarity == r.originalCard.Rarity && r.Card.IsUpgraded == r.originalCard.IsUpgraded),
                        $"{seed}:{n} rarity, upgrade or wildcard changed");
                }
                var time = choices.Where(TimeCard).ToArray();
                total.Count(roll, time, seen, owned, rare);
                rooms[room].Count(roll, time, seen, owned, rare);
                seen.UnionWith(time.Select(c => c.Id));
                wildcard |= choices.Any(c => c is FangWeiGu);
                if (n <= 6)
                {
                    ke6 |= time.Any(c => c is KeGu);
                    attack6 |= time.Any(c => c.Type == CardType.Attack);
                }

                // One new ID at most. Wildcard > known core > future core > Ke > attack > other;
                // prefer rares within a core tier; break ties in offer/deck order. No future order lookup.
                int Priority(CardModel c)
                {
                    if (c is FangWeiGu) return 7;
                    if (cores.TryGetValue(c.Id, out var ids))
                        return (p.Relics.Any(r => ids.Contains(r.Id)) ? 5 : 3) + (rare.Contains(c.Id) ? 1 : 0);
                    return c is KeGu ? 2 : c.Type == CardType.Attack ? 1 : 0;
                }
                var pick = choices.Where(c => Material(c) && !owned.Contains(c.Id)).OrderByDescending(Priority).FirstOrDefault();
                if (pick != null) p.Deck.AddInternal(pick, silent: true);
                if (step is 2 or 4 or 5 or 7 or 9) p.AddRelicInternal(order[granted++].ToMutable(), silent: true);
                if (step is 4 or 8)
                {
                    var smith = p.Deck.Cards.Where(c => !c.IsUpgraded && c.IsUpgradable && (c is FangWeiGu || cores.ContainsKey(c.Id)))
                        .OrderByDescending(Priority).FirstOrDefault();
                    if (smith != null) { Upgrade(smith); smiths++; }
                }
            }

            var held = ExtensionRecipeCraftSystem.GetAvailableRecipes(p).OfType<ZhouDaoRecipeRelicBase>().ToArray();
            // Keep the same ten grant opportunities, now sampled from eleven recipes.
            Check(granted == 10 && held.Length == granted && held.Select(r => r.Id).ToHashSet()
                .SetEquals(order.Take(granted).Select(r => r.Id)), $"{seed} missing recipe");
            var (ready, max) = Capacity(held, p.Deck.Cards.Where(Material).ToList());
            int exposed = seen.Count(rare.Contains);
            foreach (var id in seen.Where(cores.ContainsKey)) byCore[id]++;
            if (ke6) ke++;
            if (attack6) attack++;
            if (wildcard) wild++;
            if (exposed == 0) scarce++;
            rareSeen += exposed;
            readySum += ready;
            maxSum += max;
            histogram[max]++;
        }
        total.Print("all");
        foreach (var (room, bucket) in rooms) bucket.Print(room.ToString());
        GD.Print($"[TimeOffers] runs={Seeds} ke6={ke} timeAttack6={attack} wildcardSeen={wild} noRareCore={scarce} distinctRareCoreSum={rareSeen} " +
            $"smiths={smiths}/{Seeds * 4} readySum={readySum} disjointSum={maxSum} disjointHistogram0to10={string.Join(',', histogram)}");
        GD.Print("[TimeOffers] runsSeeingCore=" + string.Join(',', byCore.OrderBy(k => k.Key.Entry, StringComparer.Ordinal).Select(k => $"{k.Key.Entry}:{k.Value}")));
        return (ke, attack, total.Repeats, total.Zero, maxSum);
    }
}
#endif
