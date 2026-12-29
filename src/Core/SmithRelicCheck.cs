#if COMBAT_CHECK
using Godot;
using GZR_KZB.Cards;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.CardRewardAlternatives;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.RestSite;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.TestSupport;

namespace GZR_KZB.Core;

internal static class SmithRelicCheck
{
    // Observe what the upgrade screen actually receives. Never submit fewer cards
    // than required: the real multi-preview cannot confirm a partial selection.
    private sealed class Picker : ICardSelector
    {
        internal int Calls, Available, Min, Max;
        internal CardModel[] Selected = [];

        public Task<IEnumerable<CardModel>> GetSelectedCards(IEnumerable<CardModel> options, int minSelect, int maxSelect)
        {
            var cards = options.ToArray();
            Calls++;
            (Available, Min, Max) = (cards.Length, minSelect, maxSelect);
            Selected = cards.Length < maxSelect ? [] : cards.Take(maxSelect).ToArray();
            return Task.FromResult<IEnumerable<CardModel>>(Selected);
        }

        public CardRewardSelection GetSelectedCardReward(IReadOnlyList<CardCreationResult> options,
            IReadOnlyList<CardRewardAlternative> alternatives) => throw new InvalidOperationException("Unexpected smith reward");
    }

    // Last fixture in the isolated future run. Four different cards leave exactly
    // three after an ordinary smith and one after a double smith.
    internal static async Task Run(Player player, RunState run)
    {
        var manager = RunManager.Instance;
        if (!TestMode.IsOn || manager.ShouldSave || player.GetRelic<Parent.Relics.XianGuCanHai>() != null ||
            player.GetRelic<Parent.Relics.CunGuangYin>() != null)
            throw new InvalidOperationException("Smith relics: expected an unsaved run without either relic");
        var sync = manager.RestSiteSynchronizer;
        var deck = player.Deck;
        foreach (var card in deck.Cards.Where(c => c.IsUpgradable || c is YinYunGu).ToArray())
            deck.RemoveInternal(card, silent: true);
        var original = run.CreateCard<YinYunGu>(player);
        await CardPileCmd.Add(original, PileType.Deck, skipVisuals: true);
        deck.AddInternal(run.CreateCard<RiGu>(player), silent: true);
        deck.AddInternal(run.CreateCard<NianGu>(player), silent: true);
        deck.AddInternal(run.CreateCard<ChaYunGu>(player), silent: true);
        var failures = new List<string>();
        int Charges() => player.GetRelic<Parent.Relics.XianGuCanHai>()?.Counter ?? -1;
        IReadOnlyList<RestSiteOption> Options() => sync.GetOptionsForPlayer(player);

        async Task Duplicate(string stage, int expectedBefore)
        {
            int before = Charges();
            var duplicate = run.CreateCard<YinYunGu>(player);
            await CardPileCmd.Add(duplicate, PileType.Deck, skipVisuals: true);
            var copies = deck.Cards.OfType<YinYunGu>().ToArray();
            GD.Print($"[CombatCheck] Smith {stage}: YinYunGu={copies.Length}, charges={before}->{Charges()} (-1=absent)");
            if (before != expectedBefore || Charges() != 1 || copies.Length != 1 || copies[0] != original)
                failures.Add(stage + " duplicate did not yield exactly one charge and keep the original");
        }

        async Task Smith(string stage, int available, int expected, int chargesAfter)
        {
            var picker = new Picker();
            using var scope = CardSelectorStack.SetTestSelector(picker);
            var index = Options().ToList().FindIndex(o => o is SmithRestSiteOption && o.IsEnabled);
            int before = Charges();
            bool success = index >= 0 && await sync.ChooseLocalOption(index);
            var upgraded = picker.Selected.Count(c => c.IsUpgraded && deck.Cards.Contains(c));
            var left = FutureCampCheck.Visible(Options()).OfType<SmithRestSiteOption>().Count(o => o.IsEnabled);
            GD.Print($"[CombatCheck] Smith {stage}: available={picker.Available}, min/max={picker.Min}/{picker.Max}, " +
                $"success={success}, upgraded={upgraded}, charges={before}->{Charges()}, enabled smiths={left}");
            if (!success || picker.Calls != 1 || picker.Available != available || picker.Min != expected ||
                picker.Max != expected || upgraded != expected || deck.UpgradableCardCount != available - expected ||
                Charges() != chargesAfter || left != (before > 0 && available > expected ? 1 : 0))
                failures.Add($"{stage}: {picker.Available} candidates, requested {picker.Min}..{picker.Max}, upgraded {upgraded}");
        }

        sync.BeginRestSite();
        await Smith("ordinary", 4, 1, -1);
        sync.BeforeLocalRestSiteExited();
        await Duplicate("first", -1);
        await RelicCmd.Obtain<Parent.Relics.CunGuangYin>(player);
        var remains = player.GetRelic<Parent.Relics.XianGuCanHai>()!.DynamicDescription.GetFormattedText();
        var inch = player.GetRelic<Parent.Relics.CunGuangYin>()!.DynamicDescription.GetFormattedText();
        if (!remains.Contains("每只补充1次") || remains.Contains('{') || !inch.Contains("同一次锻造"))
            failures.Add($"missing smith descriptions: {remains} / {inch}");
        sync.BeginRestSite();
        await Smith("CunGuangYin", 3, 2, 0);
        await Duplicate("refill", 0);
        await Smith("CunGuangYin last card", 1, 1, 0);
        sync.BeforeLocalRestSiteExited();
        deck.AddInternal(run.CreateCard<LingChiGu>(player), silent: true);
        deck.AddInternal(run.CreateCard<LangHunGu>(player), silent: true);
        sync.BeginRestSite();
        await Smith("CunGuangYin exactly two", 2, 2, 0);
        sync.BeforeLocalRestSiteExited();
        if (failures.Count > 0) throw new InvalidOperationException("Smith relics: " + string.Join("; ", failures));
    }
}
#endif
