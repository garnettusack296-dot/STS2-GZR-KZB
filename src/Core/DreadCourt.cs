using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Multiplayer.Game.Lobby;
using MegaCrit.Sts2.Core.Nodes.Screens.CharacterSelect;
using MegaCrit.Sts2.Core.Nodes.Screens.Dread;
using MegaCrit.Sts2.Core.Runs;

namespace GZR_KZB.Core;

// The original 0.8.3-beta.6 parent only hooks the standard character screen.
// Use its actual draggable control, host/client binding and act selection policy.
internal static class DreadCourt
{
    private const string Panel = ParentMod.Id + "LongGongAct4Option";
    private static AccessTools.FieldRef<NCharacterSelectScreen, StartRunLobby> _lobby = null!;
    private static Action<NCharacterSelectScreen> _create = null!, _configure = null!;
    private static Action<NCharacterSelectScreen, List<ActModel>> _begin = null!;

    internal static void Initialize()
    {
        var harmony = new Harmony(Entry.ModId + ".DreadCourt");
        try
        {
            var parent = ParentMod.FindType("Patches.LongGongAct4CharacterSelectPatch");
            var screen = typeof(NDreadScreen);
            // Kai and newer parents can provide this themselves, even if their
            // patches haven't been applied yet when our initializer runs.
            if (parent == null || AccessTools.GetDeclaredMethods(parent).Any(method =>
                    method.GetParameters().FirstOrDefault()?.ParameterType == screen)) return;

            _lobby = AccessTools.FieldRefAccess<NCharacterSelectScreen, StartRunLobby>("_lobby");
            _create = AccessTools.DeclaredMethod(parent, "PostfixReady").CreateDelegate<Action<NCharacterSelectScreen>>();
            _configure = AccessTools.DeclaredMethod(parent, "ConfigureForLobby").CreateDelegate<Action<NCharacterSelectScreen>>();
            _begin = AccessTools.DeclaredMethod(parent, "PrefixBeginRun").CreateDelegate<Action<NCharacterSelectScreen, List<ActModel>>>();

            foreach (var name in new[] { nameof(NDreadScreen.InitializeSingleplayer),
                nameof(NDreadScreen.InitializeMultiplayerAsHost), nameof(NDreadScreen.InitializeMultiplayerAsClient) })
                harmony.Patch(AccessTools.DeclaredMethod(screen, name), postfix: new HarmonyMethod(typeof(DreadCourt), nameof(Attach)));
            foreach (var name in new[] { nameof(NDreadScreen.PlayerConnected), nameof(NDreadScreen.PlayerChanged),
                nameof(NDreadScreen.RemotePlayerDisconnected) })
                harmony.Patch(AccessTools.DeclaredMethod(screen, name), postfix: new HarmonyMethod(typeof(DreadCourt), nameof(Refresh)));
            harmony.Patch(AccessTools.DeclaredMethod(screen, nameof(NDreadScreen.OnSubmenuClosed)),
                prefix: new HarmonyMethod(typeof(DreadCourt), nameof(Detach)));
            harmony.Patch(AccessTools.DeclaredMethod(screen, nameof(NDreadScreen.BeginRun)),
                prefix: new HarmonyMethod(typeof(DreadCourt), nameof(Begin)));
        }
        catch (Exception ex)
        {
            harmony.UnpatchAll(harmony.Id);
            Entry.Logger.Warn($"[HeavenRoute] Dread selection unavailable: {ex.Message}");
        }
    }

    // Parent callbacks require NCharacterSelectScreen, but only read its Lobby
    // and panel. This empty adapter never enters the tree or creates a new lobby.
    private static void WithLobby(NDreadScreen screen, Action<NCharacterSelectScreen> apply)
    {
        if (screen.Lobby is not { GameMode: GameMode.Dread, IsCustom: false } lobby) return;
        var adapter = new NCharacterSelectScreen();
        try
        {
            _lobby(adapter) = lobby;
            apply(adapter);
        }
        finally { adapter.Free(); }
    }

    private static void Attach(NDreadScreen __instance)
    {
        Detach(__instance);
        WithLobby(__instance, adapter =>
        {
            _create(adapter);
            _configure(adapter);
            adapter.GetNode<Control>(Panel).Reparent(__instance, keepGlobalTransform: false);
        });
    }

    // SetLocalCharacter and remote changes both notify PlayerChanged.
    private static void Refresh(NDreadScreen __instance)
    {
        if (__instance.GetNodeOrNull<Control>(Panel) is { } panel)
            panel.Visible = __instance.Lobby.Players.Any(p => p.character is FangYuanCharacter);
    }

    private static void Detach(NDreadScreen __instance)
    {
        // The parent's LobbyBinding unregisters its handlers on tree exit.
        __instance.GetNodeOrNull<Control>(Panel)?.Free();
    }

    private static void Begin(NDreadScreen __instance, List<ActModel> acts) =>
        WithLobby(__instance, adapter => _begin(adapter, acts));
}
