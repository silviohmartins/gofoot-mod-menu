using System;
using Godot;
using HarmonyLib;
using SysDict = System.Collections.Generic.Dictionary<string, Godot.Variant>;
using GDict = Godot.Collections.Dictionary<string, Godot.Variant>;

namespace GoFootModMenu.Patches;

[HarmonyPatch(typeof(PlayerEnergyService), nameof(PlayerEnergyService.ApplyMatchEnergyToTeam))]
internal static class PlayerEnergyPatch
{
    private static bool Prefix(TeamService.TeamIndex teams, string teamId)
    {
        if (!ModConfig.Current.NoMatchFatigue || !ModContext.CanUseMod())
        {
            return true;
        }
        if (!ModContext.IsHumanTeamId(teamId))
        {
            return true;
        }

        if (teams != null && teams.TryGet(teamId, out GDict team))
        {
            foreach (GDict player in PlayerService.GetRoster(team))
            {
                player["energia"] = PlayerEnergyService.MaxEnergy;
                player.Remove(PlayerEnergyService.RecoveryBlockedUntilKey);
            }
        }
        return false;
    }
}

[HarmonyPatch(typeof(PlayerInjuryService), nameof(PlayerInjuryService.TryCreateMatchInjury))]
internal static class PlayerInjuryPatch
{
    private static bool Prefix(string teamId, ref MatchEngine.MatchEvent? __result)
    {
        if (!ModConfig.Current.NoInjuries || !ModContext.CanUseMod())
        {
            return true;
        }
        if (!ModContext.IsHumanTeamId(teamId))
        {
            return true;
        }

        __result = null;
        return false;
    }
}

[HarmonyPatch(typeof(PlayerDisciplineService), nameof(PlayerDisciplineService.Apply))]
internal static class PlayerDisciplinePatch
{
    private static void Postfix(SysDict saveData)
    {
        if (!ModConfig.Current.NoDiscipline || !ModContext.CanUseMod() || saveData == null)
        {
            return;
        }

        string teamId = ModContext.GetHumanTeamId(saveData);
        if (!string.IsNullOrEmpty(teamId) && TeamService.TryGetTeam(saveData, teamId, out GDict team))
        {
            ModActions.ClearSquadDisciplineSilent(saveData, team);
        }
    }
}
