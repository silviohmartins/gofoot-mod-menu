using System;
using System.Reflection;
using Godot;
using HarmonyLib;

namespace GoFootModMenu;

/// <summary>
/// Ponte (via reflection) com a tela de partida (<see cref="MatchDay"/>) para refletir na hora,
/// no gráfico de momentum, gols criados/removidos pelo mod. Os eventos do mod não passam pelo
/// fluxo de "newEvents" do tick, então o gráfico só os veria em uma reconstrução completa.
/// Toda falha é silenciosa (apenas log): o gol continua válido, só o ícone não aparece na hora.
/// </summary>
internal static class MatchDayBridge
{
    private static readonly FieldInfo? MomentumChartField = AccessTools.Field(typeof(MatchDay), "_momentumChart");
    private static readonly FieldInfo? HighlightedMatchField = AccessTools.Field(typeof(MatchDay), "_highlightedLiveMatch");
    private static readonly MethodInfo? IsMomentumChartEventMethod = AccessTools.Method(typeof(MatchDay), "IsMomentumChartEvent");

    private static WeakReference<MatchDay>? _cachedScreen;
    private static bool _warnedMissingFields;

    /// <summary>Adiciona o ícone do gol no gráfico, se a partida estiver destacada na tela.</summary>
    public static void AddGoalIcon(MatchEngine.LiveMatch match, MatchEngine.MatchEvent goal)
    {
        try
        {
            MomentumChart? chart = GetChartFor(match);
            if (chart == null)
            {
                return;
            }
            chart.AddEvent(ChartMinute(match, goal.Minute), goal.IsHome, goal.Type, goal.PlayerName, goal.Half);
        }
        catch (Exception ex)
        {
            ModLogger.Warn($"Não foi possível adicionar o ícone do gol no gráfico: {ex.Message}");
        }
    }

    /// <summary>Reconstrói os ícones do gráfico a partir de LiveMatch.Events (após remover um gol).</summary>
    public static void RebuildEventIcons(MatchEngine.LiveMatch match)
    {
        try
        {
            MomentumChart? chart = GetChartFor(match);
            if (chart == null)
            {
                return;
            }
            chart.ClearEvents();
            foreach (MatchEngine.MatchEvent ev in match.Events)
            {
                if (ev != null && IsChartEvent(ev.Type))
                {
                    chart.AddEvent(ChartMinute(match, ev.Minute), ev.IsHome, ev.Type, ev.PlayerName, ev.Half);
                }
            }
        }
        catch (Exception ex)
        {
            ModLogger.Warn($"Não foi possível reconstruir os ícones do gráfico: {ex.Message}");
        }
    }

    /// <summary>Redesenha o ponto de momentum do minuto informado (índice de MomentumHistory).</summary>
    public static void RefreshMomentumPoint(MatchEngine.LiveMatch match, int index)
    {
        try
        {
            if (index < 0 || index >= match.MomentumHistory.Length || index >= match.TotalMinutes)
            {
                return;
            }
            GetChartFor(match)?.SetMinute(index, match.MomentumHistory[index]);
        }
        catch (Exception ex)
        {
            ModLogger.Warn($"Não foi possível atualizar a linha de momentum: {ex.Message}");
        }
    }

    private static int ChartMinute(MatchEngine.LiveMatch match, int eventMinute)
    {
        // Mesma conversão usada pelo MatchDay.
        return Math.Clamp(eventMinute - 1, 0, Math.Max(0, match.TotalMinutes - 1));
    }

    private static bool IsChartEvent(string? type)
    {
        if (type == null)
        {
            return false;
        }
        if (IsMomentumChartEventMethod != null)
        {
            try
            {
                return (bool)IsMomentumChartEventMethod.Invoke(null, new object[] { type })!;
            }
            catch
            {
                // Assinatura mudou: deixa o próprio MomentumChart.AddEvent filtrar.
            }
        }
        return true;
    }

    private static MomentumChart? GetChartFor(MatchEngine.LiveMatch match)
    {
        if (MomentumChartField == null || HighlightedMatchField == null)
        {
            if (!_warnedMissingFields)
            {
                _warnedMissingFields = true;
                ModLogger.Warn("Campos privados do MatchDay não encontrados; ícones de gol do mod só aparecem na próxima reconstrução do gráfico.");
            }
            return null;
        }

        MatchDay? screen = FindScreen();
        if (screen == null)
        {
            return null;
        }

        // Só mexe no gráfico se ele estiver mostrando esta partida.
        if (!ReferenceEquals(HighlightedMatchField.GetValue(screen), match))
        {
            return null;
        }

        MomentumChart? chart = MomentumChartField.GetValue(screen) as MomentumChart;
        return chart != null && GodotObject.IsInstanceValid(chart) ? chart : null;
    }

    private static MatchDay? FindScreen()
    {
        if (_cachedScreen != null && _cachedScreen.TryGetTarget(out MatchDay? cached)
            && GodotObject.IsInstanceValid(cached) && cached.IsInsideTree())
        {
            return cached;
        }

        Node? root = (Engine.GetMainLoop() as SceneTree)?.Root;
        MatchDay? found = root == null ? null : FindInTree(root);
        _cachedScreen = found == null ? null : new WeakReference<MatchDay>(found);
        return found;
    }

    private static MatchDay? FindInTree(Node node)
    {
        if (node is MatchDay screen)
        {
            return screen;
        }
        foreach (Node child in node.GetChildren())
        {
            MatchDay? found = FindInTree(child);
            if (found != null)
            {
                return found;
            }
        }
        return null;
    }
}
