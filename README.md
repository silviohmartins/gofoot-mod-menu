# GoFoot — Especificação Técnica do Mod Menu In-Game

> **Escopo:** Trainer / Mod Menu em tempo real para **GoFoot Playtest (single-player)** carregado via **`GoFootLoader` (`IGoFootMod` + Harmony)** e UI nativa do **Godot 4**.
> **Versão analisada:** `Gofoot.exe v0.5.0.0` | **Engine:** Godot `4.7.0` | **Runtime:** `.NET 8.0.8` (`CoreCLR`)

---

## 1. Visão Geral do Alvo

- **Diretório do jogo:** `C:\Program Files (x86)\Steam\steamapps\common\Gofoot Playtest`
- **Diretório .NET:** `data_BrasfootRevival_windows_x86_64\`
- **Assembly principal:** `BrasfootRevival.dll` (`5,56 MB`, `3.197` entradas de tipo no `ilspycmd`)
- **Proteções:** Nenhuma (sem anti-cheat, sem ofuscação, `StrongName: False`)
- **Modelo de dados em memória:** Quase todo o estado do save vive em `System.Collections.Generic.Dictionary<string, Godot.Variant>` (save) e `Godot.Collections.Dictionary<string, Godot.Variant>` (times/jogadores), acessíveis em tempo real por `GameManager.Instance.CurrentSaveData` e `SaveManager.Instance.SaveData`.
- **Integração atual (v1.0.1):** Carregado pelo `GoFootLoader` via `IGoFootMod` (`ModMenuMod.cs`), manifesto `mod.json` (`testedGameVersion: "0.5.0"`) e guarda automática em sessões `OnlineService` / `MultiplayerSaves` / `MatchSimulationController.IsRemote` (`allowOnline: false`).

---

## 2. Arquitetura: `DOTNET_STARTUP_HOOKS` + Harmony

### 2.1 Fluxo de Inicialização

```mermaid
flowchart TD
    A["Steam / Launcher (.bat)"] -->|"DOTNET_STARTUP_HOOKS=...\GoFootModMenu.dll"| B["Gofoot.exe (Godot 4.7 + CoreCLR 8.0.8)"]
    B --> C["StartupHook.Initialize() (namespace global)"]
    C --> D["Registra AssemblyLoadContext.Default.Resolving (0Harmony.dll)"]
    C --> E["Escuta AppDomain.CurrentDomain.AssemblyLoad"]
    E -->|"Quando BrasfootRevival.dll carrega"| F["Harmony.PatchAll()"]
    F --> G["Postfix em GameManager._Ready()"]
    G --> H["Injeta ModMenuLayer (Godot.CanvasLayer) no SceneTree"]
    H --> I["Hotkey F8 / Insert alterna painel in-game"]
```

### 2.2 Regras Críticas do `DOTNET_STARTUP_HOOKS`

1. **Assinatura obrigatória:** A classe `StartupHook` deve estar no **namespace global** (sem `namespace`), ser `internal` ou `public`, e expor `public static void Initialize()`.
2. **Resolução de dependências:** Como o CoreCLR resolve assemblies a partir de `data_BrasfootRevival_windows_x86_64\`, o `StartupHook` deve registrar um handler em `AssemblyLoadContext.Default.Resolving` apontando para a pasta da própria DLL do mod (para carregar `0Harmony.dll` sem copiar nada para a pasta do jogo).
3. **Carregamento tardio de `BrasfootRevival.dll`:** No momento de `StartupHook.Initialize()`, `BrasfootRevival.dll` ainda não foi carregada pelo Godot. O hook deve assinar `AppDomain.CurrentDomain.AssemblyLoad` (e também checar `AppDomain.CurrentDomain.GetAssemblies()` caso já esteja carregada) e só disparar `Harmony.PatchAll()` quando `args.LoadedAssembly.GetName().Name == "BrasfootRevival"`.
4. **Thread segura no Godot:** Alterações na árvore de nós (`CanvasLayer`, `Control`, `ToastManager`) devem rodar na thread principal do Godot (ex.: via `Callable.From(...).CallDeferred()` ou diretamente no `_Process` / `_UnhandledInput` do nó injetado).

### 2.3 Configuração do `.csproj` (Referência)

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net8.0</TargetFramework>
    <ImplicitUsings>enable</ImplicitUsings>
    <Nullable>enable</Nullable>
    <CopyLocalLockFileAssemblies>true</CopyLocalLockFileAssemblies>
    <GameDataDir>C:\Program Files (x86)\Steam\steamapps\common\Gofoot Playtest\data_BrasfootRevival_windows_x86_64</GameDataDir>
  </PropertyGroup>

  <ItemGroup>
    <PackageReference Include="Lib.Harmony" Version="2.3.3" />
    <Reference Include="GodotSharp">
      <HintPath>$(GameDataDir)\GodotSharp.dll</HintPath>
      <Private>false</Private>
    </Reference>
    <Reference Include="BrasfootRevival">
      <HintPath>$(GameDataDir)\BrasfootRevival.dll</HintPath>
      <Private>false</Private>
    </Reference>
  </ItemGroup>
</Project>
```

### 2.4 Formas de Lançamento (sem alterar arquivos do jogo)

- **Via script `.bat`:**
  ```bat
  @echo off
  set "DOTNET_STARTUP_HOOKS=D:\dev\jogos\GoFoot\mod-menu\dist\GoFootModMenu.dll"
  start "" "C:\Program Files (x86)\Steam\steamapps\common\Gofoot Playtest\Gofoot.exe"
  ```
- **Via Steam (Opções de Inicialização):**
  ```bat
  cmd /c "set DOTNET_STARTUP_HOOKS=D:\dev\jogos\GoFoot\mod-menu\dist\GoFootModMenu.dll && %command%"
  ```

---

## 3. Mapeamento de Classes, Campos e Métodos (`BrasfootRevival.dll`)

### 3.1 Core, Sessão e UI

#### `GameManager : Godot.Node`
Ponto de entrada principal para capturar o `SceneTree` e o estado atual do jogo.

| Tipo | Assinatura | Notas |
|---|---|---|
| Property | `static GameManager Instance { get; set; }` | Singleton global |
| Property | `GameState CurrentState { get; set; }` | Enum nested `GameManager.GameState`: `MainMenu`, `NewGameSetup`, `LoadGame`, `InGame`, `Match`, `TeamEditor` |
| Property | `Dictionary<string, Variant> CurrentSaveData { get; set; }` | Save ativo em memória |
| Method | `public void _Ready()` | **Alvo principal de Harmony Postfix** para injetar o `CanvasLayer` do Mod Menu |
| Method | `public void ChangeState(GameState newState)` | Útil para detectar entrada/saída de partida ou menu |
| Method | `public void LoadScene(string scenePath)` | Troca de cena |

#### `SaveManager : Godot.Node`
Acesso de alto nível ao save, times, técnicos e rotinas de temporada.

| Tipo | Assinatura | Notas |
|---|---|---|
| Property | `static SaveManager Instance { get; }` | Singleton global |
| Property | `Dictionary<string, Variant> SaveData { get; set; }` | Referência ao save atual |
| Method | `public bool TryGetTeamData(string teamId, out Dictionary<string, Variant> team)` | Busca time por ID |
| Method | `public Dictionary<string, Variant> GetTeam(string teamId)` | Retorna dicionário do time |
| Method | `public void UpdateTeamData(string teamId, string key, Variant value)` | Atualiza campo do time |
| Method | `public Dictionary<string, Variant> GetCoach(string coachId)` | Busca técnico por ID |
| Method | `public Dictionary<string, Variant> GetCoachByTeamId(string teamId)` | Busca técnico pelo time |
| Method | `public void CheckConstructionCompletion(string currentDate)` | Finaliza obras do estádio |
| Method | `public void EvolvePlayersEndOfSeason()` | Evolução de fim de temporada |
| Method | `public Task<bool> SaveAutomaticStateAsync()` | Autosave |

#### `HumanCoachService` & `TeamService`
Identificação do clube/técnico controlado pelo jogador humano.

- `HumanCoachService`:
  - Constantes: `human_coach_ids`, `human_team_ids`
  - `static IReadOnlyList<string> GetCoachIds(Dictionary<string, Variant> saveData)`
  - `static HashSet<string> GetTeamIds(Dictionary<string, Variant> saveData)`
  - `static bool IsHumanCoach(Dictionary<string, Variant> saveData, string coachId)`
  - `static bool IsHumanTeam(Dictionary<string, Variant> saveData, string teamId)`
- `TeamService`:
  - `static bool TryGetTeam(Dictionary<string, Variant> saveData, string teamId, out Dictionary<string, Variant> team)`
  - `static string GetName(Dictionary<string, Variant> team, string fallback)`
  - `static Array<Dictionary<string, Variant>> GetRoster(Dictionary<string, Variant> team, string key)`

#### `ToastManager : Godot.CanvasLayer`
Feedback visual nativo no jogo (ideal para confirmar ações do Mod Menu).

- `static ToastManager Instance { get; }`
- `static void ShowSuccess(string message)` / `QueueSuccess(string message)`
- `static void ShowWarning(string message)` / `QueueWarning(string message)`
- `static void ShowDanger(string message)` / `QueueDanger(string message)`
- `static void ShowNeutral(string message)` / `QueueNeutral(string message)`
- `static void QueueIncome(string label, long amount)`

---

### 3.2 Finanças, Banco, Patrocínio e Estádio

#### `FinanceService`
- Constantes: `MoneyKey = "dinheiro"`, `LedgerKey = "finance_ledger"`, `AnnualFundingYearKey = "annual_reputation_funding_year"`
- Enum `FinanceCategory`: `None`, `Tickets`, `PlayerSales`, `Prizes`, `Sponsorship`, `TvRights`, `OtherIncome`, `InvestmentReturns`, `PlayerPurchases`, `StadiumCosts`, `Salaries`, `LoanInterest`, `TerminationFees`, `OtherExpenses`, `Loans`
- Métodos principais:
  - `static long GetBalance(string teamId)` / `GetBalance(Dictionary<string, Variant> team)`
  - `static bool HasEnough(string teamId, long amount)` *(hookável via Harmony para "Dinheiro Infinito / Sem Limite de Compra")*
  - `static bool Credit(string teamId, long amount, FinanceCategory category, Variant reason)` *(credita saldo + registra no ledger)*
  - `static bool Debit(string teamId, long amount, FinanceCategory category, Variant reason)` *(hookável para bloquear débitos do time humano)*
  - `static void AnnounceBalance(string teamId, long balance)` *(atualiza HUD imediatamente)*
  - `static string Format(long value)` / `FormatShort(long value)`

#### `ClubBankService`
- Constantes: `DebtKey = "emprestimo_valor"`, `StrategyKey = "investimento_estrategia"`, `MonthlyLoanInterestRate = 0.03`
- Métodos:
  - `static long GetDebt(Dictionary<string, Variant> team)` *(zerar dívida diretamente via `team["emprestimo_valor"] = 0`)*
  - `static long GetLoanLimit(Dictionary<string, Variant> team)`
  - `static IntentResult RepayLoan(Dictionary<string, Variant> team)`

#### `StadiumService` & `PitchService`
- `StadiumService`:
  - `static Dictionary<string, Variant> Embedded(IDictionary<string, Variant> team)`
  - `static void Replace(Dictionary<string, Variant> stadium, int slot, int level)` *(upgrade instantâneo gratuito de setor)*
  - `static bool Complete(Dictionary<string, Variant> stadium, string currentDate)` *(conclui obras em andamento nos setores)*
  - `static void NotifyChanged(string teamId)` *(notifica UI do estádio e do gramado)*
  - `static int AvailableCapacity(IDictionary<string, Variant> team)`
- `PitchService` *(v0.4.0)*:
  - Constantes: `Key = "gramado"`, `MaxLevel = 4`
  - `static bool HasWork(Dictionary<string, Variant> stadium)` / `static bool Complete(Dictionary<string, Variant> stadium, string date)` *(conclui obra de reforma do gramado e zera desgaste/chuva)*
  - `static PitchView Read(IDictionary<string, Variant> team, string date)` / `static int Level(IDictionary<string, Variant> team)` / `static string Name(int level)`

#### `SponsorService`
- `static bool TryRenewContract(Dictionary<string, Variant> saveData, string teamId, long proposedValue, out string message, out double chance)` *(hookável para 100% de aceitação na renovação)*
- `static long SuggestRenewalValue(Dictionary<string, Variant> saveData, string teamId)`

---

### 3.3 Jogadores (Elenco, Energia, Lesões, Disciplina, Contratos)

#### `PlayerService` & `SquadCapacityService` *(v0.5.0)*
- `PlayerService`:
  - `static Array<Dictionary<string, Variant>> GetRoster(Dictionary<string, Variant> team)`
  - `static string GetPlayerKey(Dictionary<string, Variant> player)`
  - `static bool TryFindInTeam(Dictionary<string, Variant> team, string playerKey, out Dictionary<string, Variant> player, out int index)`
  - `static bool MovePlayer(Dictionary<string, Variant> fromTeam, Dictionary<string, Variant> toTeam, string playerKey, out Dictionary<string, Variant> player)` *(transferência instantânea direta; valida `SquadCapacityService.CanAdd`)*
- `SquadCapacityService`:
  - `const int MaximumPlayers = 35`, `static string FullMessage`
  - `static bool CanAdd(Dictionary<string, Variant> team, string playerId = "")` *(verifica limite de 35 vagas incluindo reservas em `squad_reserved_slots`)*

#### `PlayerEnergyService`
- Constantes: `MaxEnergy = 100`, `MinEnergy = 0`, `RecoveryBlockedUntilKey = "energy_recovery_blocked_until"`
- Métodos:
  - `static int GetEnergy(Dictionary<string, Variant> player)`
  - `static int CalculateMatchDrain(int age, int fis)` / `(int age, int fis, string position)` *(hookável para drenagem = 0)*
  - `static void ApplyMatchEnergyToTeam(TeamIndex teams, string teamId, IReadOnlyList<PlayerParticipation> participations)` *(hookável para manter energia 100% no time humano)*
  - `static void ReleaseRecoveryBlockAfterMatch(Dictionary<string, Variant> player, string matchDate)`

#### `PlayerInjuryService`
- Campos/chaves relevantes *(v0.5.0)*: `lesionado`, `injury_days_remaining`, `injury_name`, `injury_tip`, `injury_medical`, `injury_severe`
- Métodos:
  - `static float CalculateInjuryChance(MatchPlayer player, bool contact)` *(hookável para retornar `0f` no time humano)*
  - `static MatchEvent TryCreateMatchInjury(MatchPlayer player, int minute, int half, string teamId, bool isHome, bool contact, Random random)` *(hookável para retornar `null` quando `HumanCoachService.IsHumanTeam`)*
  - `static bool IsInjured(Dictionary<string, Variant> player)`
  - `static List<Dictionary<string, Variant>> Sidelined(Dictionary<string, Variant> team)`
  - `static void AdvanceRecovery(Dictionary<string, Variant> saveData, int days)` *(ou zerar dias restantes + `injury_medical`/`injury_severe` para cura instantânea)*

#### `PlayerDisciplineService`
- Constantes: `DisciplineKey = "competition_discipline"`, `MatchSuspendedKey = "match_suspended"`, `BansKey = "competition_bans"`
- Métodos:
  - `static void Apply(Dictionary<string, Variant> saveData, IEnumerable<LiveMatch> matches, TeamIndex teams = null, MatchSquads squads = null)` *(v0.5.0 adicionou `MatchSquads squads = null`; hookável para limpar cartões/suspensões do time humano)*
  - `static int GetYellowCount(Dictionary<string, Variant> saveData, string competitionId, string playerId)`

#### `PlayerContractService` & `ContractNegotiationRules`
- `PlayerContractService`:
  - Constantes: `EndKey = "contract_end"`, `UnavailableKey = "contract_unavailable"`, `AutomaticKey = "auto_renew_contracts"`
  - `static bool Sign(Dictionary<string, Variant> save, Dictionary<string, Variant> team, Dictionary<string, Variant> player, long salary, int years, out string message, bool automatic)`
- `ContractNegotiationRules`:
  - `static ContractTerms Evaluate(long fairSalary, int phase, int age, int talent, int overall, double teamLevel, int years, long currentSalary, long offer = 0L, int recentTitles = 0)` *(v0.5.0 adicionou `recentTitles`; hookável para aceitar qualquer proposta salarial)*

---

### 3.4 Transferências, Empréstimos e Base

#### `TransferNegotiationService` & `TransferWindowRules`
- `TransferNegotiationService`:
  - `static string GetPlayerRefusal(...)` *(hookável para retornar `null`/vazio — jogador nunca recusa o clube)*
  - `static bool RefusesDestination(double reputationGap, double levelGap, PlayerTransferImportance importance)` *(hookável para retornar `false`)*
  - `static long CalculateAskingPrice(long marketValue, double importance, bool rival, int remainingMonths)` *(hookável para reduzir preço pedido)*
  - `static TransferNegotiationTerms SubmitOffer(Dictionary<string, Variant> save, TransferRequest request)`
- `TransferWindowRules`:
  - `static bool IsOpen(DateTime date)` *(hookável para retornar `true` — janela de transferências sempre aberta)*

#### `LoanService`, `CareerDifficulty` & `AcademyService`
- `LoanService`:
  - Limite dinâmico via `CareerDifficulty.LoanLimitFor(saveData, teamId)` (`DefaultLoanLimit = 10`, `UnlimitedLoans = 0`)
  - `static bool CanReceiveAnotherLoan(Dictionary<string, Variant> saveData, string teamId)` *(hookável para retornar `true`)*
  - `static bool CanOfferAnotherOutgoingLoan(Dictionary<string, Variant> saveData, string teamId)` *(v0.5.0: hookável para retornar `true`)*
  - `static LoanEvaluationResult Evaluate(LoanRequest request)`
- `CareerDifficulty` *(v0.5.0)*:
  - `static int LoanLimitFor(Dictionary<string, Variant> save, string teamId)`
  - `static bool TransferWindowsEnabled(Dictionary<string, Variant>? save)`
  - `static bool IsTalentHidden(Dictionary<string, Variant>? save, IDictionary<string, Variant> player)`
- `AcademyService`:
  - Constantes: `RootKey = "academia"`, `MaxLevel = 5`
  - `static int GetXp(Dictionary<string, Variant> team, AcademyArea area)`
  - `static int GetLevel(Dictionary<string, Variant> team, AcademyArea area)`

---

### 3.5 Carreira e Técnico

#### `CoachConfidenceService` & `CoachSupportService` *(v0.5.0)*
- `CoachConfidenceService`:
  - Campo estático interno: `internal static bool FreezeDismissals`
  - `static bool IsDismissalDisabled(Dictionary<string, Variant> save, string coachId)` *(hookável via Harmony Prefix retornando `true` para o técnico humano — **imunidade total a demissão**)*
  - `static bool ApplyBoardDelta(Dictionary<string, Variant> saveData, Dictionary<string, Variant> team, double delta, string sourceId, Variant reason)` *(aplicar delta positivo para confiança máxima)*
  - `static List<CoachDismissalDecision> Apply(Dictionary<string, Variant> saveData, IEnumerable<MatchEvaluationContext> contexts)`
- `CoachSupportService` *(v0.5.0)*:
  - Chaves no time: `"board_support_state"` e `"fan_support_state"` (`"backing"`, `"neutral"`, `"pressure"` — enum `CoachSupportState`)
  - `static CoachSupportState GetBoardState(Dictionary<string, Variant> team)` / `GetFanState(Dictionary<string, Variant> team)`

#### `CareerReputationService`
- `static double ApplyObjectiveReward(Dictionary<string, Variant> saveData, string coachId, int priority, bool success, double failure, string competitionName, string sourceId)`
- Métodos internos de delta de reputação do técnico e do clube (`ApplyCoachSeasonDelta`, `ApplyTeamSeasonDelta`).

---

### 3.6 Partida Ao Vivo (`MatchSimulationController` & `MatchEngine`)

#### `MatchSimulationController`
Ponto de captura da partida em andamento (via Harmony Postfix em `Prepare`, `ForMatch` ou `Start`, guardando uma `WeakReference<MatchSimulationController>`).

| Tipo | Assinatura | Uso no Mod Menu |
|---|---|---|
| Property | `LiveMatch PlayerMatch { get; }` | Instância da partida do jogador |
| Property | `string PlayerTeamId { get; }` | ID do time humano |
| Property | `MatchDayPhase Phase { get; set; }` | Fase atual da partida |
| Property | `int Minute { get; set; }` | Minuto atual |
| Property | `float Speed { get; set; }` | **Controle de velocidade da partida** (ex.: 1x–10x) |
| Property | `bool IsPaused { get; }` / `bool IsRemote { get; set; }` | Checar pausa e **bloquear mod se `IsRemote == true`** *(v0.4.0: `IsPaused` também fica `true` durante `MatchPauseKind.Highlight` do campo 2D — filtrar `PauseReasons` e checar `HeldMatch` antes de alterar placar/gols)* |
| Property | `LiveMatch? HeldMatch { get; }` / `IReadOnlyCollection<MatchPauseReason> PauseReasons { get; }` | Detectar highlight 2D retido (`MatchPauseKind.Highlight`) e pausa real do técnico |
| Method | `static MatchSimulationController Prepare(Dictionary<string, Variant> save, string date)` | Hook Postfix para capturar o controller ativo |
| Method | `void FinishRound(bool includePlayerMatch)` | Finalizar rodada instantaneamente |

#### `MatchEngine.LiveMatch` (campos públicos)
- Placar & Estado: `HomeScore`, `AwayScore`, `CurrentMinute`, `CurrentHalf`, `Finished`, `WinnerId`, `MomentumRaw`
- Times: `HomeTeamId`, `AwayTeamId`, `HomeIsHuman`, `AwayIsHuman`, `HomeTeamDict`, `AwayTeamDict`
- Jogadores em campo: `List<MatchPlayer> HomePlayers`, `List<MatchPlayer> AwayPlayers`
- Substituições & Cartões: `HomeSubsUsed`, `AwaySubsUsed`, `HomeRedCards`, `AwayRedCards`

#### `MatchEngine.MatchPlayer` (campos públicos)
- Energia: `Energy` (`int`), `EnergyExact` (`float`)
- Atributos de linha: `TEC`, `ATA`, `DEF`, `FIS`, `MEN`
- Atributos de goleiro: `REF`, `POS`, `AER`, `SAI`
- Geral & Fase: `OVER`, `EffectiveOVR`, `Fase`, `LiveRating`
- Estado disciplinar/médico: `HasYellowCard`, `YellowCards`, `SentOff`, `Injured`, `InjurySevere`, `InjuryDays`

---

## 4. Mapa de Funcionalidades × Integração

| Categoria | Funcionalidade | Mecanismo | Alvo Exato |
|---|---|---|---|
| **Finanças** | Adicionar dinheiro (+1M / +10M / +100M) | Ação direta | `FinanceService.Credit(...)` + `FinanceService.AnnounceBalance(...)` |
| **Finanças** | Dinheiro infinito / Sem débito | Harmony Prefix | `FinanceService.HasEnough` → `true` / `FinanceService.Debit` (skip p/ humano) |
| **Finanças** | Zerar dívida bancária | Ação direta | `team["emprestimo_valor"] = 0` (`ClubBankService.DebtKey`) |
| **Elenco** | Restaurar 100% energia do elenco | Ação direta | Iterar `PlayerService.GetRoster(team)` + `PlayerEnergyService` |
| **Elenco** | Restaurar Elenco Completo (1-clique) | Ação direta | `ModActions.RestoreSquadFull()` (energia 100% + cura lesões + limpa cartões/suspensões) |
| **Elenco** | Sem fadiga em partida | Harmony Prefix | `PlayerEnergyService.CalculateMatchDrain` → `0` |
| **Elenco** | Sem lesões / Curar elenco | Harmony Prefix / Ação | `PlayerInjuryService.TryCreateMatchInjury` → `null` / zerar dias de lesão e `injury_medical`/`injury_severe` |
| **Elenco** | Transferir qualquer jogador (grátis) | Ação direta | `SquadCapacityService.CanAdd` + `PlayerService.MovePlayer(fromTeam, humanTeam, key, out _)` |
| **Mercado** | Busca filtrada de atletas | Ação direta | Filtro por texto, `PlayerData.NormalizePosition`, OVR mínimo e valor via `TransferService.CalcPlayerValue` |
| **Mercado** | Janela sempre aberta | Harmony Postfix | `TransferWindowRules.IsOpen` → `true` |
| **Mercado** | Jogadores nunca recusam o clube | Harmony Prefix | `TransferNegotiationService.GetPlayerRefusal` → `null` / `RefusesDestination` → `false` |
| **Mercado** | Empréstimos ilimitados (entrada e saída) | Harmony Prefix | `LoanService.CanReceiveAnotherLoan` / `CanOfferAnotherOutgoingLoan` → `true` |
| **Clube** | Concluir obras / Upgrade estádio | Ação direta | `StadiumService.Replace` / `Complete` + `NotifyChanged` |
| **Carreira** | Imunidade a demissão | Harmony Prefix | `CoachConfidenceService.IsDismissalDisabled` → `true` |
| **Carreira** | Revelar talentos ocultos *(v0.5.0)* | Harmony Prefix | `CareerDifficulty.IsTalentHidden` → `false` |
| **Carreira** | Confiança e apoio máximos | Ação direta | `coach_confidence = 100`, `board_support_state = "backing"`, `fan_support_state = "backing"` |
| **Partida** | Restaurar energia em campo | Ação direta | `LiveMatch.HomePlayers` / `AwayPlayers` (`Energy = 100`, `EnergyExact = 100f`) |
| **Partida** | Buff de atributos / `EffectiveOVR` ao vivo | Ação direta | `MatchPlayer` (`TEC`, `ATA`, `DEF`, `FIS`, `MEN`, `EffectiveOVR`) |
| **Partida** | Alterar placar / Velocidade | Ação direta | `LiveMatch.HomeScore` / `AwayScore`, `MatchSimulationController.Speed` |
| **UI** | Command Center nativo + KPIs + Quick Bar | Godot 4 (`CanvasLayer`) | `UiTheme` + `UiMetrics` (`ModMenuController` + `ModMenuTheme`), sidebar com contadores, toggle rows e `Tween` |
| **UI** | Notificações de feedback | Ação direta | `ToastManager.ShowSuccess(...)` |

---

## 5. Estrutura Sugerida do Projeto (`D:\dev\jogos\GoFoot\mod-menu`)

```text
D:\dev\jogos\GoFoot\mod-menu\
├── MOD_MENU_SPEC.md              # Este documento
├── GoFootModMenu.csproj          # Projeto net8.0 + Lib.Harmony + refs GodotSharp/BrasfootRevival
├── StartupHook.cs                # Namespace global: bootstrap + AssemblyLoadContext + Harmony
├── ModConfig.cs                  # Estado dos toggles (GodMode, NoInjuries, WindowAlwaysOpen, etc.)
├── ModContext.cs                 # Helpers: SaveData ativo, Time/Técnico humano, guarda Single-Player
├── Patches/
│   ├── BootstrapPatch.cs         # Postfix em GameManager._Ready() → injeta ModMenuLayer
│   ├── FinancePatches.cs         # FinanceService.HasEnough / Debit
│   ├── PlayerPatches.cs          # PlayerEnergyService / PlayerInjuryService / Discipline
│   ├── MarketPatches.cs          # TransferWindowRules / TransferNegotiationService / ContractNegotiationRules
│   ├── CareerPatches.cs          # CoachConfidenceService.IsDismissalDisabled
│   └── MatchPatches.cs           # MatchSimulationController.Prepare / Start (captura LiveMatch)
├── UI/
│   ├── ModMenuLayer.cs           # CanvasLayer + hotkey F8/Insert + abas (Finanças, Elenco, Mercado, Carreira, Partida)
│   └── ModMenuTheme.cs           # Estilo compacto e legível sobre o HUD do Godot
└── launch_gofoot_mod.bat         # Script de lançamento com DOTNET_STARTUP_HOOKS
```

---

## 6. Próximos Passos (quando for implementar)

1. Criar o `.csproj` + `StartupHook.cs` mínimo e testar a injeção com um `ToastManager.ShowSuccess("GoFoot Mod Menu carregado!")` no `GameManager._Ready()`.
2. Confirmar em runtime as chaves internas do dicionário `player` (ex.: `energia`, `forca`, `lesao_dias`, `ata`, `def`, `fis`) logando um jogador do elenco no primeiro teste.
3. Construir o `ModMenuLayer` (`CanvasLayer`) com abas e toggles persistidos em JSON.
4. Implementar os patches Harmony incrementalmente, sempre com guarda `if (IsOnlineOrRemote()) return;` para uso estritamente single-player.
