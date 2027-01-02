using GZR_KZB.Cards;
using GZR_KZB.Core;
using GZR_KZB.Powers;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Saves;

namespace GZR_KZB.Recipes;

// A separate wager, never a replacement for fixed promotions or known formulas.
internal static class FreeFurnace
{
    internal readonly record struct Odds(int Hit, int Miss, int Fail)
    {
        internal static Odds For(bool refining, bool lucky, bool assisted, bool canMiss)
        {
            int fail = lucky ? 5 : 15;
            int hit = canMiss ? 60 + (refining ? 15 : 0) + (assisted ? 5 : 0) : 100 - fail;
            return new(hit, 100 - hit - fail, fail);
        }
    }

    internal sealed record Batch(CardModel Source, int Level, CardTag Path, CardModel Target,
        CardModel[] Others, Odds Chances, int Floor, bool Boost)
    {
        internal CardModel Draw(Rng rng)
        {
            int roll = rng.NextInt(100);
            if (roll < Chances.Hit) return Target;
            if (roll < Chances.Hit + Chances.Miss) return Others[rng.NextInt(Others.Length)];
            return ModelDb.Card<SpentGuMaterial>();
        }
    }

    private static readonly HashSet<Player> Open = [];

    private static bool Ordinary(CardModel card) =>
        card is GuZhenRenCardTemplate { Rank: >= 1 and <= 9 } and not AbstractGuWuCard and not AbstractXuYingCard and not FangWeiGu &&
        card.Type is CardType.Attack or CardType.Skill or CardType.Power &&
        MainDaoResonanceSystem.IsStandardDroppableCard(card) && !MainDaoResonanceSystem.IsPermanentMeal(card);

    // Pilgrimage.Pool deliberately omits already-owned immortals. It describes
    // possible *outputs*, not whether an actual permanent card can be offered.
    internal static bool Material(Player player, CardModel card) =>
        card.IsMutable && card.Owner == player && card.Pile == player.Deck && player.Deck.Cards.Contains(card) &&
        player.RunState.ContainsCard(card) && !card.IsClone && !card.IsDupe && !card.HasBeenRemovedFromState &&
        card.IsRemovable && card.Enchantment == null && Ordinary(card) && card.IsAllowedInRun(player.RunState) &&
        player.Character.CardPool.AllCards.Contains(card.CanonicalInstance);

    private static bool Immortal(CardModel card) => card is GuZhenRenCardTemplate { Rank: >= 6 };

    private static int Tier(CardModel card) => card.Rarity switch
    {
        CardRarity.Common => 1, CardRarity.Uncommon => 2, CardRarity.Rare => 3, _ => 0
    };

    private static bool Fits(CardModel source, CardModel result) => source.Id != result.Id &&
        Immortal(source) == Immortal(result) && Tier(result) <= Tier(source);

    // An egg can replace the inserted physical card with an upgraded clone.
    // Do not offer a mortal that will cross the boundary on entry, or a second
    // copy of a namesake that could later be upgraded into a unique immortal.
    private static bool SafeUpgrade(Player player, CardModel card)
    {
        if (Immortal(card)) return !player.Deck.Cards.Any(c => c.Id == card.Id);
        if (!card.IsUpgradable) return true;
        bool egg = card.Type switch
        {
            CardType.Skill => player.GetRelic<ToxicEgg>() != null,
            CardType.Attack => player.GetRelic<MoltenEgg>() != null,
            CardType.Power => player.GetRelic<FrozenEgg>() != null,
            _ => false
        };
        if (!egg && !player.Deck.Cards.Any(c => c.Id == card.Id)) return true;
        var upgraded = card.ToMutable();
        upgraded.UpgradeInternal(silent: true);
        upgraded.FinalizeUpgradeInternal();
        return Ordinary(upgraded) && !Immortal(upgraded);
    }

    // Newer Kai builds have a separate native Refinement tag. Fold it into
    // the existing tab, including deviation and catalysts, never the reward pool.
    private static bool Matches(CardModel card, CardTag path) => path == ExpansionDaoTags.LianDao
        ? GuZhenRenTagRules.GetEffectiveDaoTags(card).Any(ShengLianPower.IsRefinement)
        : GuZhenRenTagRules.HasEffectiveTag(card, path);

    private static IEnumerable<CardModel> Products(Player player) => Pilgrimage.Pool(player)
        .Where(c => Ordinary(c) && SafeUpgrade(player, c));

    // Preserve the synchronized tab indices. Miscellaneous Gu have no Vital Gu;
    // append them directly in the pool's ordinal ID order, never once per tag.
    internal static (CardTag Tag, CardModel Card, CardModel[] Products)[] Menu(CardModel[] targets)
    {
        var tabs = Pilgrimage.Paths().Select(p => (p.Tag, Products: targets.Where(c => Matches(c, p.Tag)).ToArray()))
            .Where(t => t.Products.Length > 0).Select(t => (t.Tag, Card: Pilgrimage.PathCard(t.Tag), t.Products)).ToList();
        var covered = tabs.SelectMany(t => t.Products).ToHashSet();
        foreach (var card in targets.Where(c => !covered.Contains(c) && Matches(c, GuZhenRenTags.GuChongDao)))
            tabs.Add((GuZhenRenTags.GuChongDao, card, [card]));
        return tabs.ToArray();
    }

    private static IEnumerable<CardModel> Sources(Player player)
    {
        if (!RefiningRestSite.CanOfferFurnace(player) || !player.Creature.IsAlive) yield break;
        var paths = Pilgrimage.Paths().Select(p => p.Tag).Append(GuZhenRenTags.GuChongDao).ToHashSet();
        CardModel[]? products = null;
        foreach (var card in player.Deck.Cards.Where(c => Material(player, c)))
        {
            products ??= Products(player).Where(c => GuZhenRenTagRules.GetEffectiveDaoTags(c)
                .Any(tag => paths.Contains(tag) || ShengLianPower.IsRefinement(tag))).ToArray();
            if (products.Any(c => Fits(card, c))) yield return card;
        }
    }

    // The two event entrances are still solo-only. Do not widen Pilgrimage.Solo:
    // shops, investigations and event rewards rely on that contract as well.
    internal static bool CanOffer(Player player) => Pilgrimage.Solo(player) && CanOfferAtCamp(player);
    internal static bool CanOfferAtCamp(Player player) => !Open.Contains(player) && Sources(player).Any();

    internal static CardModel[] Targets(Player player, CardModel source) =>
        RefiningRestSite.CanOfferFurnace(player) && player.Creature.IsAlive && Material(player, source)
            ? Products(player).Where(c => Fits(source, c)).ToArray() : [];

    internal static Batch? Plan(Player player, CardModel source, CardTag path, CardModel target, bool boost = false)
    {
        if (!target.IsCanonical || (path != GuZhenRenTags.GuChongDao && !Pilgrimage.Paths().Any(p => p.Tag == path))) return null;
        var options = Targets(player, source).Where(c => c.Rarity == target.Rarity &&
            Matches(c, path)).ToArray();
        if (!options.Contains(target)) return null;
        var others = options.Where(c => c.Id != target.Id).ToArray();
        bool Vital(CardTag tag) => player.Deck.Cards.Any(c => c is AbstractBenMingGuCard &&
            GuZhenRenTagRules.HasEffectiveTag(c, tag));
        var odds = Odds.For(boost || Vital(ExpansionDaoTags.LianDao),
            Vital(GuZhenRenTags.YunDao) || Core.Ascension.Secondary(player) == GuZhenRenTags.YunDao,
            player.Deck.Cards.Any(c => c != source && Material(player, c) && Matches(c, path)),
            others.Length > 0);
        return new(source, source.CurrentUpgradeLevel, path, target, others, odds, player.RunState.TotalFloor, boost);
    }

    internal static Task<bool> TryOpen(Player player, bool boost = false) =>
        Pilgrimage.Solo(player) ? Choose(player, boost, camp: false) : Task.FromResult(false);
    internal static Task<bool> TryAtCamp(Player player) => Choose(player, boost: false, camp: true);

    private static async Task<bool> Choose(Player player, bool boost, bool camp)
    {
        if (!Open.Add(player)) return false;
        try
        {
            var prefs = CampSelection.Prefs(new LocString("card_selection", "GZR_KZB_FURNACE_SOURCE"));
            while (true)
            {
                var sources = Sources(player).ToArray();
                if (sources.Length == 0) return false;
                var source = (await CardSelectCmd.FromDeckGeneric(player, prefs, sources.Contains)).FirstOrDefault();
                if (source == null || !sources.Contains(source)) return false;
                var batch = await ChooseBatch(player, source, boost);
                if (batch != null) return await Commit(player, batch, camp);
            }
        }
        finally { Open.Remove(player); }
    }

    // Each loop owns one decision. Back discards just that decision, keeping
    // the physical core and, on the odds page, the previously selected path.
    private static async Task<Batch?> ChooseBatch(Player player, CardModel source, bool boost)
    {
        var targets = Targets(player, source);
        var paths = Menu(targets);
        var context = new BlockingPlayerChoiceContext();
        var pathPrefs = CampSelection.Prefs(new LocString("card_selection", "GZR_KZB_FURNACE_PATH"));
        var targetPrefs = CampSelection.Prefs(new LocString("card_selection", "GZR_KZB_FURNACE_TARGET"));
        while (await Pilgrimage.Pick(context, player, paths.Select(p => p.Card), pathPrefs) is { } chosen)
        {
            if (paths.Where(p => p.Card == chosen).ToArray() is not [var selected]) return null;
            if (selected.Card is not AbstractBenMingGuCard)
            {
                if (Plan(player, source, selected.Tag, selected.Card, boost) is not { } direct) return null;
                if (await Confirm(context, player, direct)) return direct;
                continue;
            }
            while (await Pilgrimage.Pick(context, player, selected.Products, targetPrefs) is { } target)
            {
                if (Plan(player, source, selected.Tag, target, boost) is not { } batch) return null;
                if (await Confirm(context, player, batch)) return batch;
            }
        }
        return null;
    }

    internal static LocString Prompt(Batch batch)
    {
        var prompt = new LocString("card_selection", "GZR_KZB_FURNACE_CONFIRM");
        prompt.Add("Source", batch.Source.Title);
        prompt.Add("Target", batch.Target.Title);
        prompt.Add("Hit", batch.Chances.Hit);
        prompt.Add("Miss", batch.Chances.Miss);
        prompt.Add("Fail", batch.Chances.Fail);
        return prompt;
    }

    private static async Task<bool> Confirm(PlayerChoiceContext context, Player player, Batch batch)
    {
        var trial = player.RunState.CreateCard(ModelDb.Card<FurnaceTrial>(), player);
        try
        {
            var prefs = CampSelection.Prefs(Prompt(batch));
            var decision = await CardSelectCmd.FromSimpleGrid(context, [trial], player, prefs);
            return decision.SequenceEqual([trial]);
        }
        finally { player.RunState.RemoveCard(trial); }
    }

    // Stable even across a reload. Picking other cards or opening previews does
    // not advance this roll, the parent's reward stream or the combat streams.
    internal static Rng Stream(Player player, bool camp)
    {
        var run = player.RunState;
        // Only a successful camp choice may advance a repeat use on the same
        // floor. Never use preview counts, deck order or other removals as a salt.
        var spent = camp ? run.CurrentMapPointHistoryEntry?.GetEntry(player.NetId).RestSiteChoices
            .Count(id => id == FurnaceRestSiteOption.Id) ?? 0 : 0;
        // Do not reveal a teammate's roll when the first player commits. Keep
        // the single-player seed unchanged, including already saved runs.
        var owner = camp && run.Players.Count > 1 ? $".{player.NetId}" : "";
        return new Rng(run.Rng.Seed, $"GZR_KZB.furnace.{(camp ? "camp" : "event")}.{run.TotalFloor}.{spent}{owner}");
    }

    private static bool AcceptedResult(Player player, CardModel source, CardModel reward, CardPileAddResult result)
    {
        var added = result.cardAdded;
        if (reward is not SpentGuMaterial)
            return added.Id == reward.Id && Ordinary(added) && Fits(source, added) &&
                (!Immortal(added) || player.Deck.Cards.Count(c => c.Id == added.Id) == 1);
        if (added is SpentGuMaterial) return added.IsRemovable;

        // A failed roll still spends the core when Feng Xiong Hua Ji turns the
        // curse into a random card. Trust the actual replacement chain, not mere
        // possession of the relic. An egg may upgrade the replacement afterwards.
        return result.modifyingModels is [Parent.Relics.FengXiongHuaJi luck, ..] && luck.Owner == player &&
            result.modifyingModels.Skip(1).All(m => m is MoltenEgg or ToxicEgg or FrozenEgg) &&
            Tier(added) > 0 && player.Character.CardPool.AllCards.Contains(added.CanonicalInstance);
    }

    internal static async Task<bool> Commit(Player player, Batch batch, bool camp)
    {
        if (!camp && !Pilgrimage.Solo(player)) return false;
        var source = batch.Source;
        var current = Plan(player, source, batch.Path, batch.Target, batch.Boost);
        if (current == null || current.Level != batch.Level || current.Floor != batch.Floor ||
            current.Chances != batch.Chances || !current.Others.SequenceEqual(batch.Others)) return false;

        var reward = current.Draw(Stream(player, camp));
        var before = player.Deck.Cards.ToHashSet();
        var card = player.RunState.CreateCard(reward, player);
        try
        {
            // Hook.ShouldAddToDeck (including curse protection) has the final say.
            // Never take the core first, or delete an existing lookalike to undo a refusal.
            var result = await CardPileCmd.Add(card, PileType.Deck);
            var added = result.cardAdded;
            if (!result.success || added.Pile != player.Deck || before.Contains(added)) return false;
            bool valid = (camp ? RefiningRestSite.CanOfferFurnace(player) : Pilgrimage.Solo(player)) &&
                player.Creature.IsAlive && Material(player, source) &&
                source.CurrentUpgradeLevel == current.Level && player.RunState.TotalFloor == current.Floor &&
                added.Owner == player && player.Deck.Cards.Contains(added) && AcceptedResult(player, source, reward, result);
            if (valid) await ExtensionRecipeCraftSystem.ConsumeIngredients([source]);
            if (!valid || player.Deck.Cards.Contains(source))
            {
                await ExtensionRecipeCraftSystem.ConsumeIngredients([added]);
                return false;
            }
            if (LocalContext.IsMe(player)) SaveManager.Instance.MarkCardAsSeen(added);
            if (!player.DiscoveredCards.Contains(added.Id)) player.DiscoveredCards.Add(added.Id);
            added.Pile?.InvokeCardAddFinished();
            CardCmd.PreviewCardPileAdd([result], 2f);
            return true;
        }
        finally
        {
            // Rejections and egg replacement both leave the requested instance detached.
            if (card.Pile == null && player.RunState.ContainsCard(card)) player.RunState.RemoveCard(card);
        }
    }
}
