#if COMBAT_CHECK && !MY_GUZHENREN
using System.Text.Json;
using Godot;
using GZR_KZB.Cards;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.RestSite;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Monsters;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Saves.Runs;

namespace GZR_KZB.Core;

internal static class RetinueBookCheck
{
    private static void Check(bool ok, string detail)
    {
        if (!ok) throw new InvalidOperationException("Retinue book: " + detail);
    }

    internal static async Task Run(Player player, CombatState combat, RunState run)
    {
        bool Offered() => RestSiteOption.Generate(player).OfType<RetinueRestSiteOption>().Any();
        var beetle = ModelDb.Monster<ShrinkerBeetle>();
        var bird = ModelDb.Monster<Byrdonis>();
        var first = new RetainerRecord(beetle.Id, 4, 23, 7);
        var last = new RetainerRecord(bird.Id, 11, 11, 25);
        RetainerRecord[] expected = [first, new(bird.Id, 1, 2, 1), new(beetle.Id, 9, 10, 5), first, last];

        // Temporary cards cannot unlock a camp action or supply a permanent roster.
        var temporary = combat.CreateCard<YuLangGu>(player);
        temporary.SaveRoster([first]);
        Check(!Offered(), "combat-only card offered rest");
        var book = run.CreateCard<YuLangGu>(player);
        player.Deck.AddInternal(book, silent: true);
        Check(book.Roster.Count == 0 && !Offered(), "empty roster offered rest");
        book.SaveRoster([last]);
        Check(!Offered(), "healthy roster offered rest");
        book.SaveRoster([default, first with { Id = book.Id }, first with { Id = new ModelId(beetle.Id.Category, "MISSING_GZR_KZB") },
            first with { Hp = 0 }, first with { Hp = 24 }, first with { MaxHp = 0 }, first with { Attack = 0 },
            first with { Attack = 26 }, .. expected, first with { Hp = 2 }]);
        Check(book.Roster.SequenceEqual(expected), "invalid rows, duplicates, order or limit");

        // Use the game's player JSON metadata, then restore just this card in memory.
        var info = JsonSerializationUtility.GetTypeInfo<SerializablePlayer>();
        var json = JsonSerializer.Serialize(player.ToSerializable(), info);
        var saved = JsonSerializer.Deserialize(json, info)!.Deck.Single(c => c.Id == book.Id);
        var restored = (YuLangGu)CardModel.FromSerializable(saved);
        Check(restored.Roster.SequenceEqual(expected), "player JSON round trip");
        var usage = restored.HoverTips.OfType<HoverTip>().Single(t => t.Id.Contains("GZR_KZB_DOMINION.title"));
        Check(usage.Description.Contains("7/3") && !usage.Description.Contains('{'), "legacy roster command visibility");
        var tip = restored.HoverTips.OfType<HoverTip>().Single(t => t.Id.Contains("GZR_KZB_ROSTER.title"));
        Check(tip.Description.Split('\n').Length == 5 && tip.Description.Contains(beetle.Title.GetFormattedText()) &&
            tip.Description.Contains("4/23") && tip.Description.Contains("25") && !tip.Description.Contains('{'), "roster hover text");
        saved.Props = null;
        Check(CardModel.FromSerializable(saved) is YuLangGu { Roster.Count: 0 }, "legacy card without properties");
        saved.Props = new SavedProperties { strings = [new(nameof(YuLangGu.RosterData),
            $"broken;UNKNOWN,2,3,5;{beetle.Id.Entry},2147483648,4,1;{beetle.Id.Entry},4,23,7;{bird.Id.Entry},0,11,25")] };
        Check(((YuLangGu)CardModel.FromSerializable(saved)).Roster.SequenceEqual([first]), "corrupt row recovery");
        restored.RosterData = new string('x', 4097);
        Check(restored.Roster.Count == 0 && book.Roster.SequenceEqual(expected), "oversized data or shared list");

        var hp = player.Creature.CurrentHp;
        var sync = RunManager.Instance.RestSiteSynchronizer;
        sync.BeginRestSite();
        try
        {
            var options = sync.GetOptionsForPlayer(player).ToList();
            var rest = options.OfType<RetinueRestSiteOption>().Single();
            Check(rest.IsEnabled && rest.Title.Exists() && rest.Description.Exists(), "missing rest option or localization");
            Check(await sync.ChooseLocalOption(options.IndexOf(rest)) && sync.GetOptionsForPlayer(player).Count == 0,
                "rest did not spend one camp action");
            Check(book.Roster.SequenceEqual([first with { Hp = 12 }, expected[1] with { Hp = 2 },
                expected[2] with { Hp = 10 }, first with { Hp = 12 }, last]) && player.Creature.CurrentHp == hp,
                "35% floor, minimum, cap, full team or player HP");
            book.SaveRoster([last]);
            Check(!rest.IsEnabled && !await rest.OnSelect(), "stale option accepted healthy roster");
        }
        finally { sync.BeforeLocalRestSiteExited(); }
        GD.Print("[CombatCheck] Retinue: 5 ordered survivors, player JSON, legacy/corrupt saves, tooltip and paid camp recovery passed");
    }
}
#endif
