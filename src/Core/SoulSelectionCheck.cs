#if COMBAT_CHECK
using Godot;
using GZR_KZB.Cards;
using GZR_KZB.Recipes;
using GZR_KZB.Relics;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.Core.Nodes.Screens.CardSelection;
using MegaCrit.Sts2.Core.Nodes.Screens.Overlays;
using MegaCrit.Sts2.Core.TestSupport;

namespace GZR_KZB.Core;

// The mock battle has no NRun. Supply an overlay host, not a card selector:
// the real grid must initialize during combat and complete via its own signals.
internal static class SoulSelectionCheck
{
    private static NOverlayStack _host = null!;
    private static NSimpleCardSelectScreen? _screen;

    private static bool Host(ref NOverlayStack __result) { __result = _host; return false; }

    private static bool Attach(IOverlayScreen screen)
    {
        _screen = (NSimpleCardSelectScreen)screen;
        TestMode.IsOn = false;
        ((SceneTree)Engine.GetMainLoop()).Root.AddChild(_screen);
        screen.AfterOverlayOpened();
        screen.AfterOverlayShown();
        return false;
    }

    private static bool Detach(IOverlayScreen screen)
    {
        TestMode.IsOn = true;
        screen.AfterOverlayClosed();
        _screen = null;
        return false;
    }

    private static void CheckCardHeaders()
    {
        var cards = ModelDb.AllCards.Where(c => c.Tags.Contains(ExpansionDaoTags.HunDao)).ToArray();
        var failures = new List<string>();
        var previews = 0;
        foreach (var model in cards)
        {
            var card = model.ToMutable();
            if (!GuZhenRenTagRules.HasEffectiveTag(card, ExpansionDaoTags.HunDao))
                throw new InvalidOperationException($"{card.Title} lost its Soul tag");
            if (card is GuiJiaoGu && card.HoverTips.OfType<HoverTip>().Count(t => t.Title?.StartsWith("魂道") == true) != 1)
                throw new InvalidOperationException("Expected exactly one Soul Pressure tip");
            foreach (var mode in new[] { CardPreviewMode.Normal, CardPreviewMode.Upgrade })
            {
                if (mode == CardPreviewMode.Upgrade)
                {
                    if (!card.IsUpgradable) continue;
                    card.UpgradePreviewType = CardUpgradePreviewType.Deck;
                    card.UpgradeInternal();
                    previews++;
                }
                var (title, text) = CombatSmokeCheck.DisplayCard(card, PileType.None, mode);
                var header = text.Split('\n', 2)[0];
                if (card is GuiJiaoGu or LangHunGu or LongHunGu or Shazhao.RanHunBaoYun)
                    GD.Print($"[CombatCheck] {title} ({mode}): {header}");
                if (header.Split('。').Count(word => word == "魂道") != 1 ||
                    card is GuiJiaoGu && header != "三转。魂道。" ||
                    card is LongHunGu && !header.Contains("变化道") ||
                    card is LangHunGu && card.Tags.Count() == 2 && !header.Contains("奴道") ||
                    card is Shazhao.RanHunBaoYun && (!header.Contains("运道") || !header.Contains("杀招")))
                    failures.Add($"{title} ({mode}): {header}");
            }
        }
        GD.Print($"[CombatCheck] Soul headers: {cards.Length} cards, {previews} upgrade previews, {failures.Count} failures");
        if (!cards.Any(c => c is GuiJiaoGu) || failures.Count != 0)
            throw new InvalidOperationException("Missing or duplicate Soul header: " + string.Join("; ", failures.Take(3)));
    }

    internal static async Task Run(Player player, CombatState combat)
    {
        CheckCardHeaders();
        var ledger = await RelicCmd.Obtain<SoulLedger>(player);
        ledger.Sessions = 6;
        player.SyncWithSerializedPlayer(player.ToSerializable());
        ledger = player.GetRelic<SoulLedger>()!;
        if (ledger.Sessions != 6 || ledger.Inherited) throw new InvalidOperationException("Expected pre-inheritance save");
        var patch = new Harmony("GZR_KZB.Test.SoulUI");
        _host = new NOverlayStack();
        try
        {
            var stack = typeof(NOverlayStack);
            patch.Patch(AccessTools.PropertyGetter(stack, "Instance"), prefix: new HarmonyMethod(typeof(SoulSelectionCheck), nameof(Host)));
            patch.Patch(AccessTools.Method(stack, "Push"), prefix: new HarmonyMethod(typeof(SoulSelectionCheck), nameof(Attach)));
            patch.Patch(AccessTools.Method(stack, "Remove"), prefix: new HarmonyMethod(typeof(SoulSelectionCheck), nameof(Detach)));
            foreach (var (level, count) in new[] { (6, 7), (10, 3), (15, 2) })
            foreach (var defer in new[] { true, false })
            {
                ledger.Sessions = level;
                var task = ledger.AfterPlayerTurnStartLate(new BlockingPlayerChoiceContext(), player);
                for (var i = 0; i < 40 && !task.IsCompleted && (_screen == null ||
                         !_screen.GetNode<NCardGrid>("%CardGrid").CurrentlyDisplayedCardHolders.Any()); i++) await Task.Delay(25);
                if (task.IsFaulted) await task;
                var screen = _screen ?? throw new InvalidOperationException($"Soul {level}: no grid opened");
                var label = screen.GetNode<RichTextLabel>("%BottomLabel").Text;
                var grid = screen.GetNode<NCardGrid>("%CardGrid");
                var holders = grid.CurrentlyDisplayedCardHolders.ToList();
                var confirm = screen.GetNode<NConfirmButton>("%Confirm");
                GD.Print($"[CombatCheck] Soul {level}: {holders.Count} cards, label={label}, defer={defer}");
                if (!label.Contains("下回合") || holders.Count != count || !confirm.IsVisibleInTree())
                    throw new InvalidOperationException($"Soul {level}: uninitialized grid/placeholder prompt");
                var cards = holders.Select(h => h.CardModel!).ToArray();
                if (cards.Any(c => c.Owner != player || !combat.ContainsCard(c) || c.Pile != null))
                    throw new InvalidOperationException("Preview not bound to the local combat");
                if (!defer) grid.EmitSignal(NCardGrid.SignalName.HolderPressed, holders[0]);
                if (!confirm.IsEnabled) throw new InvalidOperationException($"Soul {level}: confirm unavailable");
                TestMode.IsOn = true;
                confirm.EmitSignal(NClickableControl.SignalName.Released, confirm);
                await task.WaitAsync(TimeSpan.FromSeconds(2));
                if (_screen != null || cards.Any(c => combat.ContainsCard(c) || player.Deck.Cards.Contains(c)))
                    throw new InvalidOperationException($"Soul {level}: grid or previews leaked");
                if (defer)
                {
                    if ((level == 6 && (ledger.Inherited || player.GetRelic<YouHunZhenChuan>() != null)) ||
                        (level == 10 && ledger.Legacy != 0) || (level == 15 && ledger.SoulForm != 0))
                        throw new InvalidOperationException($"Soul {level}: defer consumed the choice");
                    continue;
                }
                if (player.PlayerCombatState!.AllCards.OfType<Shazhao.ExtensionShaZhaoCardBase>().Count(c => c.IsSoulTrial) != 1)
                    throw new InvalidOperationException($"Soul {level}: missing or duplicate trial move");
                if (!ledger.Inherited || player.Relics.OfType<ExtensionRecipeRelicBase>().Count() != 1 ||
                    (level >= 10 && ledger.Legacy == 0) || (level == 15 && ledger.SoulForm == 0))
                    throw new InvalidOperationException($"Soul {level}: confirm did not resolve the choice");
            }
        }
        finally
        {
            TestMode.IsOn = true;
            patch.UnpatchAll(patch.Id);
            _host.Free();
        }
    }
}
#endif
