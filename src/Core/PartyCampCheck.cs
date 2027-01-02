#if COMBAT_CHECK
using Godot;
using GZR_KZB.Cards;
using GZR_KZB.Recipes;
using HarmonyLib;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.RestSite;
using MegaCrit.Sts2.Core.GameActions;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Multiplayer;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.TestSupport;
using MegaCrit.Sts2.Core.Unlocks;

namespace GZR_KZB.Core;

// No transport. Exercise each peer's real synchronizer, including deck-index
// resolution and remote grid choices, rather than calling Commit directly.
internal static class PartyCampCheck
{
    private sealed class Peer(ulong id, NetGameType side) : NetReplayGameService(id), INetGameService
    {
        NetGameType INetGameService.Type => side;
    }

    private static void Check(bool ok, string detail)
    {
        if (!ok) throw new InvalidOperationException("Party camp: " + detail);
    }

    internal static async Task Run()
    {
        foreach (var mode in new[] { GameMode.Standard, GameMode.Dread })
        {
            var host = await Exercise(mode, NetGameType.Host);
            var client = await Exercise(mode, NetGameType.Client);
            Check(host == client, $"{mode} peers disagree: {host} vs {client}");
            GD.Print($"[PartyCamp] {mode}: host/client matched; 3 players, new starters, remote cancel, promotion, wager, individual action and mixed party passed");
        }
    }

    private static async Task<string> Exercise(GameMode mode, NetGameType side)
    {
        var manager = RunManager.Instance;
        var smith = Player.CreateForNewRun<FangYuanCharacter>(UnlockState.all, 1);
        var brewer = Player.CreateForNewRun<FangYuanCharacter>(UnlockState.all, 2);
        var other = Player.CreateForNewRun<Ironclad>(UnlockState.all, 3);
        var me = side == NetGameType.Host ? smith : brewer;
        var run = RunState.CreateForTest([smith, brewer, other], gameMode: mode,
            ascensionLevel: mode == GameMode.Dread ? 10 : 0, seed: "PARTY-CAMP");
        LocalContext.NetId = me.NetId;
        try
        {
            manager.SetUpTest(run, new Peer(me.NetId, side), shouldSave: false);
            // SetUpTest creates the synchronizers, but doesn't run the new-party
            // hook. Exercise its real exchange before going to the first fire.
            AccessTools.Method(typeof(OpeningDeckBridge), "Begin").Invoke(null, [run]);
            await OpeningDeckCheck.Add(smith, ModelDb.Card<ShengLianGu>());
            await OpeningDeckCheck.Add(brewer, ModelDb.Card<HunGu>());
            Check(smith.Deck.Cards.OfType<OpeningCard>().Count() == 5 && brewer.Deck.Cards.OfType<OpeningCard>().Count() == 9,
                "expected post-draft decks");
            FurnacePathCheck.Party(brewer);
            run.AppendToMapPointHistory(MapPointType.RestSite, RoomType.RestSite, null);
            var sync = manager.RestSiteSynchronizer;
            var receive = AccessTools.Method(typeof(RestSiteSynchronizer), "ChooseOption")
                .CreateDelegate<Func<Player, int, Task<bool>>>(sync);
            var choices = manager.PlayerChoiceSynchronizer;
            var moon = smith.Deck.Cards.Last(c => c is Gu.YueGuangGu);
            var core = run.CreateCard(ModelDb.Card<CuiHuoGu>(), brewer);
            var twin = run.CreateCard(ModelDb.Card<CuiHuoGu>(), brewer);
            brewer.Deck.AddInternal(twin, silent: true);
            brewer.Deck.AddInternal(core, silent: true);
            var path = ExpansionDaoTags.LianDao;
            var target = ModelDb.Card<WenLuGu>();
            var batch = FreeFurnace.Plan(brewer, core, path, target) ?? throw new InvalidOperationException("No party wager");
            var reward = batch.Draw(FreeFurnace.Stream(brewer, true));
            var before = run.Players.ToDictionary(p => p, p => p.Deck.Cards.ToArray());
            Check(!Pilgrimage.Solo(brewer) && !FreeFurnace.CanOffer(brewer) && !await FreeFurnace.Commit(brewer, batch, false),
                "solo event unlocked in party");
            sync.BeginRestSite();
            var order = string.Join("/", run.Players.Select(p => string.Join(',', sync.GetOptionsForPlayer(p).Select(o => o.OptionId))));
            foreach (var p in run.Players)
            {
                var options = sync.GetOptionsForPlayer(p);
                int expected = p == other ? 0 : 1;
                Check(options.OfType<RefiningRestSiteOption>().Count() == expected && options.OfType<FurnaceRestSiteOption>().Count() == expected,
                    $"{mode} {side}: wrong options for {p.NetId}: {order}");
            }
            Check(!sync.GetOptionsForPlayer(smith).OfType<FurnaceRestSiteOption>().Single().IsEnabled,
                "starting basics accepted as furnace material");
            var products = FreeFurnace.Targets(brewer, core);
            int route = Pilgrimage.Paths().Where(p => products.Any(c => GuZhenRenTagRules.HasEffectiveTag(c, p.Tag)))
                .ToList().FindIndex(p => p.Tag == path);
            int named = products.Where(c => GuZhenRenTagRules.HasEffectiveTag(c, path)).ToList().IndexOf(target);
            Check(route >= 0 && named >= 0, "no furnace path or product");

            async Task<bool> Choose(Player player, CardModel card, params int[] grid)
            {
                var options = sync.GetOptionsForPlayer(player).ToList();
                int index = options.FindIndex(o => player == smith ? o is RefiningRestSiteOption : o is FurnaceRestSiteOption);
                Check(index >= 0 && options[index].IsEnabled, "unavailable camp choice");
                if (player == me)
                {
                    var selector = new TestCardSelector();
                    using var scope = CardSelectorStack.SetTestSelector(selector);
                    selector.PrepareToSelect(new[] { card });
                    foreach (var i in grid) selector.PrepareToSelect(i < 0 ? Array.Empty<int>() : new[] { i });
                    return await sync.ChooseLocalOption(index);
                }
                // The remote side receives the physical deck index, then one
                // grid index per page. Empty grid goes back to the source page.
                uint id = choices.ChoiceIds.ElementAtOrDefault(run.GetPlayerSlotIndex(player));
                void Send(PlayerChoiceResult choice) => choices.ReceiveReplayChoice(player, id++, choice.ToNetData());
                Send(PlayerChoiceResult.FromMutableDeckCards([card]));
                foreach (var i in grid) Send(PlayerChoiceResult.FromIndexes(i < 0 ? [] : [i]));
                if (grid[^1] < 0) Send(PlayerChoiceResult.FromMutableDeckCards([]));
                var ok = await receive(player, index).WaitAsync(TimeSpan.FromSeconds(3));
                Check(choices.ChoiceIds[run.GetPlayerSlotIndex(player)] == id, "unconsumed remote choice");
                return ok;
            }

            IEnumerable<string> Actions(Player p) => run.CurrentMapPointHistoryEntry!.GetEntry(p.NetId).RestSiteChoices;
            Check(!await Choose(smith, moon, -1) && !await Choose(brewer, core, -1) &&
                run.Players.All(p => !Actions(p).Any() && before[p].SequenceEqual(p.Deck.Cards)), "cancel charged");
            // Reverse the order between peers: one owner's choice must not
            // change the other owner's selection, RNG or remaining actions.
            foreach (var p in new[] { me, me == smith ? brewer : smith })
            {
                Check(p == smith ? await Choose(smith, moon, 0) : await Choose(brewer, core, route, named, 0), "commit failed");
                Check(!sync.GetOptionsForPlayer(p).Any(o => o is FurnaceRestSiteOption or RefiningRestSiteOption), "action not spent");
            }
            Check(!smith.Deck.Cards.Contains(moon) && smith.Deck.Cards.Count == before[smith].Length &&
                smith.Deck.Cards.Except(before[smith]).Single() is YueMangGu && Actions(smith).SequenceEqual(["GZR_KZB_REFINE"]), "promotion");
            Check(brewer.Deck.Cards.Contains(twin) && !brewer.Deck.Cards.Contains(core) && brewer.Deck.Cards.Count == before[brewer].Length &&
                brewer.Deck.Cards.Except(before[brewer]).Single().Id == reward.Id && Actions(brewer).SequenceEqual([FurnaceRestSiteOption.Id]), "wager");
            Check(!Actions(other).Any() && other.Deck.Cards.SequenceEqual(before[other]) && sync.GetOptionsForPlayer(other).Count > 0, "bystander changed");
            sync.BeforeLocalRestSiteExited();
            run.AppendToMapPointHistory(MapPointType.RestSite, RoomType.RestSite, null);
            // The same two physical cards (not just two equal IDs) must upgrade on both peers.
            var inches = ModelDb.Relic<Parent.Relics.CunGuangYin>().ToMutable();
            smith.AddRelicInternal(inches, silent: true);
            smith.AddRelicInternal(ModelDb.Relic<Parent.Relics.XianGuCanHai>().ToMutable(), silent: true);
            var charge = smith.GetRelic<Parent.Relics.XianGuCanHai>()!;
            charge.Counter = 1;
            var selected = smith.Deck.Cards.Where(c => c.IsUpgradable).Take(3).ToArray();
            Check(selected.Length == 3, "need three smith targets");
            sync.BeginRestSite();
            async Task<bool> Smith(params CardModel[] pick)
            {
                var index = sync.GetOptionsForPlayer(smith).ToList().FindIndex(o => o is SmithRestSiteOption && o.IsEnabled);
                Check(index >= 0, "missing smith action");
                if (smith == me)
                {
                    var selector = new TestCardSelector();
                    using var scope = CardSelectorStack.SetTestSelector(selector);
                    selector.PrepareToSelect(pick);
                    return await sync.ChooseLocalOption(index);
                }
                var slot = run.GetPlayerSlotIndex(smith);
                uint id = choices.ChoiceIds.ElementAtOrDefault(slot);
                choices.ReceiveReplayChoice(smith, id, PlayerChoiceResult.FromMutableDeckCards(pick).ToNetData());
                bool ok = await receive(smith, index).WaitAsync(TimeSpan.FromSeconds(3));
                Check(choices.ChoiceIds[slot] == id + 1, "unconsumed remote smith choice");
                return ok;
            }
            Check(!await Smith() && charge.Counter == 1 && !Actions(smith).Any(), "cancel consumed a charge");
            Check(await Smith(selected[2], selected[0]) && charge.Counter == 0 && selected[0].IsUpgraded && !selected[1].IsUpgraded &&
                selected[2].IsUpgraded && Actions(smith).SequenceEqual(["SMITH"]) && !Actions(brewer).Any() && !Actions(other).Any() &&
                sync.GetOptionsForPlayer(smith).OfType<SmithRestSiteOption>().Any(o => o.IsEnabled), "party double upgrade or charge");
            GD.Print($"[PartySmith] {side} {mode}: cancel, two upgrades, 1->0, one action remains passed");
            return $"{order}:{route}:{named}:" + string.Join("/", run.Players.Select(p => string.Join(',', p.Deck.Cards.Select(c => $"{c.Id.Entry}+{c.CurrentUpgradeLevel}"))));
        }
        finally { manager.CleanUp(); }
    }
}
#endif
