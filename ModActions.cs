using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using Godot;
using HarmonyLib;
using Godot.Collections;
using SysDict = System.Collections.Generic.Dictionary<string, Godot.Variant>;
using GDict = Godot.Collections.Dictionary<string, Godot.Variant>;

namespace GoFootModMenu;

internal readonly record struct PlayerSearchEntry(
    string TeamId,
    string TeamName,
    string PlayerKey,
    string PlayerName,
    string Position,
    int Over,
    int Talent,
    int Age,
    long MarketValue);

internal static class ModActions
{
    private static readonly string[] OutfieldKeys = { "TEC", "ATA", "DEF", "FIS", "MEN" };
    private static readonly string[] GoalkeeperKeys = { "REF", "POS", "AER", "SAI", "MEN" };

    // ==================== FINANÇAS & CLUBE ====================

    public static bool AddMoney(long displayAmount)
    {
        if (!GuardActiveSave(out SysDict save, out string teamId, out GDict team))
        {
            return false;
        }

        try
        {
            long euroAmount = MoneyFormatter.ToEuroAmount(displayAmount);
            if (euroAmount <= 0)
            {
                ModContext.NotifyWarning("Valor inválido para crédito.");
                return false;
            }

            FinanceService.Credit(save, team, euroAmount, FinanceCategory.OtherIncome, Variant.CreateFrom("Mod Menu"));
            FinanceService.AnnounceBalance(teamId, FinanceService.GetBalance(team));
            ModContext.NotifySuccess($"Saldo creditado: +{FinanceService.FormatShort(euroAmount)}");
            return true;
        }
        catch (Exception ex)
        {
            return Fail("Erro ao adicionar dinheiro", ex);
        }
    }

    public static bool ClearBankDebt()
    {
        if (!GuardActiveSave(out _, out _, out GDict team))
        {
            return false;
        }

        try
        {
            GDict finance = SaveManager.GetOrCreateFinanceiro(team);
            finance["emprestimo_valor"] = 0L;
            ModContext.NotifySuccess("Dívida bancária zerada.");
            return true;
        }
        catch (Exception ex)
        {
            return Fail("Erro ao zerar dívida", ex);
        }
    }

    public static bool CompleteStadiumWorks()
    {
        if (!GuardActiveSave(out _, out string teamId, out GDict team))
        {
            return false;
        }

        try
        {
            GDict? stadium = StadiumService.Embedded(team);
            if (stadium == null)
            {
                ModContext.NotifyWarning("Estádio não encontrado para o clube atual.");
                return false;
            }

            bool hasStandWork = StadiumService.HasWork(stadium);
            bool hasPitchWork = PitchService.HasWork(stadium);
            if (!hasStandWork && !hasPitchWork)
            {
                ModContext.NotifyWarning("Não há obras em andamento no estádio ou no gramado.");
                return false;
            }

            bool standCompleted = false;
            if (hasStandWork)
            {
                StadiumService.Normalize(stadium);
                foreach (GDict work in StadiumService.Works(stadium))
                {
                    work["obra_conclusao"] = "1900-01-01";
                }

                standCompleted = StadiumService.Complete(stadium, "9999-12-31");
            }

            bool pitchCompleted = hasPitchWork && PitchService.Complete(stadium, "9999-12-31");
            bool completed = standCompleted || pitchCompleted;
            StadiumService.NotifyChanged(teamId);
            if (completed)
            {
                string message = (standCompleted, pitchCompleted) switch
                {
                    (true, true) => "Obras do estádio e do gramado concluídas instantaneamente!",
                    (false, true) => "Obra do gramado concluída instantaneamente!",
                    _ => "Obras do estádio concluídas instantaneamente!"
                };
                ModContext.NotifySuccess(message);
            }
            else
            {
                ModContext.NotifyWarning("Nenhuma obra pendente foi concluída.");
            }
            return completed;
        }
        catch (Exception ex)
        {
            return Fail("Erro ao concluir obras do estádio", ex);
        }
    }

    public static bool MaxOutStadium()
    {
        if (!GuardActiveSave(out _, out string teamId, out GDict team))
        {
            return false;
        }

        try
        {
            GDict? stadium = StadiumService.Embedded(team);
            if (stadium == null)
            {
                ModContext.NotifyWarning("Estádio não encontrado para o clube atual.");
                return false;
            }

            StadiumService.Normalize(stadium);
            if (StadiumService.HasWork(stadium))
            {
                foreach (GDict work in StadiumService.Works(stadium))
                {
                    work["obra_conclusao"] = "1900-01-01";
                }
                StadiumService.Complete(stadium, "9999-12-31");
            }

            Array<GDict> slots = StadiumService.Slots(stadium);
            for (int i = 0; i < slots.Count; i++)
            {
                StadiumService.Replace(stadium, i, 5);
            }

            MaxOutPitch(stadium);

            StadiumService.NotifyChanged(teamId);
            string pitchName = Loc.T(PitchService.Name(PitchService.Level(team)));
            ModContext.NotifySuccess(
                $"Estádio e gramado maximizados! Capacidade: {StadiumService.AvailableCapacity(team):N0} | Gramado: {pitchName}");
            return true;
        }
        catch (Exception ex)
        {
            return Fail("Erro ao maximizar estádio", ex);
        }
    }

    private static void MaxOutPitch(GDict stadium)
    {
        if (PitchService.HasWork(stadium))
        {
            PitchService.Complete(stadium, "9999-12-31");
        }

        GDict pitch;
        if (stadium.TryGetValue(PitchService.Key, out Variant pitchVar) &&
            pitchVar.VariantType == Variant.Type.Dictionary)
        {
            pitch = pitchVar.AsGodotDictionary<string, Variant>();
        }
        else
        {
            pitch = new GDict();
            stadium[PitchService.Key] = pitch;
        }

        pitch["nivel"] = PitchService.MaxLevel;
        pitch.Remove("obra");
        pitch.Remove("desgaste");
        pitch.Remove("desgaste_data");
        pitch.Remove("chuva_jogos");
    }

    public static bool MaxOutAcademy()
    {
        if (!GuardActiveSave(out SysDict save, out _, out GDict team))
        {
            return false;
        }

        try
        {
            foreach (AcademyArea area in Enum.GetValues<AcademyArea>())
            {
                AcademyService.Award(save, team, area, 1000);
            }
            ModContext.NotifySuccess("Academia da base evoluída para o nível máximo (5)!");
            return true;
        }
        catch (Exception ex)
        {
            return Fail("Erro ao evoluir academia", ex);
        }
    }

    // ==================== ELENCO ====================

    public static bool RestoreSquadEnergy()
    {
        if (!GuardActiveSave(out _, out _, out GDict team))
        {
            return false;
        }

        try
        {
            int count = 0;
            foreach (GDict player in PlayerService.GetRoster(team))
            {
                player["energia"] = PlayerEnergyService.MaxEnergy;
                player.Remove(PlayerEnergyService.RecoveryBlockedUntilKey);
                count++;
            }

            ModContext.NotifySuccess($"Energia restaurada para 100% em {count} jogadores.");
            return true;
        }
        catch (Exception ex)
        {
            return Fail("Erro ao restaurar energia do elenco", ex);
        }
    }

    public static bool HealSquadInjuries()
    {
        if (!GuardActiveSave(out _, out _, out GDict team))
        {
            return false;
        }

        try
        {
            int healed = 0;
            foreach (GDict player in PlayerService.GetRoster(team))
            {
                if (ClearPlayerInjury(player))
                {
                    if (!player.TryGetValue("energia", out Variant e) || e.AsInt32() <= 0)
                    {
                        player["energia"] = PlayerEnergyService.MaxEnergy;
                    }
                    healed++;
                }
            }

            ModContext.NotifySuccess(healed > 0
                ? $"{healed} jogador(es) curado(s)!"
                : "Nenhum jogador lesionado no elenco.");
            return true;
        }
        catch (Exception ex)
        {
            return Fail("Erro ao curar lesões", ex);
        }
    }

    public static bool RestoreSquadFull()
    {
        if (!GuardActiveSave(out SysDict save, out _, out GDict team))
        {
            return false;
        }

        try
        {
            int count = 0;
            int healed = 0;
            foreach (GDict player in PlayerService.GetRoster(team))
            {
                player["energia"] = PlayerEnergyService.MaxEnergy;
                player.Remove(PlayerEnergyService.RecoveryBlockedUntilKey);
                if (ClearPlayerInjury(player))
                {
                    healed++;
                }
                count++;
            }

            int cleared = ClearSquadDisciplineSilent(save, team);
            ModContext.NotifySuccess(
                $"Elenco restaurado: {count} energia 100%, {healed} curado(s), {cleared} punição(ões) limpa(s).");
            return true;
        }
        catch (Exception ex)
        {
            return Fail("Erro ao restaurar elenco completo", ex);
        }
    }

    public static (int Total, int AvgEnergy, int Injured, int Suspended) GetSquadHealthStats(SysDict save, GDict team)
    {
        Array<GDict> roster = PlayerService.GetRoster(team);
        int total = roster.Count;
        if (total == 0)
        {
            return (0, 0, 0, 0);
        }

        int energySum = 0;
        int injured = 0;
        HashSet<string> suspendedKeys = new(StringComparer.Ordinal);
        HashSet<string> rosterKeys = new(StringComparer.Ordinal);

        foreach (GDict player in roster)
        {
            int energy = player.TryGetValue("energia", out Variant eVar)
                ? Math.Clamp(eVar.AsInt32(), 0, PlayerEnergyService.MaxEnergy)
                : PlayerEnergyService.MaxEnergy;
            energySum += energy;

            if (IsPlayerInjured(player))
            {
                injured++;
            }

            string key = PlayerService.GetPlayerKey(player);
            if (!string.IsNullOrEmpty(key))
            {
                rosterKeys.Add(key);
                if (player.TryGetValue("match_suspended", out Variant ms) && ms.AsBool())
                {
                    suspendedKeys.Add(key);
                }
            }
        }

        if (rosterKeys.Count > 0 && save != null)
        {
            if (save.TryGetValue("competition_bans", out Variant bansVar) &&
                bansVar.VariantType == Variant.Type.Dictionary)
            {
                GDict bans = bansVar.AsGodotDictionary<string, Variant>();
                foreach (string key in rosterKeys)
                {
                    if (bans.TryGetValue(key, out Variant banVal) && banVal.AsInt32() > 0)
                    {
                        suspendedKeys.Add(key);
                    }
                }
            }

            if (save.TryGetValue("competition_discipline", out Variant discVar) &&
                discVar.VariantType == Variant.Type.Dictionary)
            {
                GDict comps = discVar.AsGodotDictionary<string, Variant>();
                foreach (Variant compVal in comps.Values)
                {
                    if (compVal.VariantType != Variant.Type.Dictionary)
                    {
                        continue;
                    }
                    GDict records = compVal.AsGodotDictionary<string, Variant>();
                    foreach (string key in rosterKeys)
                    {
                        if (records.TryGetValue(key, out Variant recVar) &&
                            recVar.VariantType == Variant.Type.Dictionary)
                        {
                            GDict rec = recVar.AsGodotDictionary<string, Variant>();
                            if (rec.TryGetValue("suspension_games", out Variant s) && s.AsInt32() > 0)
                            {
                                suspendedKeys.Add(key);
                            }
                        }
                    }
                }
            }
        }

        int avgEnergy = (int)Math.Round(energySum / (double)total);
        return (total, avgEnergy, injured, suspendedKeys.Count);
    }

    private static bool IsPlayerInjured(GDict player)
    {
        return PlayerInjuryService.IsInjured(player) ||
               (player.TryGetValue("injury_days_remaining", out Variant d) && d.AsInt32() > 0);
    }

    private static bool ClearPlayerInjury(GDict player)
    {
        bool wasInjured = IsPlayerInjured(player);
        player["lesionado"] = false;
        player["injury_days_remaining"] = 0;
        player["injury_name"] = string.Empty;
        player["injury_tip"] = string.Empty;
        player["injury_medical"] = false;
        player["injury_severe"] = false;
        return wasInjured;
    }

    public static int ClearSquadDisciplineSilent(SysDict save, GDict team)
    {
        int cleared = 0;
        Array<GDict> roster = PlayerService.GetRoster(team);
        HashSet<string> keys = new(StringComparer.Ordinal);
        foreach (GDict player in roster)
        {
            string key = PlayerService.GetPlayerKey(player);
            if (!string.IsNullOrEmpty(key))
            {
                keys.Add(key);
            }
            if (player.TryGetValue("match_suspended", out Variant ms) && ms.AsBool())
            {
                player["match_suspended"] = false;
                cleared++;
            }
        }

        if (keys.Count == 0)
        {
            return cleared;
        }

        if (save.TryGetValue("competition_discipline", out Variant discVar) &&
            discVar.VariantType == Variant.Type.Dictionary)
        {
            GDict comps = discVar.AsGodotDictionary<string, Variant>();
            foreach (Variant compVal in comps.Values)
            {
                if (compVal.VariantType != Variant.Type.Dictionary)
                {
                    continue;
                }
                GDict records = compVal.AsGodotDictionary<string, Variant>();
                foreach (string key in keys)
                {
                    if (!records.TryGetValue(key, out Variant recVar) ||
                        recVar.VariantType != Variant.Type.Dictionary)
                    {
                        continue;
                    }
                    GDict rec = recVar.AsGodotDictionary<string, Variant>();
                    int yellows = rec.TryGetValue("yellow_cards", out Variant y) ? y.AsInt32() : 0;
                    int susp = rec.TryGetValue("suspension_games", out Variant s) ? s.AsInt32() : 0;
                    if (yellows > 0 || susp > 0)
                    {
                        rec["yellow_cards"] = 0;
                        rec["suspension_games"] = 0;
                        rec["suspension_reason"] = string.Empty;
                        cleared++;
                    }
                }
            }
        }

        if (save.TryGetValue("competition_bans", out Variant bansVar) &&
            bansVar.VariantType == Variant.Type.Dictionary)
        {
            GDict bans = bansVar.AsGodotDictionary<string, Variant>();
            foreach (string key in keys)
            {
                if (bans.ContainsKey(key))
                {
                    bans.Remove(key);
                    cleared++;
                }
            }
        }

        return cleared;
    }

    public static bool ClearSquadDiscipline()
    {
        if (!GuardActiveSave(out SysDict save, out _, out GDict team))
        {
            return false;
        }

        try
        {
            int cleared = ClearSquadDisciplineSilent(save, team);
            ModContext.NotifySuccess(cleared > 0
                ? $"Cartões e suspensões limpos ({cleared} registro(s))."
                : "Nenhum cartão ou suspensão ativa no elenco.");
            return true;
        }
        catch (Exception ex)
        {
            return Fail("Erro ao limpar cartões/suspensões", ex);
        }
    }

    public static bool BoostSquadAttributes(int delta, bool setToMax = false)
    {
        if (!GuardActiveSave(out _, out _, out GDict team))
        {
            return false;
        }

        try
        {
            int count = 0;
            foreach (GDict player in PlayerService.GetRoster(team))
            {
                string pos = player.TryGetValue("posicao", out Variant posVar) ? posVar.AsString() : string.Empty;
                string[] attrs = pos == "G" ? GoalkeeperKeys : OutfieldKeys;

                foreach (string key in attrs)
                {
                    int current = player.TryGetValue(key, out Variant val) ? val.AsInt32() : 50;
                    player[key] = setToMax ? 99 : Math.Clamp(current + delta, 1, 99);
                }

                int over = player.TryGetValue("OVER", out Variant overVar) ? overVar.AsInt32() : 50;
                int newOver = setToMax ? 99 : Math.Clamp(over + delta, 1, 99);
                player["OVER"] = newOver;
                player["effective_ovr"] = newOver;

                if (setToMax)
                {
                    player["fase"] = 99;
                }
                count++;
            }

            ModContext.NotifySuccess(setToMax
                ? $"Todo o elenco ({count} atletas) definido para OVER 99!"
                : $"Atributos do elenco ({count} atletas) ajustados em {(delta >= 0 ? "+" : "")}{delta}.");
            return true;
        }
        catch (Exception ex)
        {
            return Fail("Erro ao ajustar atributos do elenco", ex);
        }
    }

    public static List<PlayerSearchEntry> SearchPlayers(
        string query,
        string? positionFilter = null,
        int minOver = 0,
        int maxResults = 30)
    {
        var results = new List<PlayerSearchEntry>();
        if (!ModContext.CanUseMod())
        {
            return results;
        }

        SysDict? save = ModContext.GetSaveData();
        if (save == null || !save.TryGetValue("teams", out Variant teamsVar) ||
            teamsVar.VariantType != Variant.Type.Array)
        {
            return results;
        }

        string humanTeamId = ModContext.GetHumanTeamId(save);
        string needle = (query ?? string.Empty).Trim();
        string posFilter = (positionFilter ?? string.Empty).Trim().ToUpperInvariant();
        if (posFilter == "ALL")
        {
            posFilter = string.Empty;
        }

        foreach (Variant item in teamsVar.AsGodotArray())
        {
            if (item.VariantType != Variant.Type.Dictionary)
            {
                continue;
            }
            GDict team = item.AsGodotDictionary<string, Variant>();
            string teamId = team.TryGetValue("id", out Variant idVar) ? idVar.AsString() : string.Empty;
            if (string.IsNullOrEmpty(teamId) || teamId == humanTeamId)
            {
                continue;
            }

            string teamName = TeamService.GetName(team, teamId);
            bool teamMatches = needle.Length > 0 && teamName.Contains(needle, StringComparison.OrdinalIgnoreCase);

            foreach (GDict player in PlayerService.GetRoster(team))
            {
                string playerName = player.TryGetValue("nome", out Variant nameVar) ? nameVar.AsString() : string.Empty;
                if (needle.Length > 0 && !teamMatches &&
                    !playerName.Contains(needle, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                string pos = player.TryGetValue("posicao", out Variant pVar) ? pVar.AsString() : "?";
                if (!string.IsNullOrEmpty(posFilter) &&
                    !string.Equals(PlayerData.NormalizePosition(pos), posFilter, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                int over = player.TryGetValue("OVER", out Variant oVar) ? oVar.AsInt32() : 0;
                if (minOver > 0 && over < minOver)
                {
                    continue;
                }

                string playerKey = PlayerService.GetPlayerKey(player);
                if (string.IsNullOrEmpty(playerKey))
                {
                    continue;
                }

                int talent = player.TryGetValue("TAL", out Variant tVar) ? tVar.AsInt32() : 0;
                int age = player.TryGetValue("idade", out Variant aVar) ? aVar.AsInt32() : 0;
                long marketValue = 0L;
                try
                {
                    marketValue = TransferService.CalcPlayerValue(player);
                }
                catch
                {
                }

                results.Add(new PlayerSearchEntry(teamId, teamName, playerKey, playerName, pos, over, talent, age, marketValue));
            }
        }

        results.Sort((a, b) =>
        {
            int cmp = b.Over.CompareTo(a.Over);
            if (cmp != 0)
            {
                return cmp;
            }
            cmp = a.Age.CompareTo(b.Age);
            return cmp != 0 ? cmp : string.Compare(a.PlayerName, b.PlayerName, StringComparison.OrdinalIgnoreCase);
        });

        if (maxResults > 0 && results.Count > maxResults)
        {
            return results.GetRange(0, maxResults);
        }

        return results;
    }

    public static bool SignPlayerFree(string fromTeamId, string playerKey)
    {
        if (!GuardActiveSave(out SysDict save, out string humanTeamId, out GDict humanTeam))
        {
            return false;
        }

        try
        {
            if (!TeamService.TryGetTeam(save, fromTeamId, out GDict fromTeam))
            {
                ModContext.NotifyWarning("Time de origem não encontrado.");
                return false;
            }

            if (!SquadCapacityService.CanAdd(humanTeam, playerKey))
            {
                ModContext.NotifyWarning(SquadCapacityService.FullMessage);
                return false;
            }

            if (!PlayerService.MovePlayer(fromTeam, humanTeam, playerKey, out GDict movedPlayer))
            {
                ModContext.NotifyWarning("Não foi possível transferir o jogador.");
                return false;
            }

            PlayerShirtNumberService.ReleaseOnDeparture(save, movedPlayer, fromTeam);
            PlayerShirtNumberService.AssignOnArrival(humanTeam, movedPlayer);
            PlayerIdolFanService.OnTransfer(save, movedPlayer, fromTeam, humanTeam);
            while (SentOfferService.Find(save, humanTeamId, playerKey) is GDict openOffer)
            {
                openOffer["status"] = SentOfferService.Closed;
            }

            movedPlayer["team_id"] = humanTeamId;
            SaveManager.Instance?.InvalidateTeamIndex();
            TeamService.InvalidateIndex(save);

            string playerName = movedPlayer.TryGetValue("nome", out Variant n) ? n.AsString() : playerKey;
            ModContext.NotifySuccess($"{playerName} contratado gratuitamente!");
            return true;
        }
        catch (Exception ex)
        {
            return Fail("Erro ao contratar jogador", ex);
        }
    }

    // ==================== CARREIRA ====================

    public static bool MaxBoardConfidence()
    {
        if (!GuardActiveSave(out _, out _, out GDict team))
        {
            return false;
        }

        try
        {
            team["coach_confidence"] = 100.0;
            team["low_confidence_streak"] = 0;
            team["board_support_state"] = "backing";
            team["fan_support_state"] = "backing";
            ModContext.NotifySuccess("Confiança da diretoria (100%) e apoio (diretoria/torcida) no máximo!");
            return true;
        }
        catch (Exception ex)
        {
            return Fail("Erro ao atualizar confiança da diretoria", ex);
        }
    }

    public static bool AdjustTeamReputation(int delta, int? exact = null)
    {
        if (!GuardActiveSave(out _, out _, out GDict team))
        {
            return false;
        }

        try
        {
            int current = team.TryGetValue("reputacao", out Variant rVar) ? rVar.AsInt32() : 30;
            int updated = Math.Clamp(exact ?? (current + delta), 1, 100);
            team["reputacao"] = updated;
            ModContext.NotifySuccess($"Reputação do clube: {updated}/100");
            return true;
        }
        catch (Exception ex)
        {
            return Fail("Erro ao ajustar reputação do clube", ex);
        }
    }

    public static bool AdjustCoachReputation(double delta, double? exact = null)
    {
        if (!GuardActiveSave(out SysDict save, out _, out _))
        {
            return false;
        }

        try
        {
            GDict? coach = ModContext.GetHumanCoach(save);
            if (coach == null)
            {
                ModContext.NotifyWarning("Técnico humano não encontrado no save atual.");
                return false;
            }

            double current = coach.TryGetValue("reputacao", out Variant rVar) ? rVar.AsDouble() : 35.0;
            double updated = Math.Clamp(exact ?? (current + delta), 1.0, 100.0);
            coach["reputacao"] = updated;
            ModContext.NotifySuccess($"Reputação do técnico: {updated:0.#}/100");
            return true;
        }
        catch (Exception ex)
        {
            return Fail("Erro ao ajustar reputação do técnico", ex);
        }
    }

    // ==================== PARTIDA AO VIVO ====================

    public static bool RestoreLiveEnergy()
    {
        if (!GuardActiveMatch(out _, out MatchEngine.LiveMatch match))
        {
            return false;
        }

        try
        {
            int count = 0;
            foreach (MatchEngine.MatchPlayer p in GetHumanMatchPlayers(match))
            {
                p.Energy = 100;
                p.EnergyExact = 100f;
                count++;
            }
            ModContext.NotifySuccess($"Energia em campo restaurada para {count} jogadores.");
            return true;
        }
        catch (Exception ex)
        {
            return Fail("Erro ao restaurar energia na partida", ex);
        }
    }

    public static bool BuffLiveTeam(int delta, bool setToMax = false)
    {
        if (!GuardActiveMatch(out _, out MatchEngine.LiveMatch match))
        {
            return false;
        }

        try
        {
            int count = 0;
            foreach (MatchEngine.MatchPlayer p in GetHumanMatchPlayers(match))
            {
                p.TEC = setToMax ? 99 : Math.Clamp(p.TEC + delta, 1, 99);
                p.ATA = setToMax ? 99 : Math.Clamp(p.ATA + delta, 1, 99);
                p.DEF = setToMax ? 99 : Math.Clamp(p.DEF + delta, 1, 99);
                p.FIS = setToMax ? 99 : Math.Clamp(p.FIS + delta, 1, 99);
                p.MEN = setToMax ? 99 : Math.Clamp(p.MEN + delta, 1, 99);
                p.REF = setToMax ? 99 : Math.Clamp(p.REF + delta, 1, 99);
                p.POS = setToMax ? 99 : Math.Clamp(p.POS + delta, 1, 99);
                p.AER = setToMax ? 99 : Math.Clamp(p.AER + delta, 1, 99);
                p.SAI = setToMax ? 99 : Math.Clamp(p.SAI + delta, 1, 99);
                p.OVER = setToMax ? 99 : Math.Clamp(p.OVER + delta, 1, 99);
                p.EffectiveOVR = setToMax ? 99 : Math.Clamp(p.EffectiveOVR + delta, 1, 99);
                p.Fase = setToMax ? 99 : Math.Clamp(p.Fase + delta, 1, 99);
                count++;
            }

            ModContext.NotifySuccess(setToMax
                ? $"Time em campo ({count} atletas) definido para 99!"
                : $"Time em campo ({count} atletas) buffado em {(delta >= 0 ? "+" : "")}{delta}.");
            return true;
        }
        catch (Exception ex)
        {
            return Fail("Erro ao buffar jogadores na partida", ex);
        }
    }

    public static bool ClearLiveCardsAndInjuries()
    {
        if (!GuardActiveMatch(out _, out MatchEngine.LiveMatch match))
        {
            return false;
        }

        try
        {
            foreach (MatchEngine.MatchPlayer p in GetHumanMatchPlayers(match))
            {
                p.HasYellowCard = false;
                p.YellowCards = 0;
                p.SentOff = false;
                p.Injured = false;
                p.InjurySevere = false;
                p.InjuryDays = 0;
                p.InjuryName = string.Empty;
                p.InjuryTip = string.Empty;
            }
            ModContext.NotifySuccess("Cartões e lesões em campo removidos!");
            return true;
        }
        catch (Exception ex)
        {
            return Fail("Erro ao limpar cartões/lesões em campo", ex);
        }
    }

    public static bool AdjustLiveScore(bool home, int delta)
    {
        if (!GuardActiveMatch(out MatchSimulationController controller, out MatchEngine.LiveMatch match))
        {
            return false;
        }

        if (IsHighlightActive(controller, match))
        {
            ModContext.NotifyWarning("Aguarde o lance 2D terminar antes de alterar o placar.");
            return false;
        }

        try
        {
            if (delta < 0)
            {
                for (int i = 0; i < -delta; i++)
                {
                    RemoveLastGoal(match, home);
                }
            }
            else if (home)
            {
                match.HomeScore += delta;
            }
            else
            {
                match.AwayScore += delta;
            }
            NotifyScore(match);
            return true;
        }
        catch (Exception ex)
        {
            return Fail("Erro ao ajustar placar", ex);
        }
    }

    // ==================== GOL COM AUTOR (TIME HUMANO) ====================

    /// <summary>O que um gol do mod aplicou, para o "-1 Gol" reverter exatamente.</summary>
    private sealed class ModGoalRecord
    {
        public float Xg;
        public bool ClearChance;
        public float KeeperPenalty;
        public float KeeperXg;
        public string? KeeperId;
        public float MomentumDelta;
        public int MomentumIndex = -1;
        /// <summary>Primeiro índice de snapshot do Flow que já inclui este gol.</summary>
        public int FlowIncludeIndex;
    }

    private static readonly ConditionalWeakTable<MatchEngine.MatchEvent, ModGoalRecord> ModGoals = new();

    private static readonly MethodInfo? AssignCarrierMethod = AccessTools.Method(typeof(MatchEngine), "AssignCarrier");

    // xG fixo do chute do gol criado pelo mod (>= 0.18 conta como "chance clara" no Flow).
    private const float ModGoalXg = 0.30f;
    private const float ClearChanceXg = 0.18f;

    // Penalidade mínima do motor; usada ao reverter gols reais (xG desconhecido).
    private const float EngineGoalKeeperPenaltyMin = 0.25f;

    // Gol no motor: num3 += 8 → num11 += 40 → MomentumRaw += 0.3 * 40.
    private const float GoalMomentumBump = 12f;

    // Mesma fórmula do MatchEngine.ProcessShotOutcome.
    private static float GoalKeeperPenalty(float xg) => 0.25f + Math.Clamp(0.22f - xg, 0f, 0.22f) * 2f;

    public static bool IsHumanSide(MatchEngine.LiveMatch match, bool home)
    {
        if (home)
        {
            return match.HomeIsHuman || (!match.AwayIsHuman && match.HomeTeamId == match.PlayerTeamId);
        }
        return match.AwayIsHuman || (!match.HomeIsHuman && match.AwayTeamId == match.PlayerTeamId);
    }

    private static bool IsHighlightActive(MatchSimulationController controller, MatchEngine.LiveMatch match)
    {
        return ReferenceEquals(controller.HeldMatch, match) || controller.IsPausedFor(MatchPauseKind.Highlight);
    }

    private static bool IsMatchPausedExcludingHighlight(MatchSimulationController controller)
    {
        foreach (MatchPauseReason reason in controller.PauseReasons)
        {
            if (reason.Kind != MatchPauseKind.Highlight)
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>
    /// Valida se é possível criar gol com autor agora (partida local, pausada fora de highlight 2D, não finalizada).
    /// Notifica o motivo quando não for possível.
    /// </summary>
    public static bool CanAddAttributedGoal(bool home, bool notify = true)
    {
        if (!GuardActiveMatch(out MatchSimulationController controller, out MatchEngine.LiveMatch match, notify))
        {
            return false;
        }

        string? reason = null;
        if (match.Finished)
        {
            reason = "A partida já terminou.";
        }
        else if (IsHighlightActive(controller, match))
        {
            reason = "Aguarde o lance 2D terminar e pause a partida.";
        }
        else if (!IsMatchPausedExcludingHighlight(controller))
        {
            reason = "Pause a partida para marcar um gol com autor.";
        }
        else if (!IsHumanSide(match, home))
        {
            reason = "Gol com autor disponível apenas para o time humano.";
        }

        if (reason != null)
        {
            if (notify)
            {
                ModContext.NotifyWarning(reason);
            }
            return false;
        }
        return true;
    }

    /// <summary>Jogadores do lado informado que estão ativos em campo (não expulsos/lesionados).</summary>
    public static List<MatchEngine.MatchPlayer> GetActiveSidePlayers(bool home)
    {
        var result = new List<MatchEngine.MatchPlayer>();
        MatchEngine.LiveMatch? match = ModContext.GetActivePlayerMatch();
        List<MatchEngine.MatchPlayer>? players = match == null ? null : (home ? match.HomePlayers : match.AwayPlayers);
        if (players == null)
        {
            return result;
        }
        foreach (MatchEngine.MatchPlayer p in players)
        {
            if (p != null && MatchPlayModel.Active(p))
            {
                result.Add(p);
            }
        }
        return result;
    }

    /// <summary>
    /// Cria um gol replicando MatchEngine.ProcessShotOutcome (caso Goal): placar, estatísticas do
    /// autor/assistente/goleiro, estatísticas do time e MatchEvent "goal" (artilharia/histórico).
    /// </summary>
    public static bool AddAttributedGoal(bool home, string scorerId, string? assistId)
    {
        if (!CanAddAttributedGoal(home))
        {
            return false;
        }

        MatchEngine.LiveMatch match = ModContext.GetActivePlayerMatch()!;

        try
        {
            List<MatchEngine.MatchPlayer> attackers = home ? match.HomePlayers : match.AwayPlayers;
            List<MatchEngine.MatchPlayer> defenders = home ? match.AwayPlayers : match.HomePlayers;

            MatchEngine.MatchPlayer? scorer = FindPlayer(attackers, scorerId);
            if (scorer == null || !MatchPlayModel.Active(scorer))
            {
                ModContext.NotifyWarning("Autor do gol inválido ou não está mais em campo.");
                return false;
            }

            MatchEngine.MatchPlayer? assister = string.IsNullOrEmpty(assistId) ? null : FindPlayer(attackers, assistId!);
            if (assister != null && (assister == scorer || !MatchPlayModel.Active(assister)))
            {
                assister = null;
            }

            MatchEngine.MatchPlayer? goalkeeper = null;
            foreach (MatchEngine.MatchPlayer p in defenders)
            {
                if (p != null && p.IsGoalkeeper && MatchPlayModel.Active(p))
                {
                    goalkeeper = p;
                    break;
                }
            }

            // Placar
            if (home)
            {
                match.HomeScore++;
            }
            else
            {
                match.AwayScore++;
            }

            var record = new ModGoalRecord
            {
                Xg = ModGoalXg,
                ClearChance = ModGoalXg >= ClearChanceXg,
                // O próximo BeginMinute(CurrentMinute) já vai capturar este gol.
                FlowIncludeIndex = match.CurrentMinute
            };

            // Estatísticas individuais
            scorer.ShotsTaken++;
            scorer.ShotsOnTarget++;
            scorer.ExpectedGoals += record.Xg;
            scorer.GoalsScored++;
            if (assister != null)
            {
                assister.AssistsGiven++;
            }
            if (goalkeeper != null)
            {
                record.KeeperId = goalkeeper.Id;
                record.KeeperXg = record.Xg;
                record.KeeperPenalty = GoalKeeperPenalty(record.Xg);
                goalkeeper.XgFaced += record.KeeperXg;
                goalkeeper.GoalsConceded++;
                goalkeeper.GoalConcessionPenalty += record.KeeperPenalty;
            }

            // Estatísticas do time
            MatchEngine.MatchStats? stats = home ? match.HomeStats : match.AwayStats;
            if (stats != null)
            {
                stats.Shots++;
                stats.ShotsOnGoal++;
                stats.XG += record.Xg;
            }

            // Flow (leitura recente de 10 min, análise do técnico da IA)
            ref MatchFlowHistory.TeamFlow flow = ref match.Flow.Side(home);
            flow.Shots++;
            flow.OnTarget++;
            flow.Xg += record.Xg;
            if (record.ClearChance)
            {
                flow.ClearChances++;
            }

            // Momentum: empurrão a favor de quem marcou, no último minuto exibido.
            float momentumBefore = match.MomentumRaw;
            match.MomentumRaw = Math.Clamp(match.MomentumRaw + (home ? GoalMomentumBump : -GoalMomentumBump), -100f, 100f);
            record.MomentumDelta = match.MomentumRaw - momentumBefore;
            int momentumIndex = match.CurrentMinute - 1;
            if (momentumIndex >= 0 && momentumIndex < match.MomentumHistory.Length)
            {
                record.MomentumIndex = momentumIndex;
                match.MomentumHistory[momentumIndex] = (int)Math.Round(match.MomentumRaw);
            }

            // Evento (consumido por artilharia, prêmios, histórico, lista de autores e gráfico)
            // ClockMinute = mesmo minuto que o motor grava nos eventos do último minuto simulado.
            PlayOrigin playOrigin = ShotFinishPicker.Origin(PlayOrigin.None, string.Empty);
            int shotNumber = (match.HomeStats?.Shots ?? 0) + (match.AwayStats?.Shots ?? 0);
            PlayFinish playFinish = ShotFinishPicker.Pick(playOrigin, scorer, record.Xg, match.ClockMinute, shotNumber);
            bool isGolazo = ShotFinishPicker.IsGolazo(true, record.Xg, playFinish);
            var goalEvent = new MatchEngine.MatchEvent
            {
                Minute = match.ClockMinute,
                Half = match.CurrentHalf,
                Type = "goal",
                TeamId = home ? match.HomeTeamId : match.AwayTeamId,
                PlayerName = scorer.Name,
                PlayerId = scorer.Id,
                // O motor usa null quando não há assistência.
                AssistPlayerName = assister?.Name!,
                AssistPlayerId = assister?.Id!,
                Detail = string.Empty,
                IsHome = home,
                Origin = playOrigin,
                Finish = playFinish,
                Golazo = isGolazo
            };
            match.Events.Add(goalEvent);
            ModGoals.AddOrUpdate(goalEvent, record);

            ResetBallAfterGoal(match, home);

            MatchDayBridge.AddGoalIcon(match, goalEvent);
            if (record.MomentumIndex >= 0)
            {
                MatchDayBridge.RefreshMomentumPoint(match, record.MomentumIndex);
            }

            string assistText = assister != null ? $" (assist. {assister.Name})" : string.Empty;
            ModContext.NotifySuccess(
                $"GOL de {scorer.Name}{assistText}! {match.HomeTeamName} {match.HomeScore} x {match.AwayScore} {match.AwayTeamName}");
            return true;
        }
        catch (Exception ex)
        {
            return Fail("Erro ao criar gol com autor", ex);
        }
    }

    /// <summary>
    /// Remove um gol do lado informado. Se houver gols sem evento (placar ajustado sem autor),
    /// remove apenas do placar; senão reverte o último evento "goal" e as estatísticas associadas.
    /// </summary>
    private static void RemoveLastGoal(MatchEngine.LiveMatch match, bool home)
    {
        int score = home ? match.HomeScore : match.AwayScore;
        if (score <= 0)
        {
            return;
        }

        int lastIndex = -1;
        int goalEvents = 0;
        for (int i = 0; i < match.Events.Count; i++)
        {
            MatchEngine.MatchEvent e = match.Events[i];
            if (e != null && e.Type == "goal" && e.IsHome == home)
            {
                goalEvents++;
                lastIndex = i;
            }
        }

        if (score > goalEvents || lastIndex < 0)
        {
            SetScore(match, home, score - 1);
            return;
        }

        MatchEngine.MatchEvent goal = match.Events[lastIndex];
        match.Events.RemoveAt(lastIndex);
        SetScore(match, home, score - 1);

        List<MatchEngine.MatchPlayer> attackers = home ? match.HomePlayers : match.AwayPlayers;
        List<MatchEngine.MatchPlayer> defenders = home ? match.AwayPlayers : match.HomePlayers;

        MatchEngine.MatchPlayer? scorer = string.IsNullOrEmpty(goal.PlayerId) ? null : FindPlayer(attackers, goal.PlayerId);
        if (scorer != null)
        {
            scorer.GoalsScored = Math.Max(0, scorer.GoalsScored - 1);
            scorer.ShotsOnTarget = Math.Max(0, scorer.ShotsOnTarget - 1);
            scorer.ShotsTaken = Math.Max(0, scorer.ShotsTaken - 1);
        }

        MatchEngine.MatchPlayer? assister = string.IsNullOrEmpty(goal.AssistPlayerId) ? null : FindPlayer(attackers, goal.AssistPlayerId);
        if (assister != null)
        {
            assister.AssistsGiven = Math.Max(0, assister.AssistsGiven - 1);
        }

        // Gol do mod: valores exatos. Gol real do motor: xG desconhecido (só contadores).
        ModGoals.TryGetValue(goal, out ModGoalRecord? record);
        float xg = record?.Xg ?? 0f;

        if (scorer != null && xg > 0f)
        {
            scorer.ExpectedGoals = Math.Max(0f, scorer.ExpectedGoals - xg);
        }

        MatchEngine.MatchStats? stats = home ? match.HomeStats : match.AwayStats;
        if (stats != null)
        {
            stats.Shots = Math.Max(0, stats.Shots - 1);
            stats.ShotsOnGoal = Math.Max(0, stats.ShotsOnGoal - 1);
            stats.XG = Math.Max(0f, stats.XG - xg);
        }

        // Goleiro: o do registro (gol do mod) ou o primeiro com gol sofrido (gol real).
        MatchEngine.MatchPlayer? keeper = record?.KeeperId != null ? FindPlayer(defenders, record.KeeperId) : null;
        if (keeper == null && record == null)
        {
            foreach (MatchEngine.MatchPlayer p in defenders)
            {
                if (p != null && p.IsGoalkeeper && p.GoalsConceded > 0)
                {
                    keeper = p;
                    break;
                }
            }
        }
        if (keeper != null)
        {
            float penalty = record?.KeeperPenalty ?? EngineGoalKeeperPenaltyMin;
            keeper.GoalsConceded = Math.Max(0, keeper.GoalsConceded - 1);
            keeper.GoalConcessionPenalty = Math.Max(0f, keeper.GoalConcessionPenalty - penalty);
            keeper.XgFaced = Math.Max(0f, keeper.XgFaced - (record?.KeeperXg ?? 0f));
        }

        // Flow: só reverte se o snapshot de início da janela recente ainda não incluía o gol;
        // caso contrário a leitura recente (Home - início da janela) ficaria negativa.
        int flowIncludeIndex = record?.FlowIncludeIndex
                               ?? (match.ExtraTimePlayed ? int.MinValue : goal.Minute); // motor: simulado em Minute-1
        int windowStart = Math.Max(0, match.Flow.Minute + 1 - MatchFlowHistory.WindowMinutes);
        if (windowStart < flowIncludeIndex)
        {
            ref MatchFlowHistory.TeamFlow flow = ref match.Flow.Side(home);
            flow.Shots = Math.Max(0, flow.Shots - 1);
            flow.OnTarget = Math.Max(0, flow.OnTarget - 1);
            flow.Xg = Math.Max(0f, flow.Xg - xg);
            if (record?.ClearChance == true)
            {
                flow.ClearChances = Math.Max(0, flow.ClearChances - 1);
            }
        }

        // Momentum: só desfaz se a partida não avançou desde o gol (histórico é linha do tempo).
        if (record != null && record.MomentumIndex >= 0 && record.MomentumIndex == match.CurrentMinute - 1)
        {
            match.MomentumRaw = Math.Clamp(match.MomentumRaw - record.MomentumDelta, -100f, 100f);
            match.MomentumHistory[record.MomentumIndex] = (int)Math.Round(match.MomentumRaw);
            MatchDayBridge.RefreshMomentumPoint(match, record.MomentumIndex);
        }

        MatchDayBridge.RebuildEventIcons(match);
    }

    private static void ResetBallAfterGoal(MatchEngine.LiveMatch match, bool scorerIsHome)
    {
        MatchEngine.BallState? ball = match.Ball;
        if (ball == null)
        {
            return;
        }
        ball.IsHomePossession = !scorerIsHome;
        ball.Zone = MatchEngine.FieldZone.Midfield;
        ball.Penetration = 0f;
        ball.TransitionSeconds = 0f;
        try
        {
            AssignCarrierMethod?.Invoke(null, new object[] { match });
        }
        catch (Exception ex)
        {
            ModLogger.Warn($"AssignCarrier falhou após gol do mod: {ex.Message}");
            ball.LastPasser = null!;
        }
    }

    private static MatchEngine.MatchPlayer? FindPlayer(List<MatchEngine.MatchPlayer>? players, string id)
    {
        if (players == null)
        {
            return null;
        }
        foreach (MatchEngine.MatchPlayer p in players)
        {
            if (p != null && p.Id == id)
            {
                return p;
            }
        }
        return null;
    }

    private static void SetScore(MatchEngine.LiveMatch match, bool home, int value)
    {
        if (home)
        {
            match.HomeScore = Math.Max(0, value);
        }
        else
        {
            match.AwayScore = Math.Max(0, value);
        }
    }

    private static void NotifyScore(MatchEngine.LiveMatch match)
    {
        ModContext.NotifySuccess($"Placar: {match.HomeTeamName} {match.HomeScore} x {match.AwayScore} {match.AwayTeamName}");
    }

    public static bool SetMatchSpeed(float speed)
    {
        if (!ModContext.CanUseMod())
        {
            ModContext.NotifyDanger("Mod Menu bloqueado em modo Online/Remoto.");
            return false;
        }

        float clamped = Math.Clamp(speed, 0.5f, 20f);
        ModConfig.Current.MatchSpeedMultiplier = clamped;
        ModConfig.Save();

        MatchSimulationController? controller = ModContext.GetActiveMatchController();
        if (controller != null && !controller.IsRemote)
        {
            controller.Speed = clamped;
        }

        ModContext.NotifySuccess($"Velocidade da partida: {clamped:0.#}x");
        return true;
    }

    public static bool FinishCurrentRound()
    {
        if (!GuardActiveMatch(out MatchSimulationController controller, out _))
        {
            return false;
        }

        try
        {
            controller.FinishRound(includePlayerMatch: true);
            ModContext.NotifySuccess("Rodada finalizada instantaneamente!");
            return true;
        }
        catch (Exception ex)
        {
            return Fail("Erro ao finalizar rodada", ex);
        }
    }

    public static IEnumerable<MatchEngine.MatchPlayer> GetHumanMatchPlayers(MatchEngine.LiveMatch match)
    {
        if (match.HomeIsHuman || (!match.AwayIsHuman && match.HomeTeamId == match.PlayerTeamId))
        {
            foreach (MatchEngine.MatchPlayer p in match.HomePlayers)
            {
                yield return p;
            }
        }
        if (match.AwayIsHuman || (!match.HomeIsHuman && match.AwayTeamId == match.PlayerTeamId))
        {
            foreach (MatchEngine.MatchPlayer p in match.AwayPlayers)
            {
                yield return p;
            }
        }
    }

    // ==================== GUARDS ====================

    private static bool GuardActiveSave(out SysDict save, out string teamId, out GDict team)
    {
        save = null!;
        teamId = string.Empty;
        team = null!;

        if (!ModContext.CanUseMod())
        {
            ModContext.NotifyDanger("Mod Menu bloqueado em sessões Online/Multiplayer.");
            return false;
        }

        if (!ModContext.TryGetHumanTeam(out save, out teamId, out team))
        {
            ModContext.NotifyWarning("Nenhum clube humano ativo. Carregue ou inicie uma carreira primeiro.");
            return false;
        }

        return true;
    }

    private static bool GuardActiveMatch(out MatchSimulationController controller, out MatchEngine.LiveMatch match, bool notify = true)
    {
        controller = null!;
        match = null!;

        if (!ModContext.CanUseMod())
        {
            if (notify)
            {
                ModContext.NotifyDanger("Mod Menu bloqueado em sessões Online/Multiplayer.");
            }
            return false;
        }

        MatchSimulationController? active = ModContext.GetActiveMatchController();
        if (active == null || active.IsRemote)
        {
            if (notify)
            {
                ModContext.NotifyWarning("Nenhuma partida local ao vivo detectada.");
            }
            return false;
        }

        MatchEngine.LiveMatch? playerMatch = active.PlayerMatch;
        if (playerMatch == null)
        {
            if (notify)
            {
                ModContext.NotifyWarning("Nenhuma partida do jogador humano em andamento.");
            }
            return false;
        }

        controller = active;
        match = playerMatch;
        return true;
    }

    private static bool Fail(string context, Exception ex)
    {
        ModLogger.Error(context, ex);
        ModContext.NotifyDanger($"{context}: {ex.Message}");
        return false;
    }
}
