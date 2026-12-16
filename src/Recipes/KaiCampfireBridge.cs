#if MY_GUZHENREN
using System.Reflection.Emit;
using GZR_KZB.Core;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.RestSite;
using ParentOption = MyGuZhenRen.RestSite.AssembleShaZhaoRestSiteOption;

namespace GZR_KZB.Recipes;

// Kai prunes non-crafting buttons after a successful rest action. Keep our
// button alongside theirs, without granting another rest or changing sync.
internal static class KaiCampfireBridge
{
    internal static void Initialize()
    {
        var type = ParentMod.FindType("Patches.RestSiteOptionPrunePatch");
        if (type == null) return;
        var harmony = new Harmony(Entry.ModId + ".Campfire");
        try
        {
            var prune = AccessTools.DeclaredMethod(type, "Postfix");
            if (prune == null || PatchProcessor.GetOriginalInstructions(prune).Count(IsOptionCheck) != 1)
            {
                Entry.Logger.Warn("Campfire filter changed; keeping the parent rules.");
                return;
            }
            harmony.Patch(prune, transpiler: new HarmonyMethod(typeof(KaiCampfireBridge), nameof(IncludeExpansion)));
        }
        catch (Exception ex)
        {
            harmony.UnpatchAll(harmony.Id);
            Entry.Logger.Warn($"Campfire integration unavailable: {ex.Message}");
        }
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
