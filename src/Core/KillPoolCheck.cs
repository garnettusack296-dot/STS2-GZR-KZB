#if COMBAT_CHECK
using System.Text.Json;
using Godot;
using GZR_KZB.Cards;
using GZR_KZB.Recipes;
using GZR_KZB.Relics;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Saves.Runs;

namespace GZR_KZB.Core;

internal static class KillPoolCheck
{
    internal static void Run(Player player)
    {
        static void Check(bool ok, string message)
        {
            if (!ok) throw new InvalidOperationException("Kill Gu: " + message);
        }

        var pool = player.Character.CardPool.AllCards.ToArray();
        var killing = pool.Where(c => c.Tags.Contains(GuZhenRenTags.ShaDao)).ToArray();
        Check(killing is [ShaGu], "unexpected Killing card(s): " + string.Join(",", killing.Select(c => c.Id.Entry)));
        Check(ModSettingsPage.ResolvePath("kill") == GuZhenRenTags.ShaDao, "lost draft choice");
        Check(ModelDb.AllRelics.OfType<PathHeirloom>().All(r => r.PathTag != GuZhenRenTags.ShaDao) &&
            ModelDb.Relic<ShaYiNingZhu>().PathTag == GuZhenRenTags.ZhiDao, "heirloom path");
        Check(ModelDb.Card<DuanNianRenGu>().Tags.SequenceEqual([GuZhenRenTags.ZhiDao, ExpansionDaoTags.LianDao]), "refined blade");

        var room = CardCreationOptions.ForRoom(player, RoomType.Monster).GetPossibleCards(player).ToArray();
        foreach (var (card, path) in new (CardModel, CardTag)[] {
            (ModelDb.Card<ShaXinGu>(), GuZhenRenTags.ZhiDao), (ModelDb.Card<ShaNianGu>(), GuZhenRenTags.ZhiDao),
            (ModelDb.Card<AnShaGu>(), GuZhenRenTags.ZhiDao), (ModelDb.Card<BaiShaGu>(), GuZhenRenTags.ZhiDao),
            (ModelDb.Card<SuoHouGu>(), GuZhenRenTags.LiDao), (ModelDb.Card<CangFengGu>(), GuZhenRenTags.JianDao) })
        {
            Check(card.Tags.SequenceEqual([path]) && room.Contains(card) &&
                MainDaoResonanceSystem.GetCandidates(player, [card], [path], []).Single() == card, "new pool " + card.Id);
        }

        // Round-trip all four historical model IDs, not the user's save file.
        var retired = pool.OfType<RetiredKillCard>().ToArray();
        string[] oldIds = ["GZR_KZB_CARD_SHA_QI_GU", "GZR_KZB_CARD_ZHUI_MING_GU", "GZR_KZB_CARD_JUE_XI_GU", "GZR_KZB_CARD_CHI_XIN_SHA_GU"];
        Check(retired.Select(c => c.Id.Entry).ToHashSet().SetEquals(oldIds) && !room.OfType<RetiredKillCard>().Any() &&
            !CardFactory.FilterForCombat(retired).Any() && retired.All(c => !c.ShouldShowInCardLibrary && !c.IsAllowedInBlitz &&
                !c.CanBeGeneratedByModifiers && !c.CanBeGeneratedInCombat && !MainDaoResonanceSystem.IsStandardDroppableCard(c)), "retired pool leak");
        foreach (var model in retired)
        {
            var card = player.RunState.CreateCard(model, player);
            card.UpgradeInternal(silent: true);
            card.FinalizeUpgradeInternal();
            player.Deck.AddInternal(card, silent: true);
        }
        var info = JsonSerializationUtility.GetTypeInfo<SerializablePlayer>();
        var json = JsonSerializer.Serialize(player.ToSerializable(), info);
        player.SyncWithSerializedPlayer(JsonSerializer.Deserialize(json, info)!);
        var restored = player.Deck.Cards.OfType<RetiredKillCard>().ToArray();
        Check(restored.Length == 4 && restored.Select(c => c.Id.Entry).ToHashSet().SetEquals(oldIds) &&
            restored.All(c => c.IsUpgraded && !PromotionSystem.Options(player, c).Any() &&
                !c.GetDescriptionForPile(PileType.Deck).Contains('{')), "legacy deck round trip");
        GD.Print("[CombatCheck] Killing: sole Vital Gu, 6 reassignments and 4 hidden save-only cards passed");
    }
}
#endif
