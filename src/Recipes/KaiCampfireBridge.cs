#if MY_GUZHENREN
using System.Reflection;
using System.Reflection.Emit;
using GZR_KZB.Core;
using HarmonyLib;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.RestSite;
using MegaCrit.Sts2.Core.Runs;
using ParentOption = MyGuZhenRen.RestSite.AssembleShaZhaoRestSiteOption;

namespace GZR_KZB.Recipes;

// Kai prunes non-crafting buttons after a successful rest action. Keep our
// button alongside theirs, without granting another rest or changing sync.
internal static class KaiCampfireBridge
{
    private static Action<Player>? _setPruneActive;

    internal static bool KeepCrafting(Player player) => _setPruneActive != null &&
        RunManager.Instance.RestSiteSynchronizer.GetOptionsForPlayer(player)
            .OfType<AssembleExtensionShaZhaoRestSiteOption>().Any();

    internal static void Initialize()
    {
        // Kai's single-to-double upgrade patch asks for exactly two even when
        // only one card remains. Skip only that expansion, not the game picker.
        try
        {
            if (ParentMod.FindType("Patches.CunGuangYinSmithPatch") is { } smith &&
                AccessTools.DeclaredMethod(smith, "Prefix", [typeof(Player), typeof(CardSelectorPrefs).MakeByRefType()]) is { } prefix)
                new Harmony(Entry.ModId + ".LastSmith").Patch(prefix,
                    prefix: new HarmonyMethod(typeof(KaiCampfireBridge), nameof(CanDouble)));
        }
        catch (Exception ex) { Entry.Logger.Warn($"Last-card smith guard unavailable: {ex.Message}"); }

        var type = ParentMod.FindType("Patches.RestSiteOptionPrunePatch");
        var sync = ParentMod.FindType("Patches.RestSiteChoiceSyncPatch");
        if (type == null || sync == null) return;
        var harmony = new Harmony(Entry.ModId + ".Campfire");
        try
        {
            var prune = AccessTools.DeclaredMethod(type, "Postfix");
            var guard = type.GetNestedTypes(BindingFlags.NonPublic).SelectMany(AccessTools.GetDeclaredMethods)
                .SingleOrDefault(m => m.Name.StartsWith("<Postfix>", StringComparison.Ordinal) &&
                    m.ReturnType == typeof(bool) && PatchProcessor.GetOriginalInstructions(m).Count(IsOptionCheck) == 1);
            var chosen = AccessTools.DeclaredMethod(sync, "OnAfterPlayerOptionChosen");
            var activate = AccessTools.DeclaredMethod(type, "SetPruneActive", [typeof(Player)]);
            if (prune == null || guard == null || chosen == null || activate == null ||
                PatchProcessor.GetOriginalInstructions(prune).Count(IsOptionCheck) != 1 ||
                PatchProcessor.GetOriginalInstructions(chosen).Count(IsRecipeQuery) != 1)
            {
                Entry.Logger.Warn("Campfire filter changed; keeping the parent rules.");
                return;
            }
            // Both the initial Any(button) and the removal loop must recognize an extension-only camp.
            var include = new HarmonyMethod(typeof(KaiCampfireBridge), nameof(IncludeExpansion));
            harmony.Patch(prune, transpiler: include);
            harmony.Patch(guard, transpiler: include);
            harmony.Patch(chosen, transpiler: new HarmonyMethod(typeof(KaiCampfireBridge), nameof(IncludeOnChoice)));
            _setPruneActive = activate.CreateDelegate<Action<Player>>();
        }
        catch (Exception ex)
        {
            harmony.UnpatchAll(harmony.Id);
            Entry.Logger.Warn($"Campfire integration unavailable: {ex.Message}");
        }
    }

    private static bool CanDouble(Player __0, CardSelectorPrefs __1) =>
        __1.MinSelect != 1 || __1.MaxSelect != 1 || __0.GetRelic<Parent.Relics.CunGuangYin>() == null ||
        __0.Deck.UpgradableCardCount >= 2;

    private static bool IsRecipeQuery(CodeInstruction code) => code.opcode == OpCodes.Call &&
        code.operand is MethodInfo { Name: "GetAvailableRecipes" } query &&
        query.DeclaringType == ParentMod.FindType("Systems.ShaZhaoRecipeSystem") &&
        query.GetParameters() is [{ ParameterType: var player }] && player == typeof(Player);

    private static IEnumerable<CodeInstruction> IncludeOnChoice(IEnumerable<CodeInstruction> instructions)
    {
        foreach (var code in instructions)
        {
            // This point is reached only after Kai's success, smith-bonus, tent, action and local-owner checks.
            if (IsRecipeQuery(code))
            {
                yield return new CodeInstruction(OpCodes.Dup).MoveLabelsFrom(code);
                yield return CodeInstruction.Call(typeof(KaiCampfireBridge), nameof(CheckExpansion));
            }
            yield return code;
        }
    }

    private static void CheckExpansion(Player player)
    {
        if (ExtensionRecipeCraftSystem.GetAvailableRecipes(player).Any() && KeepCrafting(player))
            _setPruneActive!(player);
    }

    private static bool IsOptionCheck(CodeInstruction code) =>
        code.opcode == OpCodes.Isinst && Equals(code.operand, typeof(ParentOption));

    private static IEnumerable<CodeInstruction> IncludeExpansion(IEnumerable<CodeInstruction> instructions)
    {
        foreach (var code in instructions)
        {
            if (IsOptionCheck(code))
            {
                code.opcode = OpCodes.Call;
                code.operand = AccessTools.Method(typeof(KaiCampfireBridge), nameof(AsCraft));
            }
            yield return code;
        }
    }

    private static RestSiteOption? AsCraft(RestSiteOption option) =>
        option is ParentOption or AssembleExtensionShaZhaoRestSiteOption ? option : null;
}
#endif
