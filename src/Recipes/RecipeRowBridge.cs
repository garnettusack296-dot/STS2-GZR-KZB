using System.Reflection;
using System.Reflection.Emit;
using GuZhenRen.Relics;
using GZR_KZB.Core;
using HarmonyLib;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Relics;

namespace GZR_KZB.Recipes;

// Keep the parent's row creation, ordering, resizing, navigation and removal intact.
// Its two layout predicates use `is AbstractRecipeRelic` and the inverse. Broaden
// only these type tests, not the parent's drop, crafting or right-click rules.
internal static class RecipeRowBridge
{
    internal static void Initialize()
    {
        var layout = typeof(GuZhenRen.Entry).Assembly.GetType("GuZhenRen.Patches.KillerMoveRelicRowPatch");
        if (layout == null) return;
        var harmony = new Harmony(Entry.ModId + ".RecipeRow");
        try
        {
            var filters = layout.GetNestedTypes(BindingFlags.NonPublic)
                .SelectMany(t => AccessTools.GetDeclaredMethods(t))
                .Where(m => m.Name.StartsWith("<ApplyRecipeLayout>", StringComparison.Ordinal) &&
                    m.ReturnType == typeof(bool) && m.GetParameters() is [{ ParameterType: var type }] &&
                    type == typeof(NRelicInventoryHolder) &&
                    PatchProcessor.GetOriginalInstructions(m).Count(IsRecipeCheck) == 1).ToArray();
            if (filters.Length != 2)
            {
                Entry.Logger.Warn("Recipe row filters changed; leaving the parent layout intact.");
                return;
            }
            foreach (var filter in filters)
                harmony.Patch(filter, transpiler: new HarmonyMethod(typeof(RecipeRowBridge), nameof(IncludeExpansion)));
        }
        catch (Exception ex)
        {
            harmony.UnpatchAll(harmony.Id);
            Entry.Logger.Warn($"Recipe row integration unavailable: {ex.Message}");
        }
    }

    private static bool IsRecipeCheck(CodeInstruction code) =>
        code.opcode == OpCodes.Isinst && Equals(code.operand, typeof(AbstractRecipeRelic));

    private static IEnumerable<CodeInstruction> IncludeExpansion(IEnumerable<CodeInstruction> instructions)
    {
        foreach (var code in instructions)
        {
            if (IsRecipeCheck(code))
            {
                code.opcode = OpCodes.Call;
                code.operand = AccessTools.Method(typeof(RecipeRowBridge), nameof(AsRecipe));
            }
            yield return code;
        }
    }

    private static RelicModel? AsRecipe(RelicModel model) =>
        model is AbstractRecipeRelic or ExtensionRecipeRelicBase ? model : null;
}
