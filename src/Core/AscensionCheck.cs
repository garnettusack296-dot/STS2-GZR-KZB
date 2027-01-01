#if COMBAT_CHECK
using System.Text.Json;
using Godot;
using GZR_KZB.Cards;
using GZR_KZB.Recipes;
using GZR_KZB.Relics;
using GZR_KZB.Shazhao;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Combat.History.Entries;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.CardRewardAlternatives;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Encounters.Mocks;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Saves.Runs;
using MegaCrit.Sts2.Core.TestSupport;

namespace GZR_KZB.Core;

internal static class AscensionCheck
{
    private static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException("Ascension: " + message);
    }

    // Observe the actual owned previews handed to the game's grid. Extra
    // prompts (including a second prompt after a reload) fail this fixture.
    internal sealed class Picker(Player player, Func<CardModel[], CardModel?>[] answers) : ICardSelector
    {
        internal readonly List<CardModel[]> Screens = [];
        internal bool Valid = true;

        public Task<IEnumerable<CardModel>> GetSelectedCards(IEnumerable<CardModel> options, int minSelect, int maxSelect)
        {
            var cards = options.ToArray();
            Valid &= minSelect == 0 && maxSelect == 1 && cards.Length > 0 &&
                cards.All(c => c.IsMutable && c.Owner == player && c.Pile == null && c.DeckVersion == null);
            var index = Screens.Count;
            Screens.Add(cards);
            var pick = index < answers.Length ? answers[index](cards) : null;
            return Task.FromResult<IEnumerable<CardModel>>(pick == null ? [] : [pick]);
        }

        public CardRewardSelection GetSelectedCardReward(IReadOnlyList<CardCreationResult> options,
            IReadOnlyList<CardRewardAlternative> alternatives) => throw new InvalidOperationException("Unexpected card reward");
    }

    internal static async Task Run(Player player, CombatState combat, RunState run)
    {
        var manager = RunManager.Instance;
        Check(TestMode.IsOn && !manager.ShouldSave && combat.Encounter is MockMonsterEncounter && run.Players.Single() == player,
            "requires the isolated unsaved test run");
        manager.CleanUp();
        try
        {
            (player, run) = OpeningDeckCheck.Fresh(seed: "INQUIRY");
            manager.SetUpNewSingleplayer(run, false);
            await OpeningDeckCheck.Add(player, ModelDb.Card<ShaGu>());
            Check(Pilgrimage.Solo(player) && player.Deck.Cards.OfType<ShaGu>().Count() == 1, "standard opening");
            await CheckChoices(player, run);
            manager.CleanUp();
            (player, run) = OpeningDeckCheck.Fresh(seed: "QIINQUIRY");
            manager.SetUpNewSingleplayer(run, false);
            await OpeningDeckCheck.Add(player, ModelDb.Card<XiaoJiaZiQiGu>());
            Check(QiInheritance.HasVital(player), "Qi opening");
            await CheckChoices(player, run);
        }
        finally { manager.CleanUp(); }
    }

    private static async Task CheckChoices(Player player, RunState run)
    {
        var info = JsonSerializationUtility.GetTypeInfo<SerializablePlayer>();
        string Save() => JsonSerializer.Serialize(player.ToSerializable(), info);
        void Load(string data) => player.SyncWithSerializedPlayer(JsonSerializer.Deserialize(data, info)!);
        AscensionSeal Seal() => player.Relics.OfType<AscensionSeal>().Single();
        void Add<T>() where T : CardModel => player.Deck.AddInternal(run.CreateCard<T>(player), silent: true);
        async Task<List<CardModel[]>> Open(params Func<CardModel[], CardModel?>[] answers)
        {
            var picker = new Picker(player, answers);
            using var scope = CardSelectorStack.SetTestSelector(picker);
            var state = await CombatSmokeCheck.EnterEncounter<MockMonsterEncounter>(run);
            Check(picker.Valid && picker.Screens.Count == answers.Length,
                $"unexpected grid(s): {picker.Screens.Count}/{answers.Length} at rank {Pilgrimage.Rank(player)}");
            Check(!player.Deck.Cards.OfType<PilgrimageChoice>().Any() && !player.PlayerCombatState!.AllCards.OfType<PilgrimageChoice>().Any(),
                "a menu card entered a pile");
            if (run.CurrentMapPointHistoryEntry == null)
                run.AppendToMapPointHistory(MapPointType.Monster, RoomType.Monster, state.Encounter?.Id);
            return picker.Screens;
        }
        async Task Win()
        {
            var room = (CombatRoom)run.CurrentRoom!;
            foreach (var enemy in room.CombatState.Enemies.ToArray()) await CreatureCmd.Kill(enemy);
            await CombatManager.Instance.CheckWinCondition().WaitAsync(TimeSpan.FromSeconds(5));
            Check(room.IsPreFinished && !CombatManager.Instance.IsInProgress, "victory did not finish");
        }

        var qi = QiInheritance.HasVital(player);
        foreach (var suffix in new[] { "CHOOSE", "STUDY", "PATH", "BRANCH", "FORMULA", "MATERIAL", "QI_LAND" })
            Check(new LocString("card_selection", "GZR_KZB_INQUIRY_" + suffix).Exists(), "missing prompt " + suffix);
        if (player.GetRelic<Parent.Relics.AbstractKongQiaoRelic>() is { } initial) await RelicCmd.Remove(initial);
        var fifth = await RelicCmd.Obtain<Parent.Relics.KongQiao5>(player);
        fifth.Xp = 5;
        fifth.TribulationState = 1; // Parent's pending state, not a direct call to our award code.
        await Open();
        Check(Pilgrimage.Rank(player) == 5 && player.GetRelic<AscensionSeal>() == null &&
            player.Creature.HasPower<PlayerTribulationPower>(), "rank five or tribulation changed");
        await Win();
        Check(player.GetRelic<Parent.Relics.XianQiao6>() is { MaxHpBonusApplied: 6 } && Seal().InquiryPending &&
            Seal().QiLandPending == qi && player.Deck.Cards.OfType<AbstractBenMingGuCard>().Single().Rank == 6,
            "victory, aperture, HP or Vital Gu synchronization");
        var boundary = Save();
        var size = player.Deck.Cards.Count;
        Load(boundary);
        var menu = await Open(_ => null);
        Check(Seal().InquiryPending && player.Deck.Cards.Count == size && menu[0].OfType<InquiryStudy>().Any() &&
            menu[0].OfType<InquiryBranch>().Any() && menu[0].OfType<InquiryFormula>().Any() == Pilgrimage.Missing(player).Any(),
            "cancellation or empty formula");
        var primary = Pilgrimage.Primary(player);
        var branch = Pilgrimage.Paths().First(p => !primary.Contains(p.Tag) &&
            Pilgrimage.Pool(player).Any(c => GuZhenRenTagRules.HasEffectiveTag(c, p.Tag)));
        var vitalId = Pilgrimage.PathCard(branch.Tag).Id;
        static CardModel? Branch(CardModel[] cards) => cards.OfType<InquiryBranch>().FirstOrDefault();
        CardModel? Path(CardModel[] cards) => cards.FirstOrDefault(c => c.Id == vitalId);
        await Open(Branch, Path, _ => null);
        Check(Seal().InquiryPending && Ascension.Secondary(player) == null && player.Deck.Cards.Count == size, "partial branch on cancel");
        if (qi)
        {
            var menus = await Open(Branch, Path, cards => cards.Last(), _ => null);
            Check(menus[3] is [InquiryXiDi, InquiryHuDi] && Seal() is { InquiryPending: false, QiLandPending: true } &&
                Ascension.Secondary(player) == branch.Tag && !player.Relics.OfType<QiLand>().Any() &&
                player.Deck.Cards.Count == size + 1, "Qi replaced the branch or cancelled both claims");
            var pending = Save();
            Load(pending);
            await Open(cards => cards.OfType<InquiryXiDi>().Single());
            Check(!Seal().QiLandPending && Ascension.Secondary(player) == branch.Tag &&
                player.GetRelic<XiDi>() is { MoveGranted: true } && player.GetRelic<HuDi>() == null &&
                player.Deck.Cards.OfType<XiXi>().Count() == 1 && !player.PlayerCombatState!.AllCards.OfType<XiXi>().Any(),
                "Qi choice, deferred permanent move or secondary path");
            Load(Save());
            await Open();
            Check(player.PlayerCombatState!.AllCards.OfType<XiXi>().Single().DeckVersion == player.Deck.Cards.OfType<XiXi>().Single() &&
                player.GetRelic<XiDi>() is { MoveGranted: true } && !Seal().QiLandPending, "lost or repeated move on next combat");

            // Fork the same isolated save. Existing domain, pre-existing move
            // and two completed domains must not open a misleading second grid.
            Load(pending);
            await RelicCmd.Obtain<XiDi>(player);
            Add<HuAng>();
            await Open();
            Check(player.GetRelic<HuDi>() is { MoveGranted: true } && player.Deck.Cards.OfType<HuAng>().Count() == 1 &&
                player.Relics.OfType<QiLand>().Count() == 2 && !Seal().QiLandPending, "missing domain or duplicate owned move");
            Load(pending);
            await RelicCmd.Obtain<HuDi>(player);
            await RelicCmd.Obtain<XiDi>(player);
            var max = player.Creature.MaxHp;
            await Open();
            Load(Save());
            await Open();
            Check(player.Creature.MaxHp == max + 4 && player.Relics.OfType<QiLand>().Count() == 2 &&
                player.Deck.Cards.Count == size + 3 && !Seal().QiLandPending, "paired-domain consolation paid twice");
            GD.Print("[CombatCheck] Qi ascension: real 5 -> 6, branch and separate domain pending, next-combat move, single and paired ownership passed");
            return;
        }
        var picked = await Open(Branch, Path, cards => cards.LastOrDefault());
        Check(picked[1].All(c => c is AbstractBenMingGuCard) && picked[2].Length is >= 1 and <= 3 &&
            picked[2].All(c => GuZhenRenTagRules.HasEffectiveTag(c, branch.Tag)) &&
            player.Deck.Cards.Count == size + 1 && player.Deck.Cards.Last().Id == picked[2].Last().Id && !Seal().InquiryPending,
            "branch selection or grant");
        Load(Save());
        var text = Seal().DynamicDescription.GetFormattedText();
        Check(Seal().SecondaryPath == branch.Id && Ascension.Secondary(player) == branch.Tag && primary.SetEquals(Pilgrimage.Primary(player)) &&
            text.Contains(Pilgrimage.PathName(branch.Id)) && !text.Contains('{'), "lost or hidden secondary path: " + text);
        CheckResonance(player,run,Seal());
        var sixth = player.GetRelic<Parent.Relics.XianQiao6>()!;
        sixth.Xp = 1;
        sixth.TribulationState = 1;
        await Open();
        await Win();
        Check(Pilgrimage.Rank(player) == 7 && !Seal().InquiryPending && Ascension.Secondary(player) == branch.Tag &&
            player.Deck.Cards.Count == size + 1, "another reward or lost branch at seven");
        GD.Print("[CombatCheck] Ascension: real 5 -> 6 -> 7, two cancellations, secondary path and saved choice passed");

        // Fork only the isolated pre-choice JSON, never a respec in normal play.
        Load(boundary);
        var owned = player.Deck.Cards.Select(c => c.Id).ToHashSet();
        var study = await Open(cards => cards.OfType<InquiryStudy>().FirstOrDefault(), cards => cards.FirstOrDefault());
        Check(study[1].Length is >= 1 and <= 3 && study[1].DistinctBy(c => c.Id).Count() == study[1].Length &&
            study[1].All(c => !owned.Contains(c.Id) && MainDaoResonanceSystem.IsStandardDroppableCard(c) &&
                (primary.Count == 0 || primary.Any(tag => GuZhenRenTagRules.HasEffectiveTag(c, tag)))) &&
            player.Deck.Cards.Count == size + 1 && player.Deck.Cards.Last().Id == study[1][0].Id && !Seal().InquiryPending &&
            Ascension.Secondary(player) == null, "study or Killing fallback");
        if (primary.Count == 0) Check(study[1].Length == 3 && study[1][0].Rarity == CardRarity.Rare, "Killing rare priority");

        Load(boundary);
        Add<GuiLianGu>();
        await RelicCmd.Obtain<RecipeYanDi>(player);
        await RelicCmd.Obtain<Parent.Relics.RecipeJianHenSuoMing>(player);
        static CardModel? Formula(CardModel[] cards) => cards.OfType<InquiryFormula>().FirstOrDefault();
        var formulas = await Open(Formula, cards => cards.OfType<YanDi>().FirstOrDefault(), cards => cards.OfType<GuiHuoGu>().FirstOrDefault());
        Check(formulas[1].OfType<JianHenSuoMing>().Any() && formulas[1].OfType<YanDi>().Count() == 1 &&
            formulas[2].OfType<GuiHuoGu>().Single().IsUpgraded && player.Deck.Cards.OfType<GuiHuoGu>().Single().IsUpgraded &&
            player.Deck.Cards.Count == size + 2 && !Seal().InquiryPending && !player.GetRelic<RecipeYanDi>()!.IsCrafted &&
            !Pilgrimage.Missing(player).Any(x => x.Move is YanDi), "extension formula, upgraded preview or extra material");
        Load(boundary);
        Add<HuiJian>();
        await RelicCmd.Obtain<Parent.Relics.RecipeJianHenSuoMing>(player);
        await Open(Formula, cards => cards.OfType<JianHenSuoMing>().FirstOrDefault(), cards => cards.OfType<FeiJian>().FirstOrDefault());
        Check(player.Deck.Cards.OfType<FeiJian>().Single().IsUpgraded && player.Deck.Cards.Count == size + 2 &&
            !Seal().InquiryPending && !Pilgrimage.Missing(player).Any(x => x.Move is JianHenSuoMing), "native formula or Fei Jian+");
        GD.Print("[CombatCheck] Inquiry: Study, branch, owned native and expansion formulas, missing upgraded ingredients passed");

        Load(boundary);
        // A real legacy save has neither an Inquiry nor retroactive Tribulation Marks.
        player.RemoveRelicInternal(Seal(), silent: true);
        player.RemoveRelicInternal(player.Relics.OfType<TribulationLedger>().Single(), silent: true);
        Add<FeiJian>();
        Add<YangMangBeiHuoYi>();
        Add<BaiHongLueYing>();
        Load(Save());
        await Open();
        Check(!Seal().InquiryPending && Ascension.Secondary(player) == null && player.GetRelic<TribulationLedger>() == null,
            "backfilled inquiry or marks in an old save");
        await CheckPlays(player, ((CombatRoom)run.CurrentRoom!).CombatState);

        player.RemoveRelicInternal(Seal(), silent: true);
        player.RemoveRelicInternal(player.GetRelic<Parent.Relics.XianQiao6>()!, silent: true);
        var fetus = await RelicCmd.Obtain<Parent.Relics.XianTaiGu>(player);
        fetus.CurrentRank = 5;
        fetus.Xp = 4;
        await Win();
        Check(fetus.CurrentRank == 6 && Seal().InquiryPending && player.GetRelic<TribulationLedger>() == null,
            "in-place Sovereign ascent without a trial");
        GD.Print("[CombatCheck] Ascension: passive-only old save and Sovereign in-place ascent passed");
    }

    private static void CheckResonance(Player p, RunState run, AscensionSeal seal)
    {
        var original = seal.SecondaryPath;
        var vital = p.Deck.Cards.OfType<ShaGu>().Single();
        var time = run.CreateCard<GuangYinGu>(p);
        p.Deck.RemoveInternal(vital,silent:true);
        p.Deck.AddInternal(time,silent:true);
        try
        {
            seal.SecondaryPath = "human";
            var options = CardCreationOptions.ForRoom(p,RoomType.Monster).WithFilter(c => c is KeGu or DaXiaGu or CuiHuoGu or WenLuGu);
            CardCreationResult Roll<T>() where T: CardModel => new(run.CreateCard<T>(p));
            var primary = Roll<KeGu>();
            IEnumerable<CardCreationResult> rolls = [Roll<CuiHuoGu>(),primary];
            MainDaoResonanceSystem.CreateForRewardPostfix(p,2,options,ref rolls);
            Check(rolls.First().Card is DaXiaGu && rolls.Last() == primary && !primary.HasBeenModified,
                "secondary failed to fill the off-path slot or displaced Time");
            rolls = [Roll<CuiHuoGu>(),Roll<WenLuGu>()];
            MainDaoResonanceSystem.CreateForRewardPostfix(p,2,options,ref rolls);
            Check(rolls.Count(c => c.Card is KeGu) == 1 && !rolls.Any(c => c.Card is DaXiaGu),"secondary displaced missing primary");
            seal.SecondaryPath = "luck";
            var source = run.CreateCard<CuiHuoGu>(p);
            p.Deck.AddInternal(source,silent:true);
            var wager = FreeFurnace.Plan(p,source,ExpansionDaoTags.LianDao,ModelDb.Card<WenLuGu>());
            Check(wager?.Chances.Fail == 5,"Luck secondary did not protect the furnace");
            p.Deck.RemoveInternal(source,silent:true);
            GD.Print("[CombatCheck] Inquiry: primary protected, secondary matched only spare slot, Luck failure 5% passed");
        }
        finally
        {
            seal.SecondaryPath = original;
            p.Deck.RemoveInternal(time,silent:true);
            p.Deck.AddInternal(vital,silent:true);
        }
    }

    private static async Task CheckPlays(Player player, CombatState combat)
    {
        var context = new ThrowingPlayerChoiceContext();
        var state = player.PlayerCombatState!;
        int Draws() => CombatManager.Instance.History.Entries.OfType<CardDrawnEntry>().Count();
        T Original<T>() where T : CardModel => state.AllCards.OfType<T>().Single(c => c.DeckVersion != null);
        async Task Play(CardModel card, int? cost, int gain = 0, int draws = 0)
        {
            if (card.Pile != state.Hand) await CardPileCmd.Add(card, PileType.Hand, skipVisuals: true);
            var target = card.TargetType == TargetType.AnyEnemy ? combat.Enemies.First() : null;
            Check(card.Pile == state.Hand && card.CanPlayTargeting(target), "cannot play " + card.Id);
            var before = state.Energy;
            var count = Draws();
            ResourceInfo payment = default;
            if (cost != null)
            {
                var (energy, stars) = await card.SpendResources();
                Check(energy == cost, $"{card.Id} paid {energy}, expected {cost}");
                payment = new ResourceInfo { EnergySpent = energy, EnergyValue = energy, StarsSpent = stars, StarValue = stars };
            }
            await card.OnPlayWrapper(context, target, cost == null, payment, true).WaitAsync(TimeSpan.FromSeconds(4));
            Check(state.Energy == before - (cost ?? 0) + gain && Draws() == count + draws,
                $"{card.Id} turn {state.TurnNumber}: energy {before}->{state.Energy}, draws {Draws() - count}");
        }

        await Play(state.AllCards.OfType<QingTiXianYuan>().Single(), 0, gain: 2);
        await PlayerCmd.GainEnergy(10, player);
        await Play(Original<StartStoneSkin>(), 1);
        var native = Original<YangMangBeiHuoYi>();
        await Play(native.CreateClone(), 2);
        await Play(combat.CreateCard<BaiHongLueYing>(player), 1); // No permanent source, like a trial.
        var sword = Original<FeiJian>();
        await Play(sword, null);
        await Play(Original<ShaGu>(), 1, gain: 1);
        await Play(sword, 1);
        await CombatSmokeCheck.NextPlayerTurn(player, combat);
        sword.BaseReplayCount = 1;
        await Play(sword, 1, gain: 1);
        await CombatSmokeCheck.NextPlayerTurn(player, combat);
        await Play(native, 2, gain: 1);
        await CombatSmokeCheck.NextPlayerTurn(player, combat);
        var move = Original<BaiHongLueYing>();
        move.EnergyCost.SetThisTurnOrUntilPlayed(0);
        await Play(move, 0, draws: 1);
        GD.Print("[CombatCheck] Ascension: Essence unchanged, starter, clone, temporary and auto excluded; Vital, replay, native and zero-cost moves passed");
    }
}
#endif
