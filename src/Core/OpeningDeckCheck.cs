#if COMBAT_CHECK
using System.Text.Json;
using Godot;
using GZR_KZB.Cards;
using GZR_KZB.Recipes;
using HarmonyLib;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Acts;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Multiplayer;
using MegaCrit.Sts2.Core.Multiplayer.Game.Lobby;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Saves.Runs;
using MegaCrit.Sts2.Core.TestSupport;
using MegaCrit.Sts2.Core.Unlocks;
using STS2RitsuLib.Networking.ManagedActions;
using AscendersBane = MegaCrit.Sts2.Core.Models.Cards.AscendersBane;

namespace GZR_KZB.Core;

internal static class OpeningDeckCheck
{
    private static void Check(bool test, string what)
    {
        if (!test) throw new InvalidOperationException("Opening: " + what);
    }

    private static readonly Type Coordinator = ParentMod.FindType("Systems.BenMingGuSelectionCoordinator")!;
    private static bool HasPreview(CardModel card) => card.HoverTips.OfType<HoverTip>().Any(t =>
        t.Id.Contains("GZR_KZB_OPENING.title") && t.Description.Contains('×'));

    // Exercise the actual patched workshop commit (including the parent's Max HP cost).
    internal static Task Add(Player p, CardModel vital) => (Task)AccessTools.Method(Coordinator,"AddToDeck")
        .Invoke(null, [new ThrowingPlayerChoiceContext(), p, vital])!;

    private static RunState NewRun(IReadOnlyList<Player> players, GameMode mode, bool custom, string seed)
    {
        LocalContext.NetId = players[0].NetId;
        return RunState.CreateForNewRun(players, [ModelDb.Act<Overgrowth>().ToMutable()], [],
            mode, custom, mode == GameMode.Dread ? 10 : 0, seed);
    }

    internal static (Player, RunState) Fresh(bool custom = false, string seed = "OPENING", GameMode mode = GameMode.Standard)
    {
        var p = Player.CreateForNewRun<FangYuanCharacter>(UnlockState.all, 1);
        return (p, NewRun([p], mode, custom, seed));
    }

    private static string Fingerprint(IEnumerable<CardModel> deck) =>
        string.Join(',', deck.Select(c => $"{c.Id.Entry}:{c.CurrentUpgradeLevel}").Order(StringComparer.Ordinal));

    private static void CheckKillDeck(Player player)
    {
        var deck = player.Deck.Cards;
        Check(deck.Where(c => GuZhenRenTagRules.HasEffectiveTag(c, GuZhenRenTags.ShaDao)).ToList() is [ShaGu],
            "only Sha Gu should have the Killing tag");
        var basics = deck.OfType<OpeningCard>().ToArray();
        bool One<T>(CardTag path) where T : OpeningCard =>
            basics.OfType<T>().Count(c => GuZhenRenTagRules.HasEffectiveTag(c, path)) == 1;
        Check(basics.Length == 9 && One<StartPress>(GuZhenRenTags.ZhiDao) && One<StartFinish>(GuZhenRenTags.JianDao) &&
            One<StartCharge>(GuZhenRenTags.LiDao) && One<StartTakeLot>(GuZhenRenTags.YunDao) &&
            One<StartFocus>(GuZhenRenTags.ZhiDao) && One<StartStoneSkin>(GuZhenRenTags.TuDao) &&
            One<StartIronSkin>(GuZhenRenTags.JinDao) && One<StartForest>(GuZhenRenTags.FengDao) &&
            One<StartResolve>(GuZhenRenTags.ZhiDao), "Sha Gu needs nine distinct starters across seven paths");
    }

    private static void CheckQiDeck(Player player, IEnumerable<CardModel> pool)
    {
        var qi = ExpansionDaoTags.QiDao;
        var basics = player.Deck.Cards.OfType<OpeningCard>().ToArray();
        Check(basics.Count(c => GuZhenRenTagRules.HasEffectiveTag(c, qi)) == 7 &&
            basics.OfType<StartStoneSkin>().Count() == 2, "Qi opening affinity");
        var offers = MainDaoResonanceSystem.GetCandidates(player, pool, [qi], []);
        Check(offers.DistinctBy(c => c.Id).Count() == 20 && offers.Any(c => c is QiWallFragment) &&
            offers.Any(c => c is QiShearFragment), "Qi rewards or fragments missing");
        if (ModSettingsPage.PreferredTag() is { } choice && choice != qi && choice != GuZhenRenTags.ShaDao) return;
        Check(Pilgrimage.Primary(player).SetEquals([qi]), "Qi Vital not recognized as main path");
        if (!ModSettingsPage.EnableMainDaoRecipePriority) return;

        List<RelicModel> Prefer(IEnumerable<RelicModel> source)
        {
            var options = source.ToList();
            MainDaoResonanceSystem.GetUnownedRecipesPostfix(player, ref options);
            return options;
        }
        var preferred = Prefer(ExtensionRecipeRegistry.ResolveAll());
        Check(preferred.Count == 7 && preferred.All(r => r is RecipeQiWall or RecipeQiShear or RecipeYiQiDaQinNa or
            RecipeWuLiangQiHai or RecipeShangQiBuJieXiaQi or RecipeGuiHaiQiZong or RecipeSanQiGuiLai), "Qi recipe priority before gaining either domain");
        var owned = player.RunState.CreateCard<Shazhao.QiWall>(player);
        player.Deck.AddInternal(owned, silent: true);
        try
        {
            RelicModel[] natural = [ModelDb.Relic<RecipeQiWall>(), ModelDb.Relic<RecipeXiXi>(),
                ModelDb.Relic<RecipeHuAng>(), ModelDb.Relic<RecipeGuMuQiuLong>()];
            Check(Prefer(natural).SequenceEqual(natural), "unavailable Qi recipes changed natural drops");
        }
        finally { player.Deck.RemoveInternal(owned, silent: true); player.RunState.RemoveCard(owned); }
    }

    internal static async Task Run()
    {
        var manager = RunManager.Instance;
        var registered = ModelDb.AllCards.OfType<OpeningCard>().ToArray();
        var used = new HashSet<ModelId>();
        var unique = new HashSet<string>();
        var choices = ModelDb.AllCards.OfType<AbstractBenMingGuCard>()
            .Where(v => OpeningDecks.For(v) != null).ToArray();
        var hasEnslavement = ModSettingsPage.ResolvePath("enslavement") != null;
        var count = hasEnslavement ? 23 : 22;
        Check(choices.Length == count && registered.Length == 84, "missing Vital Gu or starter models");
        Check(!registered.Any(c => c.Tags.Contains(GuZhenRenTags.ShaDao)), "Killing starter still registered");
        Check(!CardFactory.FilterForCombat(registered).Any(), "combat generation");
        var valid = AccessTools.Method(Coordinator, "IsInitialChoice");
        foreach (var vital in choices)
        {
            var (p, run) = Fresh();
            try
            {
                manager.SetUpNewSingleplayer(run, false);
                var before = p.Deck.Cards.ToArray();
                var health = p.Creature.MaxHp;
                var plan = OpeningDecks.For(vital)!;
                var id = vital.Id.Entry;
                Check((bool)valid.Invoke(null,[vital])! && before.Length == 9 && HasPreview(vital.ToMutable()), "draft " + id);
                Check(plan.Length == 9 && plan.Count(c => c.Tags.Contains(CardTag.Strike)) == 4 &&
                      plan.Count(c => c.Tags.Contains(CardTag.Defend)) == 4 && plan.Count(c => c.EnergyCost.Canonical == 0) == 1 &&
                      unique.Add(Fingerprint(plan)), "wrong or duplicate list " + id);
                // Added after initial setup: no reshuffling, no removing an unrelated card.
                var extra = run.CreateCard<MegaCrit.Sts2.Core.Models.Cards.StrikeIronclad>(p);
                p.Deck.AddInternal(extra, 3, true);
                await Add(p, vital);
                Check(p.Deck.Cards.Count == 11 && p.Deck.Cards.Contains(extra) && !HasPreview(vital) &&
                    p.Deck.Cards.Distinct().Count() == 11 && p.Deck.Cards.All(c => c.Owner == p && c.Pile == p.Deck && run.ContainsCard(c)),
                    "ownership or preview " + id);
                Check(Fingerprint(p.Deck.Cards.Where(c => c != extra)) == Fingerprint(plan.Append(vital)), "actual nine " + id);
                if (vital is ShaGu) CheckKillDeck(p);
                Check(before.All(c => run.ContainsCard(c) == p.Deck.Cards.Contains(c)), "orphaned cards " + id);
                Check(p.Creature.MaxHp == health - (vital is LiLiangGu or ZhiHuiGu ? (int)(health * 0.33m) : 0), "HP cost " + id);
                var basics = p.Deck.Cards.OfType<OpeningCard>().ToArray();
                foreach (var card in basics)
                {
                    used.Add(card.Id);
                    Check(card.FloorAddedToDeck == 1 && p.DiscoveredCards.Contains(card.Id) && !PromotionSystem.Options(p, card).Any(),
                        "floor, discovery or camp leak " + card.Id);
                }
                var possible = CardCreationOptions.ForRoom(p, RoomType.Monster).GetPossibleCards(p);
                Check(!possible.OfType<OpeningCard>().Any(), "reward pool " + id);
                if (vital is XiaoJiaZiQiGu) CheckQiDeck(p, possible);
                if (vital is GuangYinGu) Check(new TimeMaterialFocus(p).Weight(ModelDb.Card<KeGu>()) == 18, "lost time weight");
                if (vital is ShengLianGu)
                    Check(PromotionSystem.Options(p, p.Deck.Cards.OfType<Gu.YueGuangGu>().First()).Count() == 2, "moon forks");
                var upgrade = basics.First();
                upgrade.UpgradeInternal(silent:true);
                upgrade.FinalizeUpgradeInternal();
                var expected = Fingerprint(p.Deck.Cards);
                var info = JsonSerializationUtility.GetTypeInfo<SerializablePlayer>();
                p.SyncWithSerializedPlayer(JsonSerializer.Deserialize(JsonSerializer.Serialize(p.ToSerializable(), info), info)!);
                Check(Fingerprint(p.Deck.Cards) == expected && p.Deck.Cards.All(c => c.Owner == p), "save round trip " + id);
                if (vital is HunGu or ShengLianGu or ShaGu or XiWangGu or XiaoJiaZiQiGu)
                {
                    var snapshot = SaveManager.FromJson<SerializableRun>(SaveManager.ToJson(manager.ToSave(null))).SaveData!;
                    manager.CleanUp();
                    var restored = RunState.FromSerializable(snapshot);
                    LocalContext.NetId = restored.Players.Single().NetId;
                    await manager.SetUpSavedSingleplayer(restored, snapshot);
                    AccessTools.Property(typeof(RunManager), nameof(RunManager.ShouldSave)).SetValue(manager, false);
                    Check(Fingerprint(restored.Players.Single().Deck.Cards) == expected && !HasPreview(vital), "full save " + id);
                    if (vital is ShaGu) CheckKillDeck(restored.Players.Single());
                }
                GD.Print($"[OpeningCheck] {id} | {Fingerprint(plan)}");
            }
            finally { manager.CleanUp(); }
        }
        Check(!hasEnslavement || used.SetEquals(registered.Select(c => c.Id)), "unreachable registered starter");
        foreach (var mode in new[] { "custom", "changed", "not-new", "late", "reroll" })
        {
            var (p, run) = Fresh(mode == "custom");
            try
            {
                if (mode == "not-new") manager.SetUpTest(run, new NetSingleplayerGameService(), shouldSave:false);
                else manager.SetUpNewSingleplayer(run, false);
                if (mode == "changed")
                {
                    var edited = p.Deck.Cards[0];
                    edited.UpgradeInternal(silent:true);
                    edited.FinalizeUpgradeInternal();
                }
                if (mode == "late") run.ActFloor = 2;
                var before = p.Deck.Cards.ToArray();
                if (mode == "reroll")
                {
                    var first = (List<CardModel>)AccessTools.Method(Coordinator,"GetChoices").Invoke(null,[p])!;
                    var again = AccessTools.Method(Coordinator,"RerollChoices");
                    var final = again == null ? first : (List<CardModel>)again.Invoke(null,[p,first,1])!;
                    Check(p.Deck.Cards.SequenceEqual(before) && final.All(HasPreview), "premature swap");
                    var pick = final.Last();
                    await Add(p, pick);
                    Check(Fingerprint(p.Deck.Cards) == Fingerprint(OpeningDecks.For(pick)!.Append(pick)), "ignored last choice");
                }
                else
                {
                    Check(!HasPreview(ModelDb.Card<HunGu>()), "preview on " + mode);
                    await Add(p, ModelDb.Card<HunGu>());
                    Check(before.All(p.Deck.Cards.Contains) && !p.Deck.Cards.OfType<OpeningCard>().Any(), "replaced " + mode);
                }
            }
            finally { manager.CleanUp(); }
        }
        await CheckSoloRoom();
        await CheckParty();
        await CheckDread();
        GD.Print($"[CombatCheck] Opening: {count} choices, {used.Count} models, reroll, extra card, saves, protected runs and party drafts passed");
    }

    private static CardModel? _pick;

    // TestMode chooses the first offered card. Pause only the network send so
    // we can resume the same choice via the real managed receiver below.
    private static bool HoldChoice(CardModel __1)
    {
        _pick = __1;
        return false;
    }

    private static async Task CheckSoloRoom()
    {
        var manager = RunManager.Instance;
        var probe = new Harmony("GZR_KZB.Test.SoloOpening");
        try
        {
            probe.Patch(AccessTools.Method(Coordinator, "QueueSelection"),
                prefix: new HarmonyMethod(typeof(OpeningDeckCheck), nameof(HoldChoice)));
            foreach (var path in new[] { "fresh", "sync", "reload", "dread", "edited", "old" })
            {
                _pick = null;
                var (p, run) = Fresh(mode: path == "dread" ? GameMode.Dread : GameMode.Standard);
                manager.SetUpNewSingleplayer(run, false);
                await manager.FinalizeStartingRelics();
                manager.Launch();
                // As in EnterMapPointInternal, take the snapshot before history
                // and the event. Skip the disposable profile's tutorial map.
                run.ActFloor = 1;
                if (path is "reload" or "dread" or "edited" or "old")
                {
                    if (path == "edited")
                    {
                        var edited = p.Deck.Cards.OfType<Gu.YueGuangGu>().First();
                        edited.UpgradeInternal(silent: true);
                        edited.FinalizeUpgradeInternal();
                    }
                    if (path == "old") OpeningDraftSave.Set(run, p.NetId, false);
                    // Keep RitsuLib's attached run data; plain JSON alone omits it.
                    var save = manager.ToSave(null);
                    manager.CleanUp();
                    run = RunState.FromSerializable(save);
                    p = run.Players.Single();
                    LocalContext.NetId = p.NetId;
                    await manager.SetUpSavedSingleplayer(run, save);
                    AccessTools.Property(typeof(RunManager), nameof(RunManager.ShouldSave)).SetValue(manager, false);
                    manager.Launch();
                    run.ActFloor = 1;
                }
                if (path == "sync") p.SyncWithSerializedPlayer(p.ToSerializable());
                var room = new EventRoom(run.Act.PullAncient());
                run.AppendToMapPointHistory(MapPointType.Ancient, RoomType.Event, room.ModelId);
                await manager.EnterRoom(room);
                var card = _pick ?? throw new InvalidOperationException("Missing solo pick: " + path);
                var eligible = path is not ("old" or "edited");
                var preview = HasPreview(card);
                var before = p.Deck.Cards.ToArray();
                Check(preview == eligible && OpeningDraftSave.Pending(run, p.NetId) == eligible, "solo draft " + path);
                await Receive(p, card);
                var expected = eligible ? OpeningDecks.For(card)!.Concat(before.OfType<AscendersBane>()) : before;
                Check(Fingerprint(p.Deck.Cards) == Fingerprint(expected.Append(card)) &&
                    !OpeningDraftSave.Pending(run, p.NetId) && !HasPreview(card), "solo commit " + path);
                var settled = p.Deck.Cards.ToArray();
                await Receive(p, card);
                Check(settled.SequenceEqual(p.Deck.Cards), "repeated solo selection " + path);
                GD.Print($"[OpeningCheck] Solo {ParentMod.Id} {path} {run.TotalFloor}/{run.ActFloor} pick={card.Id} preview={preview} passed");
                manager.CleanUp();
            }
        }
        finally
        {
            if (manager.IsInProgress) manager.CleanUp();
            probe.UnpatchAll(probe.Id);
            _pick = null;
        }
    }

    // Exercise the real multiplayer setup and receiver in TestMode, without a
    // transport, a lobby UI or a write to the host's multiplayer save file.
    private static RunState StartParty(bool mixed = false, GameMode mode = GameMode.Standard, int size = 2)
    {
        var players = Enumerable.Range(1, size).Select(id => mixed && id == 1
            ? Player.CreateForNewRun<Ironclad>(UnlockState.all, (ulong)id)
            : Player.CreateForNewRun<FangYuanCharacter>(UnlockState.all, (ulong)id)).ToList();
        var party = NewRun(players, mode, false, "OPENING-PARTY");
        var lobby = new StartRunLobby(mode, false, new NetSingleplayerGameService(), null!, size);
        try
        {
            foreach (var p in party.Players)
                lobby.Players.Add(new() { id = p.NetId, character = p.Character, unlockState = UnlockState.all.ToSerializable() });
            RunManager.Instance.SetUpNewMultiplayer(party, lobby, shouldSave: false);
            party.ActFloor = 1;
            return party;
        }
        finally { lobby.CleanUp(disconnectSession: false); }
    }

    private static async Task<RunState> ReloadParty()
    {
        var manager = RunManager.Instance;
        // RitsuLib attaches the join data to SerializableRun; a bare ToJson
        // round trip bypasses its save-store and lobby-message patches.
        var save = manager.ToSave(null);
        manager.CleanUp();
        var run = RunState.FromSerializable(save);
        LocalContext.NetId = run.Players[0].NetId;
        var lobby = new LoadRunLobby(new NetSingleplayerGameService(), null!, save);
        try
        {
            foreach (var p in run.Players) lobby.Players.Add(new() { id = p.NetId });
            await manager.SetUpSavedMultiplayer(run, lobby);
            AccessTools.Property(typeof(RunManager), nameof(RunManager.ShouldSave)).SetValue(manager, false);
            return run;
        }
        finally { lobby.CleanUp(disconnectSession: false); }
    }

    private static Task Receive(Player p, CardModel vital)
    {
        var receiver = AccessTools.Method(Coordinator, "ExecuteManagedSelectionAsync");
        var contextType = receiver.GetParameters().Single().ParameterType;
        var payload = Activator.CreateInstance(contextType.GetGenericArguments().Single(), [vital.Id.ToString()]);
        var action = new RitsuLibManagedGameAction(p, 0, default, []);
        var context = Activator.CreateInstance(contextType, [payload, p, action, new GameActionPlayerChoiceContext(action)]);
        return (Task)receiver.Invoke(null, [context])!;
    }

    private static async Task CheckParty()
    {
        var manager = RunManager.Instance;
        Check(TestMode.IsOn && !manager.IsInProgress, "party requires idle TestMode");
        var soul = ModelDb.Card<HunGu>();
        var strength = ModelDb.Card<LiLiangGu>();
        static void Committed(Player p, CardModel vital)
        {
            Check(Fingerprint(p.Deck.Cards) == Fingerprint(OpeningDecks.For(vital)!.Append(vital)) &&
                p.Deck.Cards.All(c => c.Owner == p && c.Pile == p.Deck && p.RunState.ContainsCard(c)) &&
                p.Deck.Cards.OfType<OpeningCard>().All(c => p.DiscoveredCards.Contains(c.Id)), "party ownership " + p.NetId);
        }
        try
        {
            var run = StartParty();
            Check(run.Players.All(p => OpeningDraftSave.Pending(run, p.NetId)) && HasPreview(soul), "new party tickets");
            run = await ReloadParty();
            var first = run.Players[0];
            var second = run.Players[1];
            var before = first.Deck.Cards.ToArray();
            var hp = second.Creature.MaxHp;
            // CombatStateSynchronizer replaces every remote card before room entry.
            PartyWireCheck.RebuildRemote(run, first.NetId);
            await Receive(second, strength);
            Committed(second, strength);
            Check(second.Creature.MaxHp == hp - (int)(hp * 0.33m) && first.Deck.Cards.SequenceEqual(before) &&
                HasPreview(soul) && !HasPreview(second.Deck.Cards.OfType<AbstractBenMingGuCard>().Single()) &&
                !OpeningDraftSave.Pending(run, second.NetId), "remote commit affected local draft");
            var committed = second.Deck.Cards.ToArray();
            await Receive(second, strength);
            Check(second.Deck.Cards.SequenceEqual(committed) && second.Creature.MaxHp == hp - (int)(hp * 0.33m), "duplicate selection");

            run = await ReloadParty();
            Check(HasPreview(soul) && OpeningDraftSave.Pending(run, 1) && !OpeningDraftSave.Pending(run, 2), "partial party reload");
            await Receive(run.Players[0], soul);
            Check(!HasPreview(soul), "settled local preview");
            Committed(run.Players[0], soul);
            Committed(run.Players[1], strength);
            // Depart the start floor with both players committed. The host's
            // save must restore the same streams, not merely two valid decks.
            run.ActFloor = 8;
            _ = run.Rng.MonsterAi.NextInt(127);
            _ = run.Rng.CombatTargets.NextInt(127);
            _ = run.Rng.CombatCardSelection.NextInt(127);
            _ = run.Rng.CombatCardGeneration.NextInt(127);
            _ = run.Rng.Niche.NextInt(127);
            _ = run.Players[1].PlayerRng.Rewards.NextInt(127);
            var streams = StreamState(run);
            run = await ReloadParty();
            Check(!HasPreview(soul) && run.Players.All(p => !OpeningDraftSave.Pending(run, p.NetId)), "settled party reload");
            Committed(run.Players[0], soul);
            Committed(run.Players[1], strength);
            Check(StreamState(run) == streams, "mid-run party RNG changed on reload");
            manager.CleanUp();
            Check(ResourceLoader.Load<Texture2D>(ParentMod.Images + "character_select/char_select_fang_yuan.png")?.GetWidth() > 0 &&
                ResourceLoader.Load<PackedScene>($"res://{ParentMod.Id}/scenes/fang_yuan_bg.tscn")?.CanInstantiate() == true &&
                ResourceLoader.Load<PackedScene>($"res://{ParentMod.Id}/scenes/fang_yuan_icon.tscn")?.CanInstantiate() == true,
                "character assets unavailable after lobby cleanup");
            GD.Print("[PartyReload] remote player packet, two decks, all run/player RNG streams and character assets after cleanup passed");

            run = StartParty(mixed: true);
            before = run.Players[0].Deck.Cards.ToArray();
            Check(!HasPreview(soul) && !OpeningDraftSave.Pending(run, 1), "non-Fang player saw remote preview");
            LocalContext.NetId = 2;
            Check(HasPreview(soul), "guest preview");
            await Receive(run.Players[1], soul);
            Committed(run.Players[1], soul);
            Check(run.Players[0].Deck.Cards.SequenceEqual(before), "changed other character");
            manager.CleanUp();

            run = StartParty(mixed: true);
            OpeningDraftSave.Set(run, 2, false); // simulate a pre-feature save without a ticket
            run = await ReloadParty();
            await Receive(run.Players[1], soul);
            Check(run.Players[1].Deck.Cards.Count == 10 && !run.Players[1].Deck.Cards.OfType<OpeningCard>().Any(), "retroactive party draft");
        }
        finally { manager.CleanUp(); }
    }

    private static async Task CheckDread()
    {
        var manager = RunManager.Instance;
        var soul = ModelDb.Card<HunGu>();
        static async Task Pick(Player p, CardModel vital, bool party)
        {
            // Ascension 10 supplies a real curse in addition to the original nine.
            var bane = p.Deck.Cards.OfType<AscendersBane>().Single();
            if (party) await Receive(p, vital);
            else await Add(p, vital);
            Check(p.Deck.Cards.Contains(bane) && p.RunState.ContainsCard(bane) &&
                Fingerprint(p.Deck.Cards.Where(c => c != bane)) == Fingerprint(OpeningDecks.For(vital)!.Append(vital)),
                "Dread starters or curse changed incorrectly for " + p.NetId);
        }

        foreach (var (mode, custom) in new[] { (GameMode.Dread, false), (GameMode.Dread, true),
                     (GameMode.Daily, false), (GameMode.Blitz, false) })
        {
            var (p, run) = Fresh(custom, mode: mode);
            try
            {
                manager.SetUpNewSingleplayer(run, false);
                if (mode == GameMode.Dread && !custom)
                {
                    Check(HasPreview(soul), "solo Dread preview");
                    await Pick(p, soul, party: false);
                    continue;
                }
                var before = p.Deck.Cards.ToArray();
                Check(!HasPreview(soul), "unexpected preview on " + mode);
                await Add(p, soul);
                Check(before.All(p.Deck.Cards.Contains) && p.Deck.Cards.Count == before.Length + 1, "changed protected " + mode);
            }
            finally { manager.CleanUp(); }
        }

        try
        {
            var run = StartParty(mode: GameMode.Dread, size: 3);
            Check(run.Players.All(p => OpeningDraftSave.Pending(run, p.NetId)), "Dread party tickets");
            var guest = run.Players[2];
            guest.SyncWithSerializedPlayer(guest.ToSerializable());
            await Pick(guest, ModelDb.Card<LiLiangGu>(), party: true);
            Check(HasPreview(soul) && !OpeningDraftSave.Pending(run, guest.NetId), "Dread remote commit");
            await Pick(run.Players[1], ModelDb.Card<ShaGu>(), party: true);
            await Pick(run.Players[0], soul, party: true);
            Check(!HasPreview(soul) && run.Players.All(p => !OpeningDraftSave.Pending(run, p.NetId)), "Dread settled tickets");
            manager.CleanUp();

            run = StartParty(mode: GameMode.Dread);
            OpeningDraftSave.Set(run, 2, false); // No ticket in an old Dread save.
            run = await ReloadParty();
            var edited = run.Players[0].Deck.Cards.OfType<Gu.YueGuangGu>().First();
            edited.UpgradeInternal(silent: true);
            edited.FinalizeUpgradeInternal();
            foreach (var p in run.Players)
            {
                var before = p.Deck.Cards.ToArray();
                await Receive(p, soul);
                Check(before.All(p.Deck.Cards.Contains) && !OpeningDraftSave.Pending(run, p.NetId), "Dread edited or old deck");
            }
            GD.Print("[OpeningCheck] Dread solo + three players, curses, edited and old decks, custom/daily/blitz exclusions passed");
        }
        finally { manager.CleanUp(); }
    }

    internal static string StreamState(RunState run) => string.Join('|',
        run.Rng.ToSerializable().Rngs.OrderBy(x => x.Key).Select(x => x.Value)
            .Concat(run.Players.SelectMany(p => p.PlayerRng.ToSerializable().Rngs.OrderBy(x => x.Key).Select(x => x.Value)))
            .Select(s => $"{s.counter}:{s.state0}:{s.state1}:{s.state2}:{s.state3}"));
}
#endif
