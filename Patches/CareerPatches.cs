using HarmonyLib;
using SysDict = System.Collections.Generic.Dictionary<string, Godot.Variant>;

namespace GoFootModMenu.Patches;

[HarmonyPatch(typeof(CoachConfidenceService), nameof(CoachConfidenceService.IsDismissalDisabled))]
internal static class CoachDismissalPatch
{
    private static bool Prefix(SysDict save, string coachId, ref bool __result)
    {
        if (!ModConfig.Current.DismissalImmunity || !ModContext.CanUseMod())
        {
            return true;
        }
        if (!HumanCoachService.IsHumanCoach(save, coachId))
        {
            return true;
        }

        __result = true;
        return false;
    }
}

[HarmonyPatch(typeof(CareerDifficulty), nameof(CareerDifficulty.IsTalentHidden))]
internal static class RevealHiddenTalentsPatch
{
    private static bool Prefix(ref bool __result)
    {
        if (!ModConfig.Current.RevealHiddenTalents || !ModContext.CanUseMod())
        {
            return true;
        }

        __result = false;
        return false;
    }
}
