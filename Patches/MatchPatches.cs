using System;
using HarmonyLib;

namespace GoFootModMenu.Patches;

[HarmonyPatch(typeof(MatchSimulationController), nameof(MatchSimulationController.Prepare))]
internal static class MatchPreparePatch
{
    private static void Postfix(MatchSimulationController __result)
    {
        MatchPatchHelper.Capture(__result);
    }
}

[HarmonyPatch(typeof(MatchSimulationController), nameof(MatchSimulationController.ForMatch))]
internal static class MatchForMatchPatch
{
    private static void Postfix(MatchSimulationController __result)
    {
        MatchPatchHelper.Capture(__result);
    }
}

[HarmonyPatch(typeof(MatchSimulationController), nameof(MatchSimulationController.Start))]
internal static class MatchStartPatch
{
    private static void Postfix(MatchSimulationController __instance)
    {
        MatchPatchHelper.Capture(__instance);
    }
}

[HarmonyPatch(typeof(MatchSimulationController), nameof(MatchSimulationController.Tick))]
internal static class MatchTickPatch
{
    private static void Postfix(MatchSimulationController __instance)
    {
        if (__instance == null || __instance.IsRemote || !ModContext.CanUseMod())
        {
            return;
        }

        ModContext.SetActiveMatch(__instance);

        if (ModConfig.Current.NoMatchFatigue && __instance.PlayerMatch != null)
        {
            foreach (MatchEngine.MatchPlayer p in ModActions.GetHumanMatchPlayers(__instance.PlayerMatch))
            {
                if (p.Energy < 100 || p.EnergyExact < 100f)
                {
                    p.Energy = 100;
                    p.EnergyExact = 100f;
                }
            }
        }
    }
}

internal static class MatchPatchHelper
{
    public static void Capture(MatchSimulationController? controller)
    {
        if (controller == null)
        {
            return;
        }

        ModContext.SetActiveMatch(controller);

        if (!controller.IsRemote && ModContext.CanUseMod() && Math.Abs(ModConfig.Current.MatchSpeedMultiplier - 1f) > 0.01f)
        {
            controller.Speed = ModConfig.Current.MatchSpeedMultiplier;
        }
    }
}
