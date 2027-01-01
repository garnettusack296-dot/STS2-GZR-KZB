#if COMBAT_CHECK
using System.Text.Json;
using Godot;
using GZR_KZB.Cards;
using GZR_KZB.Relics;
using GZR_KZB.Shazhao;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.CardRewardAlternatives;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Encounters.Mocks;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Saves.Runs;
using MegaCrit.Sts2.Core.TestSupport;
using Malaise = MegaCrit.Sts2.Core.Models.Cards.Malaise;

namespace GZR_KZB.Core;

internal static class QiHeirloomCheck
{
    private static void Check(bool ok, string reason)
    {
        if (!ok) throw new InvalidOperationException("Qi heirlooms: " + reason);
    }

    internal static async Task Run(Player p, CombatState combat, RunState run)
    {
        var models = ModelDb.AllRelics.OfType<QiHeirloom>().ToArray();
        var allow = MainDaoResonanceSystem.WithHeirlooms(_ => true, [ExpansionDaoTags.QiDao]);
        var other = MainDaoResonanceSystem.WithHeirlooms(_ => true, [GuZhenRenTags.JianDao]);
        var veto = MainDaoResonanceSystem.WithHeirlooms(_ => false, [ExpansionDaoTags.QiDao]);
        Check(models.Length == 6 && models.All(r => allow(r) && !other(r) && !veto(r) &&
            r.Rarity is RelicRarity.Common or RelicRarity.Uncommon or RelicRarity.Rare), "registration or path filter");
        var ctx = new ThrowingPlayerChoiceContext();
        var s = p.PlayerCombatState!;
        var body = p.Creature;
        var enemy = combat.Enemies.Single();
        var selector = new TestCardSelector();
        async Task<T> Put<T>(PileType pile = PileType.Draw) where T : CardModel
        {
            var card = combat.CreateCard<T>(p);
            await CardPileCmd.Add(card, pile, CardPilePosition.Bottom, skipVisuals: true);
            return card;
        }
        async Task Clear()
        {
            if (s.AllCards.Any()) await CardPileCmd.RemoveFromCombat(s.AllCards.ToArray(), skipVisuals: true);
            if (body.Block > 0) await CreatureCmd.LoseBlock(ctx, body, body.Block, null);
        }
        async Task Hide(params int[] indices)
        {
            selector.PrepareToSelect(indices);
            Check(QiAction.Submit(p, QiCommand.Hide), "hide not queued");
            await RunManager.Instance.ActionExecutor.FinishedExecutingActions().WaitAsync(TimeSpan.FromSeconds(4));
        }

        await Clear();
        Check(!QiHeirlooms.CanHide(p), "Hide without scales");
        await RelicCmd.Obtain<QiIron>(p);
        await RelicCmd.Obtain<QiOrchid>(p);
        await RelicCmd.Obtain<QiDragon>(p);
        await RelicCmd.Obtain<QiLion>(p);
        var scale = await RelicCmd.Obtain<QiScale>(p);
        await CreatureCmd.SetCurrentHp(body, body.MaxHp - 8);
        await QiSea.Swallow(ctx, p, [await Put<StartQiFist>()]);
        Check(body.Block == 0, "attack spent Iron");
        for (int i = 0; i < 6; i++) await Put<StartStoneSkin>();
        await QiSea.Swallow(ctx, p, s.DrawPile.Cards);
        Check(body.Block == 4 && QiSea.Count(p) == 7 && body.CurrentHp == body.MaxHp - 8, "skill batch or premature bloom");
        var eighth = await Put<StartStoneSkin>();
        await QiSea.Swallow(ctx, p, [eighth]);
        await QiSea.Release(ctx, p, [eighth]);
        await QiSea.Swallow(ctx, p, [eighth]);
        Check(body.Block == 4 && body.CurrentHp == body.MaxHp - 5, "re-entry retriggered Iron or Orchid");
        var bank = QiSea.Held(p).ToArray();
        await QiSea.Release(ctx, p, bank);
        Check(body.GetPowerAmount<StrengthPower>() == 0, "non-Exhale release granted Strength");
        await QiSea.Swallow(ctx, p, bank.Take(5));
        int hp = enemy.CurrentHp;
        await QiSea.ManualVent(ctx, p, enemy, false);
        Check(body.GetPowerAmount<StrengthPower>() == 1 && hp - enemy.CurrentHp == 15, "five-card Exhale");
        await Clear();
        using (CardSelectorStack.SetTestSelector(selector))
        {
            await Put<StartQiGuard>();
            await Put<StartQiFist>();
            QiSea.Grant(p, 1);
            selector.PrepareToSelect(Array.Empty<int>());
            await QiSea.ManualInhale(ctx, p);
            Check(!QiSea.HasInhaled(p) && QiSea.Charges(p) == 1, "cancel spent the first Inhale");
            selector.PrepareToSelect(new[] { 0 });
            await QiSea.ManualInhale(ctx, p);
            Check(QiSea.Charges(p) == 1 && s.Hand.Cards.Count == 1, "empty first Inhale not refunded");
            await QiSea.ManualInhale(ctx, p);
            Check(QiSea.Charges(p) == 0 && s.Hand.Cards.Count == 2, "Dragon refunded twice");
            await Clear();
            var twin = await Put<StartStoneSkin>(PileType.Hand);
            var hidden = await Put<StartStoneSkin>(PileType.Hand);
            scale.IsMelted = true;
            Check(!QiHeirlooms.CanHide(p), "melted scale");
            scale.IsMelted = false;
            await Hide();
            Check(QiHeirlooms.CanHide(p) && QiSea.Count(p) == 0, "cancelled Hide spent the turn");
            await Hide(1);
            Check(twin.Pile == s.Hand && QiSea.Held(p).Single() == hidden && !QiAction.Submit(p, QiCommand.Hide), "wrong twin or second Hide");
            for (int i = 0; i < 6; i++) await Put<StartQiFist>();
            await CombatSmokeCheck.NextPlayerTurn(p, combat);
            Check(hidden.Pile == s.Hand && hidden.EnergyCost.GetResolved() == 0 && s.Hand.Cards.Count == 6 &&
                s.AllCards.Count() == 8 && twin.Pile == s.DiscardPile && QiSea.Count(p) == 0, "hidden card was copied or replaced a draw");
            var (energy, stars) = await hidden.SpendResources();
            await hidden.OnPlayWrapper(ctx, null, false, new ResourceInfo { EnergySpent = energy, EnergyValue = energy,
                StarsSpent = stars, StarValue = stars }, true).WaitAsync(TimeSpan.FromSeconds(4));
            await CardPileCmd.Add(hidden, PileType.Hand, skipVisuals: true);
            Check(energy == 0 && hidden.EnergyCost.GetResolved() == 1, "free first play did not expire");
            await Clear();
            await Put<StartStoneSkin>();
            await Put<StartQiFist>();
            await Put<StartQiFist>();
            selector.PrepareToSelect(new[] { 1 });
            await QiSea.Inhale(ctx, p);
            await QiSea.Inhale(ctx, p);
            Check(QiSea.Count(p) == 1 && body.Block == 4 && QiSea.Charges(p) == 0,
                "Iron failed to reset or the second Inhale incorrectly triggered Dragon");
            await Clear();
            var early = await Put<StartQiGuard>(PileType.Hand);
            await Hide(0);
            await QiSea.Swallow(ctx, p, [await Put<StartQiFist>(), await Put<StartQiFist>(), await Put<StartQiFist>()]);
            await QiSea.ManualVent(ctx, p, enemy, false);
            Check(early.Pile == s.DiscardPile && body.GetPowerAmount<StrengthPower>() == 1, "four-card Exhale granted Strength");
            await QiSea.Swallow(ctx, p, [early]);
            for (int i = 0; i < 6; i++) await Put<StartQiFist>();
            await CombatSmokeCheck.NextPlayerTurn(p, combat);
            Check(QiSea.Held(p).Single() == early && early.EnergyCost.GetResolved() == 1, "left and re-entered card still counted as hidden");
            await Clear();
            var full = await Put<StartQiGuard>(PileType.Hand);
            await Hide(0);
            await Put<StartQiFist>(); // no stranded-sea rescue
            while (s.Hand.Cards.Count < CardPile.MaxCardsInHand) await Put<StartQiFist>(PileType.Hand);
            s.IncrementTurnNumber();
            await Hook.BeforeHandDraw(combat, p, ctx);
            Check(QiSea.Held(p).Single() == full && s.Hand.Cards.Count == CardPile.MaxCardsInHand &&
                full.EnergyCost.GetResolved() == 1, "full hand moved or discounted the hidden card");
            await CardPileCmd.Add(s.Hand.Cards[0], PileType.Draw, skipVisuals: true);
            await Hook.BeforeHandDraw(combat, p, ctx);
            Check(QiSea.Held(p).Single() == full, "full-hand retrieval deferred");
            Check(!QiHeirlooms.Discountable(await Put<Malaise>()) && !QiHeirlooms.Discountable(await Put<QiWall>()) &&
                !QiHeirlooms.Discountable(await Put<XiaoJiaZiQiGu>()) && !QiHeirlooms.Discountable(await Put<ZhaoQiGu>()) &&
                !QiHeirlooms.Discountable(await Put<TouShengXianGu>()), "X, move, Vital Gu, Power or 3-cost discount");
        }
        GD.Print("[CombatCheck] Qi heirlooms: 7/8, 4/5, first Inhale, Hide queue, twins, early release, full hand and free play passed");
        await Legacy(p, run);
    }

    private sealed class Pick(CardModel? chosen) : ICardSelector
    {
        internal readonly List<CardModel[]> Menus = [];
        public Task<IEnumerable<CardModel>> GetSelectedCards(IEnumerable<CardModel> options, int minSelect, int maxSelect)
        {
            var cards = options.ToArray();
            Check(minSelect == 0 && maxSelect == 1, "must be optional");
            Menus.Add(cards);
            return Task.FromResult<IEnumerable<CardModel>>(chosen == null ? [] : [cards.Single(c => c.DeckVersion == chosen)]);
        }
        public CardRewardSelection GetSelectedCardReward(IReadOnlyList<CardCreationResult> options,
            IReadOnlyList<CardRewardAlternative> alternatives) => throw new InvalidOperationException("unexpected reward");
    }

    private static async Task Legacy(Player p, RunState run)
    {
        var ctx = new ThrowingPlayerChoiceContext();
        var info = JsonSerializationUtility.GetTypeInfo<SerializablePlayer>();
        string Save() => JsonSerializer.Serialize(p.ToSerializable(), info);
        void Load(string data) => p.SyncWithSerializedPlayer(JsonSerializer.Deserialize(data, info)!);
        var first = run.CreateCard<StartQiGuard>(p);
        var second = run.CreateCard<StartQiGuard>(p);
        var extra = run.CreateCard<StartQiFist>(p);
        foreach (CardModel card in new CardModel[] { first, second, extra }) p.Deck.AddInternal(card, silent: true);
        int size = p.Deck.Cards.Count;
        Check(!Save().Contains("GZR_KZB_QiLegacy"), "unmarked cards acquired save data");
        var legacy = await RelicCmd.Obtain<QiLegacy>(p);
        var combat = await CombatSmokeCheck.EnterEncounter<MockMonsterEncounter>(run);
        var s = p.PlayerCombatState!;
        CardModel Active(CardModel source) => s.AllCards.Single(c => c.DeckVersion == source);
        var temp = combat.CreateCard<StartQiGuard>(p);
        await CardPileCmd.Add(temp, PileType.Discard, skipVisuals: true);
        await QiSea.Swallow(ctx, p, [temp, Active(second), Active(extra)]);
        Check(QiSea.Count(p) == 3 && !QiSea.Held(p).Contains(Active(first)), "legacy fixture");
        if (run.CurrentMapPointHistoryEntry == null)
            run.AppendToMapPointHistory(MapPointType.Monster, RoomType.Monster, combat.Encounter?.Id);
        await CreatureCmd.Kill(combat.Enemies.Single());
        await CombatManager.Instance.CheckWinCondition().WaitAsync(TimeSpan.FromSeconds(5));
        Check(legacy.LegacyPending && !CombatManager.Instance.IsInProgress, "victory missed the sea before pile cleanup");
        var saved = Save();
        Check(saved.Split("GZR_KZB_QiLegacy").Length == 3, "expected only two marked originals");

        async Task<Pick> Open(CardModel? choice)
        {
            var picker = new Pick(choice);
            using var selection = CardSelectorStack.SetTestSelector(picker);
            combat = await CombatSmokeCheck.EnterEncounter<MockMonsterEncounter>(run);
            s = p.PlayerCombatState!;
            await Hook.BeforeHandDraw(combat, p, ctx);
            Check(!p.GetRelic<QiLegacy>()!.LegacyPending && !Save().Contains("GZR_KZB_QiLegacy"), "stale legacy markers");
            return picker;
        }
        Load(saved);
        var chosen = p.Deck.Cards.OfType<StartQiGuard>().Last();
        var grid = await Open(chosen);
        Check(grid.Menus.Single().Select(c => c.DeckVersion).SequenceEqual([chosen, p.Deck.Cards.OfType<StartQiFist>().Last()]) &&
            QiSea.Held(p).Single() == Active(chosen) && p.Deck.Cards.Count == size && s.AllCards.Count() == size &&
            s.Hand.Cards.Count == 5 && p.Creature.Block == 4, "wrong original, extra prompt, duplicate or missed Iron on opening");
        Load(saved);
        grid = await Open(null);
        Check(grid.Menus.Count == 1 && QiSea.Count(p) == 0, "cancel retried or auto-picked");
        Load(saved);
        var wax = p.GetRelic<QiLegacy>()!;
        wax.IsWax = true;
        await RelicCmd.Melt(wax);
        Check(!Save().Contains("GZR_KZB_QiLegacy"), "melting left markers on permanent cards");
        Load(saved);
        await CardPileCmd.RemoveFromDeck(p.Deck.Cards.OfType<StartQiGuard>().Last(), showPreview: false);
        await CardPileCmd.RemoveFromDeck(p.Deck.Cards.OfType<StartQiFist>().Last(), showPreview: false);
        grid = await Open(null);
        Check(grid.Menus.Count == 0 && QiSea.Count(p) == 0 && p.Deck.Cards.Count == size - 2, "removed original replaced by a twin");
        GD.Print("[CombatCheck] Qi Legacy: real victory, two marked originals, JSON round trip, one opening choice, cancel and removal passed");
    }
}
#endif
