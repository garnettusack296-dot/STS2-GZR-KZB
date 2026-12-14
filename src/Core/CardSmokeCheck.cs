using Godot;
using GZR_KZB.Assets;
using GZR_KZB.Cards;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;

namespace GZR_KZB.Core;

// Opt-in local integration test. Runs on the main thread, never touches a player's deck.
internal static class CardSmokeCheck
{
    internal static void ScheduleIfRequested()
    {
#if COMBAT_CHECK
        if (CombatSmokeCheck.Schedule()) return;
#endif
        var names = System.Environment.GetEnvironmentVariable("GZR_KZB_CHECK_CARDS");
        if (string.IsNullOrEmpty(names) || Engine.GetMainLoop() is not SceneTree tree) return;
        Entry.Logger.Info("[CardCheck] Scheduled after initial load.");
        tree.CreateTimer(2).Timeout += () =>
        {
            try
            {
                Check(names.Split(','));
                LineageSmokeCheck.Check();
            }
            catch (Exception ex) { Entry.Logger.Warn($"[CardCheck] interrupted: {ex}"); }
        };
    }

    private static void Check(string[] names)
    {
        var pool = ModelDb.AllCards.OfType<ExtensionGuCardBase>().ToDictionary(c => c.GetType().Name);
        var passed = 0;
        foreach (var name in names)
        {
            try
            {
                var model = pool[name];
                var card = model.ToMutable();
                var before = card.GetDescriptionForPile(PileType.None);
                card.UpgradeInternal(silent: true);
                card.FinalizeUpgradeInternal();
                var after = card.GetDescriptionForPile(PileType.None);
                if (string.IsNullOrWhiteSpace(model.Title) || string.IsNullOrWhiteSpace(before) ||
                    string.IsNullOrWhiteSpace(after) || before.Contains('{') || after.Contains('{'))
                    throw new InvalidOperationException($"Unresolved text: {before} / {after}");
                var portrait = model.Portrait;
                if (model.PortraitPath != ModAssetPaths.CardArt(name) || portrait == null ||
                    portrait.GetWidth() != 500 || portrait.GetHeight() != 380)
                    throw new InvalidOperationException($"Unexpected portrait: {model.PortraitPath}, {portrait?.GetSize()}");
                passed++;
            }
            catch (Exception ex) { Entry.Logger.Warn($"[CardCheck] {name}: {ex.Message}"); }
        }
        Entry.Logger.Info($"[CardCheck] {passed}/{names.Length} loaded, formatted, upgraded and illustrated.");
    }
}
