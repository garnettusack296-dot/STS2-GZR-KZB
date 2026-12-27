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
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Acts;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Multiplayer;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Saves.Runs;
using MegaCrit.Sts2.Core.Unlocks;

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

    internal static (Player, RunState) Fresh(bool custom = false, string seed = "OPENING")
    {
        var p = Player.CreateForNewRun<FangYuanCharacter>(UnlockState.all, 1);
        LocalContext.NetId = p.NetId;
        var run = RunState.CreateForNewRun([p], [ModelDb.Act<Overgrowth>().ToMutable()], [],
            GameMode.Standard, custom, 0, seed);
        return (p, run);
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

    internal static async Task Run()
    {
        var manager = RunManager.Instance;
        var registered = ModelDb.AllCards.OfType<OpeningCard>().ToArray();
        var used = new HashSet<ModelId>();
        var unique = new HashSet<string>();
        var choices = ModelDb.AllCards.OfType<AbstractBenMingGuCard>()
            .Where(v => OpeningDecks.For(v) != null).ToArray();
        var count = ModSettingsPage.ResolvePath("enslavement") == null ? 21 : 22;
        Check(choices.Length == count && registered.Length == 80, "missing Vital Gu or starter models");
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
                if (vital is HunGu or ShengLianGu or ShaGu or XiWangGu)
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
        Check(count != 22 || used.SetEquals(registered.Select(c => c.Id)), "unreachable registered starter");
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
        var party = RunState.CreateForTest([Player.CreateForNewRun<FangYuanCharacter>(UnlockState.all, 1),
            Player.CreateForNewRun<Ironclad>(UnlockState.all, 2)]);
        var arm = AccessTools.Method(typeof(OpeningDeckBridge), "Begin");
        arm.Invoke(null, [party]);
        Check(!HasPreview(ModelDb.Card<HunGu>()), "multiplayer");
        GD.Print($"[CombatCheck] Opening: {count} choices, {used.Count} models, reroll, extra card, saves and protected runs passed");
    }
}
#endif
