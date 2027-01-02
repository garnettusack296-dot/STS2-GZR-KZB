#if COMBAT_CHECK
using Godot;
using GZR_KZB.Cards;
using GZR_KZB.Recipes;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.TestSupport;

namespace GZR_KZB.Core;

internal static class FurnacePathCheck
{
    private static void Check(bool ok, string reason)
    {
        if (!ok) throw new InvalidOperationException("Furnace paths: " + reason);
    }

    private static CardModel[] Audit(Player player, CardModel core)
    {
        var targets = FreeFurnace.Targets(player, core);
        var menu = FreeFurnace.Menu(targets);
        var shown = menu.SelectMany(t => t.Products).ToHashSet();
        Check(targets.Length > 0 && shown.SetEquals(targets), "unreachable: " +
            string.Join(',', targets.Except(shown).Select(c => c.Id.Entry)));
        Check(menu.Select(t => t.Card.Id).Distinct().Count() == menu.Length &&
            menu.All(t => t.Tag != GuZhenRenTags.ShaDao && t.Card is not ShaGu &&
                t.Products.SequenceEqual(t.Products.DistinctBy(c => c.Id).OrderBy(c => c.Id.Entry, StringComparer.Ordinal))) &&
            shown.All(c => c is not (AbstractBenMingGuCard or RetiredKillCard or AbstractShaZhaoCard)), "duplicates or protected products");
        GD.Print($"[FurnacePaths] {player.NetId} {core.Id.Entry}: {targets.Length} targets, " +
            string.Join(',', menu.Select(t => $"{t.Card.Id.Entry}:{t.Products.Length}")));
        return targets;
    }

    internal static async Task Solo(Player player, CardModel core)
    {
        var targets = Audit(player, core);
        var menu = FreeFurnace.Menu(targets);
        var misc = GuZhenRenTags.GuChongDao;
        var cocoon = ModelDb.Card<BaiChongJian>();
        var index = Array.FindIndex(menu, t => t.Card == cocoon);
        Check(index >= 0 && menu[index].Tag == misc && menu.Skip(index).All(t => t.Card is not AbstractBenMingGuCard) &&
            FreeFurnace.Plan(player, core, misc, cocoon)?.Others.Any(c => c is JinCanGu) == true &&
            FreeFurnace.Plan(player, core, GuZhenRenTags.ShaDao, cocoon) == null &&
            FreeFurnace.Plan(player, core, misc, ModelDb.Card<ShaGu>()) == null, "direct miscellaneous choice or deviation");
        var wolf = ModelDb.Card<LangHunGu>();
        Check(menu.Count(t => t.Products.Contains(wolf)) == (ModSettingsPage.ResolvePath("enslavement") == null ? 1 : 2) &&
            !menu.Any(t => t.Card == wolf), "dual-tag Wolf Soul dropped or duplicated as a direct option");
        var before = player.Deck.Cards.ToArray();
        var picker = new AscensionCheck.Picker(player, [cards => cards.Single(c => c == core),
            cards => cards[index], cards => null, cards => null, cards => null]);
        using (CardSelectorStack.SetTestSelector(picker))
            Check(!await FreeFurnace.TryAtCamp(player) && picker.Screens.Count == 5 &&
                picker.Screens[2] is [FurnaceTrial] && picker.Screens[3].Select(c => c.Id).SequenceEqual(menu.Select(t => t.Card.Id)) &&
                player.Deck.Cards.SequenceEqual(before), "direct target did not return from odds to the same menu");
        Party(player);
    }

    internal static void Party(Player player)
    {
        var run = player.RunState;
        var core = run.CreateCard<ShuiLianGu>(player);
        player.Deck.AddInternal(core, silent: true);
        try
        {
            var targets = Audit(player, core);
            var refine = ExpansionDaoTags.LianDao;
            var tab = FreeFurnace.Menu(targets).Single(t => t.Tag == refine);
            var native = ParentMod.FindType("Cards.DaAiXianZun");
            var eligible = Pilgrimage.Pool(player).SingleOrDefault(c => c.GetType() == native);
            Check(eligible == null ? !tab.Products.Any(c => c.GetType() == native) :
                tab.Products.Contains(eligible) && FreeFurnace.Plan(player, core, refine, eligible)?.Others.Any(c => c is QiangLianGu) == true,
                "native Refinement tag or multiplayer-only restriction");
            GD.Print($"[FurnacePaths] players={run.Players.Count}, native Refinement={eligible?.Id.Entry ?? "absent"}");
        }
        finally
        {
            player.Deck.RemoveInternal(core, silent: true);
            run.RemoveCard(core);
        }
    }
}
#endif
