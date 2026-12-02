using System;
using System.IO;
using System.Text.Json;

namespace GoFootModMenu;

internal sealed class ModConfig
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    private static string _configDir = AppContext.BaseDirectory;
    private static string? _legacyModDir;

    private static string ConfigPath => Path.Combine(_configDir, "mod_config.json");

    public static ModConfig Current { get; private set; } = new();

    // Finanças e Patrocínio
    public bool InfiniteMoney { get; set; }
    public bool SponsorAlwaysAccept { get; set; }

    // Elenco e Disciplina
    public bool NoMatchFatigue { get; set; }
    public bool NoInjuries { get; set; }
    public bool NoDiscipline { get; set; }

    // Mercado e Contratos
    public bool WindowAlwaysOpen { get; set; }
    public bool PlayersNeverRefuse { get; set; }
    public bool DiscountAskingPrice { get; set; }
    public bool AlwaysAcceptContracts { get; set; }
    public bool UnlimitedLoans { get; set; }

    // Carreira
    public bool DismissalImmunity { get; set; }
    public bool RevealHiddenTalents { get; set; }

    // Partida
    public float MatchSpeedMultiplier { get; set; } = 1.0f;

    public int CountFinanceToggles() => (InfiniteMoney ? 1 : 0) + (SponsorAlwaysAccept ? 1 : 0);

    public int CountSquadToggles() => (NoMatchFatigue ? 1 : 0) + (NoInjuries ? 1 : 0) + (NoDiscipline ? 1 : 0);

    public int CountMarketToggles() =>
        (WindowAlwaysOpen ? 1 : 0) +
        (PlayersNeverRefuse ? 1 : 0) +
        (DiscountAskingPrice ? 1 : 0) +
        (AlwaysAcceptContracts ? 1 : 0) +
        (UnlimitedLoans ? 1 : 0);

    public int CountCareerToggles() => (DismissalImmunity ? 1 : 0) + (RevealHiddenTalents ? 1 : 0);

    public int CountAllActiveToggles() =>
        CountFinanceToggles() + CountSquadToggles() + CountMarketToggles() + CountCareerToggles();

    public static void Configure(string configDirectory, string? legacyModDirectory = null)
    {
        if (!string.IsNullOrWhiteSpace(configDirectory))
        {
            _configDir = configDirectory;
        }
        _legacyModDir = legacyModDirectory;
    }

    public static void Load()
    {
        try
        {
            Directory.CreateDirectory(_configDir);

            // Migração automática caso exista mod_config.json legado na pasta do mod.
            if (!File.Exists(ConfigPath) && !string.IsNullOrWhiteSpace(_legacyModDir))
            {
                string legacyPath = Path.Combine(_legacyModDir, "mod_config.json");
                if (File.Exists(legacyPath))
                {
                    File.Copy(legacyPath, ConfigPath, overwrite: false);
                    ModLogger.Info($"Configuração migrada de {legacyPath} para {ConfigPath}");
                }
            }

            if (File.Exists(ConfigPath))
            {
                string json = File.ReadAllText(ConfigPath);
                ModConfig? loaded = JsonSerializer.Deserialize<ModConfig>(json, JsonOptions);
                if (loaded != null)
                {
                    loaded.MatchSpeedMultiplier = Math.Clamp(loaded.MatchSpeedMultiplier, 0.5f, 20f);
                    Current = loaded;
                    ModLogger.Info($"Configuração carregada de {ConfigPath}");
                    return;
                }
            }
        }
        catch (Exception ex)
        {
            ModLogger.Error("Falha ao carregar mod_config.json; usando padrões", ex);
        }

        Current = new ModConfig();
        Save();
    }

    public static void Save()
    {
        try
        {
            Directory.CreateDirectory(_configDir);
            string json = JsonSerializer.Serialize(Current, JsonOptions);
            File.WriteAllText(ConfigPath, json);
        }
        catch (Exception ex)
        {
            ModLogger.Error("Falha ao salvar mod_config.json", ex);
        }
    }

    public static void DisableAllToggles()
    {
        ModConfig c = Current;
        c.InfiniteMoney = false;
        c.SponsorAlwaysAccept = false;
        c.NoMatchFatigue = false;
        c.NoInjuries = false;
        c.NoDiscipline = false;
        c.WindowAlwaysOpen = false;
        c.PlayersNeverRefuse = false;
        c.DiscountAskingPrice = false;
        c.AlwaysAcceptContracts = false;
        c.UnlimitedLoans = false;
        c.DismissalImmunity = false;
        c.RevealHiddenTalents = false;
        Save();
    }

    public static void ResetDefaults()
    {
        Current = new ModConfig();
        Save();
    }
}
