using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Modding;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Screens.MainMenu;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Saves.Managers;
using STS2RitsuLib.Settings;

namespace GZR_KZB;

// Only compiled into the throwaway --headless test copy. The harness starts the
// following process, so capture the restart request rather than spawning a fourth.
internal static class ParentPickerCheck
{
    private static bool _restart;
    private static void RejectWrite() => throw new IOException("Injected failure");
    private static bool CaptureQuit()
    {
        _restart = OS.IsRestartOnExitSet();
        OS.SetRestartOnExit(false);
        return false;
    }

    internal static async Task Run()
    {
        if (DisplayServer.GetName() != "headless" || !OS.GetCmdlineArgs().Contains("--force-steam")) return;
        try
        {
            var game = NGame.Instance!;
            await game.GameStartupComplete;
            var tree = game.GetTree();
            async Task Frames(int count = 6)
            {
                for (var i = 0; i < count; ++i) await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
            }
            static void Check(bool condition, string detail)
            {
                if (!condition) throw new InvalidOperationException(detail);
            }
            await Frames();
            var m = NModalContainer.Instance!;
            var list = SaveManager.Instance.SettingsSave.ModSettings!.ModList;
            string Other() => string.Join(';', list.Where(r => r.Id is not (ParentPicker.Original or ParentPicker.Kai))
                .Select(r => $"{r.Id}/{r.Source}/{r.IsEnabled}"));
            var other = Other();
            var current = ModManager.Mods.Where(mod => mod.state == ModLoadState.Loaded &&
                mod.manifest?.id is ParentPicker.Original or ParentPicker.Kai).Select(mod => mod.manifest!.id).ToList();
            var parent = current.Count == 2 ? "both" : current.Single();
            var patch = new Harmony("GZR_KZB.OfflinePickerTest");
            var target = parent == ParentPicker.Original ? ParentPicker.Kai : ParentPicker.Original;
            var page = ModSettingsRegistry.GetPages().Single(p => p.ModId == "GZR_KZB");
            var buttons = page.Sections.Single(s => s.Id == "parent_picker").Entries.OfType<HostContextButtonModSettingsEntryDefinition>().ToList();
            Check(buttons.Count == 2, "missing picker actions");
            if (parent == "both")
            {
                Check(m.OpenModal is NEarlyAccessDisclaimer, "first launch modal was replaced");
                await ((NEarlyAccessDisclaimer)m.OpenModal!).CloseScreen();
                await Frames();
                var popup = (NErrorPopup)m.OpenModal!;
                var panel = popup.GetNode<NVerticalPopup>("VerticalPopup");
                var text = panel.GetNode<RichTextLabel>("Description");
                var choices = panel.GetNode<Control>("ParentChoices");
                var choice = choices.GetNode<Button>(target);
                GD.Print($"[ParentPickerCheck] body={text.GetRect()}, height={text.GetContentHeight()}, choices={choices.GetRect()}, later={panel.YesButton.GetRect()}");
                Check(choice.IsVisibleInTree() && !text.GetRect().Intersects(choices.GetRect()) &&
                    text.GetContentHeight() <= text.Size.Y + 1 && !choices.GetRect().Intersects(panel.YesButton.GetRect()), "picker layout");
                var saved = list.Select(r => r.IsEnabled).ToArray();
                panel.YesButton.ForceClick();
                await Frames();
                Check(m.OpenModal == null && saved.SequenceEqual(list.Select(r => r.IsEnabled)), "dismiss changed selection");
                var save = AccessTools.Method(typeof(SettingsSaveManager), nameof(SettingsSaveManager.SaveSettings));
                patch.Patch(save, prefix: new HarmonyMethod(typeof(ParentPickerCheck), nameof(RejectWrite)));
                try { buttons.Single(b => b.Id == target).Action(null!); }
                finally { patch.Unpatch(save, HarmonyPatchType.Prefix, patch.Id); }
                await Frames();
                Check(saved.SequenceEqual(list.Select(r => r.IsEnabled)), "failed write did not roll back");
                var notice = game.FindChild("RitsuModSettingsStyledModal*", true, false)!;
                notice.FindChildren("*", owned: false).OfType<ModSettingsTextButton>().Single().EmitSignal(BaseButton.SignalName.Pressed);
                await Frames();
                // Replay the conflict UI only in this test to exercise its actual buttons.
                AccessTools.Method(typeof(Bootstrap), "ShowConflictNotice").Invoke(null, null);
                await Frames();
                ((NErrorPopup)m.OpenModal!).GetNode<Button>("VerticalPopup/ParentChoices/" + target).EmitSignal(BaseButton.SignalName.Pressed);
            }
            else
            {
                Check(m.OpenModal == null && list.Single(r => r.Id == parent).IsEnabled && !list.Single(r => r.Id == target).IsEnabled,
                    "saved selection not restored");
                buttons.Single(b => b.Id == target).Action(null!);
            }
            await Frames();
            Check(list.Single(r => r.Id == target).IsEnabled && !list.Single(r => r.Id != target && r.Id is ParentPicker.Original or ParentPicker.Kai).IsEnabled &&
                Other() == other, "wrong toggles");
            var layer = game.FindChild("RitsuModSettingsStyledModal*", true, false) ?? throw new Exception("restart dialog missing");
            var actions = layer.FindChildren("*", owned: false).OfType<ModSettingsTextButton>().ToArray();
            Check(actions.Length == 2, "expected later and restart");
            var quit = AccessTools.Method(typeof(NGame), nameof(NGame.Quit));
            patch.Patch(quit, prefix: new HarmonyMethod(typeof(ParentPickerCheck), nameof(CaptureQuit)));
            try
            {
                actions[parent == "both" ? 0 : 1].EmitSignal(BaseButton.SignalName.Pressed);
                await Frames();
                Check(_restart == (parent != "both") && !OS.IsRestartOnExitSet(), "restart flag / later");
            }
            finally { patch.Unpatch(quit, HarmonyPatchType.Prefix, patch.Id); }
            game.ReloadMainMenu();
            await Frames(10);
            Check(m.OpenModal == null && game.MainMenu != null, "repeated popup");
            GD.Print($"[ParentPickerCheck] PASS {parent} -> {target}, restart={_restart}");
        }
        catch (Exception e) { GD.Print("[ParentPickerCheck] FAIL " + e); }
    }
}
