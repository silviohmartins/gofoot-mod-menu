# GoFoot Mod Menu (Trainer)

Painel interativo in-game (trainer) em modo **single-player** para o **GoFoot**, carregado via **[GoFoot Mod Loader](https://gofoot-forge.smmm.com.br/pt/projects/gofoot-mod-loader)** com interface nativa do Godot 4. Permite gerenciar finanças, estádio, elenco, mercado de transferências, carreira e partidas ao vivo pressionando **`F8`** ou **`Insert`**.

| Informação | Valor |
|---|---|
| ID do mod | `com.gofoot.mod-menu` |
| Versão | `1.1.2` |
| GoFoot Mod Loader | `>= 1.0.0` ([GoFoot Forge](https://gofoot-forge.smmm.com.br/pt/projects/gofoot-mod-loader) · [código-fonte](https://github.com/silviohmartins/gofoot-mod-loader)) |
| GoFoot suportado | Mínimo `0.3.0` · Testado na `0.6.4` |
| Atalho no jogo | `F8` ou `Insert` (abrir/fechar) · `Esc` (fechar) |
| Modo online | Não (`allowOnline: false` — suspenso automaticamente em sessões online) |

---

## Instalação

### 1. Instale o GoFoot Mod Loader

Este mod requer o **GoFoot Mod Loader** (`v1.0.0` ou mais nova) instalado na pasta do jogo (`<PastaDoJogo>`).

- Baixe e siga as instruções em **[GoFoot Mod Loader no GoFoot Forge](https://gofoot-forge.smmm.com.br/pt/projects/gofoot-mod-loader)** (código-fonte e releases também disponíveis em **[github.com/silviohmartins/gofoot-mod-loader](https://github.com/silviohmartins/gofoot-mod-loader)**).
- Para localizar `<PastaDoJogo>` na Steam: clique com o botão direito em **Gofoot** → **Gerenciar** → **Ver arquivos locais**.

### 2. Instale o GoFoot Mod Menu

1. Baixe o arquivo `mod-menu-v<versão>.zip` na página de releases do mod.
2. Extraia o conteúdo dentro de `<PastaDoJogo>\GoFootLoader\mods\`.
3. Abra o **GoFoot** normalmente pela Steam e confira no painel **Mods** do menu principal se **GoFoot Mod Menu (Trainer)** aparece como `ATIVO`.

> Os caminhos exatos variam conforme a biblioteca onde o GoFoot está instalado; abaixo, `<PastaDoJogo>` representa o diretório raiz onde está o `Gofoot.exe`.

### Estrutura de pastas

Após a primeira execução com o mod ativo, a estrutura dentro da pasta do jogo fica assim:

```text
<PastaDoJogo>\
├── Gofoot.exe
└── GoFootLoader\
    ├── mods\
    │   └── mod-menu\
    │       ├── GoFootModMenu.dll
    │       └── mod.json
    ├── config\
    │   └── com.gofoot.mod-menu\         (criada automaticamente na 1ª execução)
    │       └── mod_config.json          (estado dos toggles e velocidade de partida)
    └── logs\
        └── loader.log                   (registro de carga e eventuais avisos)
```

---

## Como Usar

- Pressione **`F8`** ou **`Insert`** em qualquer momento de uma carreira single-player para abrir ou fechar o painel (use **`Esc`** para fechar).
- A **barra de ações rápidas (`RÁPIDO`)** no topo oferece atalhos de 1 clique para **+10M**, **Restaurar Elenco**, **Confiança 100%** e **Energia Partida**.
- Na **barra lateral**, você acompanha quantos patches estão ativos por categoria e pode clicar em **Desativar Patches** (desliga todos os toggles ativos) ou **Resetar Padrões** (volta toda a configuração ao estado inicial).

---

## Funcionalidades por Aba

### 1. Finanças & Clube
*Indicadores ao vivo: Saldo, Dívida, Estádio e Gramado.*

- **Injeção de saldo e banco:** adicionar `+1M`, `+10M`, `+100M` ou `+500M` (convertidos automaticamente na moeda do save) e **Zerar Dívida**.
- **Estádio e categorias de base:** **Concluir Obras**, **Estádio + Gramado Máx** e **Academia Nível Máx (5)**.
- **Regras em tempo real (Harmony):**
  - **Dinheiro Infinito / Sem Débitos do Clube:** ignora verificação de saldo e bloqueia débitos/pagamentos de transferência do clube humano.
  - **Patrocinador Sempre Aceita Renovação (100%):** aceita qualquer valor proposto na renovação de patrocínio por 12 meses.

### 2. Elenco
*Indicadores ao vivo: Total de atletas, Energia Média, Lesionados e Suspensos.*

- **Ações imediatas:** **Restaurar Tudo** (energia 100% + cura de lesões + limpeza de cartões/suspensões), **Energia 100%**, **Curar Lesionados** e **Limpar Cartões**.
- **Proteções automáticas (Harmony):**
  - **Sem Fadiga em Partida (Energia 100%):** impede o desgaste em campo e mantém energia cheia ao final do jogo.
  - **Sem Lesões no Time Humano:** anula novas lesões durante partidas para os atletas do seu clube.
  - **Ignorar Cartões e Suspensões:** limpa automaticamente cartões amarelos e suspensões do elenco após cada rodada.
- **Editor rápido de atributos (todo o elenco):** `+2 OVR/Atr`, `+5 OVR/Atr`, `+10 OVR/Atr` e **Maximizar Tudo (99)**.

### 3. Mercado
- **Regras de transferência e contratos (Harmony):**
  - **Janela de Transferências Sempre Aberta:** libera compras e vendas em qualquer data do calendário.
  - **Jogadores Nunca Recusam o Clube:** remove recusas por reputação, nível do clube, ambição esportiva ou jogadores inegociáveis.
  - **Preço Pedido Reduzido em 90%:** reduz a pedida dos clubes vendedores para 10% (mínimo `1.000`).
  - **Jogadores Sempre Aceitam Proposta Salarial:** qualquer oferta salarial positiva é aceita na contratação ou renovação.
  - **Empréstimos Ilimitados (Entrada e Saída):** ignora o teto de empréstimos ativos da dificuldade.
- **Contratação Gratuita Instantânea:** busca de atletas por nome ou clube, filtro por posição (`GOL`, `ZAG`, `LAT`, `VOL`, `MEI`, `PON`, `ATA`) e OVR mínimo (`70+` até `90+`), ordenados pelo maior OVR e respeitando o limite de 35 vagas do elenco.

### 4. Carreira
*Indicadores ao vivo: Confiança, Diretoria, Torcida e Reputação.*

- **Proteções e visibilidade (Harmony):**
  - **Imunidade Total a Demissão:** impede demissão por queda de confiança, objetivos ou derrotas em clássicos.
  - **Revelar Talentos Ocultos:** exibe o valor numérico de `TAL` mesmo quando a dificuldade oculta talentos.
- **Ações imediatas:** **Confiança 100% + Apoio Máximo**, **Reputação Clube** (`+10` / `= 100`) e **Reputação Técnico** (`+10` / `= 100`).

### 5. Partida
*Indicadores ao vivo: Placar, Minuto / Estado e Velocidade.*

- **Velocidade da simulação:** `1x`, `2x`, `4x`, `8x` e `12x` (salva automaticamente entre partidas).
- **Placar e rodada ao vivo:** **Casa +/-1 Gol**, **Fora +/-1 Gol** e **Finalizar Rodada Instantaneamente**.
  - Para adicionar gols do time humano, pause a partida (fora de lance 2D): o painel abre um seletor de **autor do gol** e **assistência** para atualizar as estatísticas corretamente.
- **Time humano em campo:** **Energia 100%**, **Buff +10 Atr**, **Maximizar 99** e **Limpar Cartões/Lesões**.

---

## Configuração, Modo Online e Resolução de Problemas

- **Persistência de configurações:** o estado dos toggles e a velocidade de partida ficam salvos em `<PastaDoJogo>\GoFootLoader\config\com.gofoot.mod-menu\mod_config.json` (se existir um `mod_config.json` antigo na pasta do mod, ele é migrado automaticamente na primeira carga).
- **Exclusivo para single-player:** o mod declara `"allowOnline": false`. Ao entrar em sessões online ou remotas, o GoFoot Mod Loader suspende os patches automaticamente e o painel fecha sozinho se estiver aberto.
- **Logs:** em caso de problema, verifique `<PastaDoJogo>\GoFootLoader\logs\loader.log` (acessível também pelo botão de logs no painel **Mods**) e busque por `com.gofoot.mod-menu`.
- **Desativar ou desinstalar:** desative o mod pelo painel **Mods** no menu principal do jogo, ou remova a pasta `<PastaDoJogo>\GoFootLoader\mods\mod-menu\`.

---

## Desenvolvimento e Compilação

### Estrutura do repositório

```text
gofoot-mod-menu/
├── GoFootModMenu.csproj          Projeto .NET 8 + Lib.Harmony + referências do jogo/loader
├── mod.json                      Manifesto lido pelo GoFoot Mod Loader
├── ModMenuMod.cs                 Ponto de entrada IGoFootMod (ciclo de vida e Harmony.PatchAll)
├── ModConfig.cs                  Persistência dos toggles em mod_config.json
├── ModContext.cs                 Acesso ao save, time humano e guarda de sessão offline
├── ModActions.cs                 Ações diretas de finanças, elenco, mercado, carreira e partida
├── MatchDayBridge.cs             Integração com a simulação de partidas ao vivo
├── ModLogger.cs                  Ponte de logs para o GoFoot Mod Loader
├── Patches/                      Patches Harmony (Finance, Player, Market, Career, Match)
├── UI/                           Interface nativa Godot 4 (ModMenuController e ModMenuTheme)
└── scripts/publish-release.ps1   Build, empacotamento zip + SHA-256 e publicação de release
```

### Requisitos

- **.NET 8 SDK**
- **GoFoot** instalado (para referenciar `BrasfootRevival.dll` e `GodotSharp.dll` em `<PastaDoJogo>\data_BrasfootRevival_windows_x86_64\`)
- **GoFoot Mod Loader** (para referenciar `GoFootLoader.Core.dll` — pode apontar diretamente para `<PastaDoJogo>\GoFootLoader` ou para a pasta `dist` de um clone local do [gofoot-mod-loader](https://github.com/silviohmartins/gofoot-mod-loader))

### Compilar

Informe os caminhos locais via propriedades MSBuild (`GameDataDir` e `ModLoaderDistDir`) caso sua instalação esteja em diretórios diferentes dos padrões:

```powershell
dotnet build GoFootModMenu.csproj -c Release `
  -p:GameDataDir="<PastaDoJogo>\data_BrasfootRevival_windows_x86_64" `
  -p:ModLoaderDistDir="<PastaDoJogo>\GoFootLoader"
```

- Se `GameDataDir` não for informado, o `.csproj` usa o caminho padrão da Steam (`C:\Program Files (x86)\Steam\steamapps\common\Gofoot\data_BrasfootRevival_windows_x86_64`).
- Se `ModLoaderDistDir` não for informado, o `.csproj` procura `..\gofoot-mod-loader\dist`.
- Quando `$(ModLoaderDistDir)\GoFootLoader.Core.dll` existe, o build copia automaticamente `GoFootModMenu.dll` e `mod.json` para `$(ModDeployDir)` (por padrão `$(ModLoaderDistDir)\mods\mod-menu`). Para redirecionar essa cópia, sobrescreva `-p:ModDeployDir="<Destino>"`.

### Gerar pacote de distribuição

O script `scripts/publish-release.ps1` compila em Release usando a versão do `mod.json` e gera o `.zip` + `.sha256` em `dist\release\`:

```powershell
# Apenas compilar e gerar o pacote zip (sem criar tag nem publicar no GitHub)
.\scripts\publish-release.ps1 -PackageOnly -LoaderDistDir "<PastaComGoFootLoaderCore>"

# Validar pré-requisitos de publicação sem publicar
.\scripts\publish-release.ps1 -DryRun -LoaderDistDir "<PastaComGoFootLoaderCore>"
```
