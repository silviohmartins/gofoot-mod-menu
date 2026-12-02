using System;
using System.Collections.Generic;
using System.IO;
using Godot;
using GoFootLoader.Api;
using HarmonyLib;
using SysDict = System.Collections.Generic.Dictionary<string, Godot.Variant>;
using GDict = Godot.Collections.Dictionary<string, Godot.Variant>;

namespace GoFootModMenu;

internal static class ModContext
{
    private static readonly AccessTools.FieldRef<SaveManager, string>? SavePathRef =
        TryCreateFieldRef<SaveManager, string>("_currentSavePath");

    private static IModContext? _loaderContext;
    private static WeakReference<MatchSimulationController>? _activeMatchRef;

    public static event Action<string, bool>? StatusMessage;

    public static void AttachLoaderContext(IModContext context)
    {
        _loaderContext = context;
    }

    private static AccessTools.FieldRef<T, TField>? TryCreateFieldRef<T, TField>(string name)
    {
        try
        {
            return AccessTools.FieldRefAccess<T, TField>(name);
        }
        catch (Exception ex)
        {
            ModLogger.Warn($"FieldRef não encontrado para {typeof(T).Name}.{name}: {ex.Message}");
            return null;
        }
    }

    public static void SetActiveMatch(MatchSimulationController? controller)
    {
        if (controller == null)
        {
            _activeMatchRef = null;
            return;
        }
        _activeMatchRef = new WeakReference<MatchSimulationController>(controller);
    }

    public static MatchSimulationController? GetActiveMatchController()
    {
        if (_activeMatchRef != null && _activeMatchRef.TryGetTarget(out MatchSimulationController? controller))
        {
            return controller;
        }
        return null;
    }

    public static MatchEngine.LiveMatch? GetActivePlayerMatch()
    {
        return GetActiveMatchController()?.PlayerMatch;
    }

    public static SysDict? GetSaveData()
    {
        SysDict? save = SaveManager.Instance?.SaveData;
        if (save != null && save.Count > 0)
        {
            return save;
        }
        SysDict? gmSave = GameManager.Instance?.CurrentSaveData;
        return gmSave != null && gmSave.Count > 0 ? gmSave : null;
    }

    public static string GetCurrentDate(SysDict? saveData)
    {
        if (saveData != null && saveData.TryGetValue("current_date", out Variant value))
        {
            return value.AsString();
        }
        return string.Empty;
    }

    public static bool IsOnlineOrRemote()
    {
        if (_loaderContext != null)
        {
            if (_loaderContext.IsOnlineOrRemote())
            {
                return true;
            }
            if (GetActiveMatchController()?.IsRemote == true)
            {
                return true;
            }
            return false;
        }

        try
        {
            if (GameSession.IsOnline)
            {
                return true;
            }
            if (OnlineService.Instance?.IsActive == true)
            {
                return true;
            }
            if (GetActiveMatchController()?.IsRemote == true)
            {
                return true;
            }

            SysDict? save = GetSaveData();
            if (save != null && save.TryGetValue("save_id", out Variant saveIdVar))
            {
                string saveId = saveIdVar.AsString();
                if (!string.IsNullOrEmpty(saveId) && MultiplayerSaves.Contains(saveId))
                {
                    return true;
                }
            }

            SaveManager? sm = SaveManager.Instance;
            if (sm != null && SavePathRef != null)
            {
                string path = SavePathRef(sm);
                if (!string.IsNullOrEmpty(path))
                {
                    string fileId = Path.GetFileNameWithoutExtension(path);
                    if (!string.IsNullOrEmpty(fileId) && MultiplayerSaves.Contains(fileId))
                    {
                        return true;
                    }
                }
            }
        }
        catch (Exception ex)
        {
            ModLogger.Warn($"Erro na verificação Online/Remote (bloqueando por segurança): {ex.Message}");
            return true;
        }

        return false;
    }

    public static bool CanUseMod()
    {
        return !IsOnlineOrRemote();
    }

    public static string GetHumanTeamId(SysDict? saveData)
    {
        if (saveData == null)
        {
            return string.Empty;
        }
        if (saveData.TryGetValue("player_team_id", out Variant pt) && !string.IsNullOrEmpty(pt.AsString()))
        {
            return pt.AsString();
        }
        foreach (string id in HumanCoachService.GetTeamIds(saveData))
        {
            if (!string.IsNullOrEmpty(id))
            {
                return id;
            }
        }
        return string.Empty;
    }

    public static bool TryGetHumanTeam(out SysDict saveData, out string teamId, out GDict team)
    {
        saveData = GetSaveData()!;
        teamId = string.Empty;
        team = null!;

        if (saveData == null)
        {
            return false;
        }

        teamId = GetHumanTeamId(saveData);
        if (string.IsNullOrEmpty(teamId))
        {
            return false;
        }

        if (SaveManager.Instance != null && SaveManager.Instance.TryGetTeamData(teamId, out GDict smTeam))
        {
            team = smTeam;
            return true;
        }

        return TeamService.TryGetTeam(saveData, teamId, out team);
    }

    public static GDict? GetHumanCoach(SysDict? saveData)
    {
        if (saveData == null || !saveData.TryGetValue("coaches", out Variant coachesVar) ||
            coachesVar.VariantType != Variant.Type.Array)
        {
            return null;
        }

        string coachId = saveData.TryGetValue("player_coach_id", out Variant cidVar)
            ? cidVar.AsString()
            : string.Empty;

        if (string.IsNullOrEmpty(coachId))
        {
            IReadOnlyList<string> ids = HumanCoachService.GetCoachIds(saveData);
            if (ids.Count > 0)
            {
                coachId = ids[0];
            }
        }

        if (string.IsNullOrEmpty(coachId))
        {
            return null;
        }

        foreach (Variant item in coachesVar.AsGodotArray())
        {
            if (item.VariantType != Variant.Type.Dictionary)
            {
                continue;
            }
            GDict coach = item.AsGodotDictionary<string, Variant>();
            if (coach.TryGetValue("id", out Variant idVar) && idVar.AsString() == coachId)
            {
                return coach;
            }
        }
        return null;
    }

    public static bool IsHumanTeamId(string? teamId)
    {
        if (string.IsNullOrEmpty(teamId))
        {
            return false;
        }
        SysDict? save = GetSaveData();
        if (save == null)
        {
            return false;
        }
        return HumanCoachService.IsHumanTeam(save, teamId) || teamId == GetHumanTeamId(save);
    }

    public static bool IsHumanTeamDict(GDict? team)
    {
        if (team == null || !team.TryGetValue("id", out Variant idVar))
        {
            return false;
        }
        return IsHumanTeamId(idVar.AsString());
    }

    public static void NotifySuccess(string message)
    {
        ModLogger.Info($"[Toast+] {message}");
        StatusMessage?.Invoke(message, false);
        if (_loaderContext != null)
        {
            _loaderContext.ShowToast(message, ToastKind.Success);
            return;
        }
        try
        {
            ToastManager.ShowSuccess(message);
        }
        catch (Exception ex)
        {
            ModLogger.Warn($"ToastManager.ShowSuccess falhou: {ex.Message}");
        }
    }

    public static void NotifyWarning(string message)
    {
        ModLogger.Warn($"[Toast!] {message}");
        StatusMessage?.Invoke(message, true);
        if (_loaderContext != null)
        {
            _loaderContext.ShowToast(message, ToastKind.Warning);
            return;
        }
        try
        {
            ToastManager.ShowWarning(message);
        }
        catch (Exception ex)
        {
            ModLogger.Warn($"ToastManager.ShowWarning falhou: {ex.Message}");
        }
    }

    public static void NotifyDanger(string message)
    {
        ModLogger.Error($"[ToastX] {message}");
        StatusMessage?.Invoke(message, true);
        if (_loaderContext != null)
        {
            _loaderContext.ShowToast(message, ToastKind.Danger);
            return;
        }
        try
        {
            ToastManager.ShowDanger(message);
        }
        catch (Exception ex)
        {
            ModLogger.Warn($"ToastManager.ShowDanger falhou: {ex.Message}");
        }
    }
}
