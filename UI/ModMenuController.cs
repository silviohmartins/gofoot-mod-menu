using System;
using System.Collections.Generic;
using Godot;
using SysDict = System.Collections.Generic.Dictionary<string, Godot.Variant>;
using GDict = Godot.Collections.Dictionary<string, Godot.Variant>;

namespace GoFootModMenu.UI;

internal sealed class ModMenuController
{
    private static readonly (string Label, string Code)[] PositionFilters =
    {
        ("Pos: Todas", "ALL"),
        ("GOL (G)", "G"),
        ("ZAG (Z)", "Z"),
        ("LAT (L)", "L"),
        ("VOL (V)", "V"),
        ("MEI (M)", "M"),
        ("PON (P)", "P"),
        ("ATA (CA)", "CA")
    };

    private static readonly (string Label, int MinOvr)[] MinOverFilters =
    {
        ("OVR: Todos", 0),
        ("OVR 70+", 70),
        ("OVR 75+", 75),
        ("OVR 80+", 80),
        ("OVR 85+", 85),
        ("OVR 90+", 90)
    };

    private static ModMenuController? _instance;

    private readonly List<Action> _syncToggleCallbacks = new();
    private readonly List<(Button Button, string Suffix)> _moneyButtons = new();
    private readonly List<(Button Button, float Speed)> _speedButtons = new();
    private readonly List<(Button Button, Label TitleLabel, Label BadgeLabel)> _navItems = new();
    private readonly List<ScrollContainer> _pages = new();

    private bool _suppressToggleEvents;
    private bool _prevToggleKeyDown;
    private bool _prevEscDown;
    private double _refreshAccumulator;
    private int _activePageIndex;
    private FinanceCurrency? _lastRenderedCurrency;
    private float _lastHighlightedSpeed = -1f;
    private Vector2 _lastViewportSize;

    private SceneTree? _tree;
    private CanvasLayer? _layer;
    private Control? _rootOverlay;
    private PanelContainer? _mainPanel;
    private Tween? _animTween;

    // Sidebar & Header & Footer
    private PanelContainer? _modePill;
    private Label? _modeBadgeLabel;
    private Label? _activeCountLabel;
    private Label? _clubNameLabel;
    private Label? _clubMetaLabel;
    private Label? _footerStatusLabel;

    // KPIs: Finanças
    private Label? _kpiBalanceVal;
    private Label? _kpiBalanceSub;
    private Label? _kpiDebtVal;
    private Label? _kpiDebtSub;
    private Label? _kpiStadiumVal;
    private Label? _kpiStadiumSub;
    private Label? _kpiPitchVal;
    private Label? _kpiPitchSub;

    // KPIs: Elenco
    private Label? _kpiSquadTotalVal;
    private Label? _kpiSquadTotalSub;
    private Label? _kpiSquadEnergyVal;
    private Label? _kpiSquadEnergySub;
    private Label? _kpiSquadInjuredVal;
    private Label? _kpiSquadInjuredSub;
    private Label? _kpiSquadSuspVal;
    private Label? _kpiSquadSuspSub;

    // KPIs: Carreira
    private Label? _kpiConfidenceVal;
    private Label? _kpiConfidenceSub;
    private Label? _kpiBoardVal;
    private Label? _kpiBoardSub;
    private Label? _kpiFanVal;
    private Label? _kpiFanSub;
    private Label? _kpiRepVal;
    private Label? _kpiRepSub;

    // KPIs: Partida
    private Label? _kpiMatchScoreVal;
    private Label? _kpiMatchScoreSub;
    private Label? _kpiMatchTimeVal;
    private Label? _kpiMatchTimeSub;
    private Label? _kpiMatchSpeedVal;
    private Label? _kpiMatchSpeedSub;

    // Seletor de autor do gol (aba Partida)
    private PanelContainer? _goalPickerBox;
    private Label? _goalPickerTitle;
    private OptionButton? _goalScorerOption;
    private OptionButton? _goalAssistOption;
    private readonly List<string> _goalScorerIds = new();
    private readonly List<string?> _goalAssistIds = new();
    private bool _goalPickerHome;

    // Busca de mercado
    private LineEdit? _searchInput;
    private OptionButton? _searchPosFilter;
    private OptionButton? _searchMinOvrFilter;
    private VBoxContainer? _searchResultsBox;

    private ModMenuController()
    {
    }

    public static void EnsureInitialized(GameManager gm)
    {
        if (_instance != null && _instance._layer != null && GodotObject.IsInstanceValid(_instance._layer))
        {
            return;
        }

        try
        {
            SceneTree? tree = gm.GetTree();
            if (tree == null || tree.Root == null)
            {
                ModLogger.Warn("SceneTree não disponível durante EnsureInitialized.");
                return;
            }

            _instance = new ModMenuController();
            _instance.BuildUi(tree);
            ModContext.StatusMessage += _instance.OnStatusMessage;

            ModLogger.Info("ModMenuController: UI montada e pronta. Pressione F8 ou Insert.");

            try
            {
                if (ToastManager.Instance != null)
                {
                    ToastManager.ShowSuccess("GoFoot Mod Menu carregado! Pressione F8 ou Insert.");
                }
            }
            catch
            {
            }

            SceneTreeTimer timer = tree.CreateTimer(0.6);
            timer.Timeout += () =>
            {
                try
                {
                    ToastManager.ShowSuccess("GoFoot Mod Menu carregado! Pressione F8 ou Insert.");
                }
                catch
                {
                }
            };
        }
        catch (Exception ex)
        {
            ModLogger.Error("Falha ao inicializar ModMenuController", ex);
        }
    }

    public static void Teardown()
    {
        ModMenuController? inst = _instance;
        _instance = null;
        if (inst == null)
        {
            return;
        }

        try
        {
            ModContext.StatusMessage -= inst.OnStatusMessage;
            if (inst._animTween != null && GodotObject.IsInstanceValid(inst._animTween))
            {
                inst._animTween.Kill();
            }
            if (inst._tree != null)
            {
                inst._tree.ProcessFrame -= inst.OnProcessFrame;
            }
            if (inst._layer != null && GodotObject.IsInstanceValid(inst._layer))
            {
                inst._layer.QueueFree();
            }
        }
        catch (Exception ex)
        {
            ModLogger.Warn($"Erro ao descarregar UI do ModMenu: {ex.Message}");
        }
    }

    /// <summary>
    /// Chamado pelo loader (thread principal) quando a sessão alterna entre offline e online/remota.
    /// Fecha o painel ao entrar em sessão online; os patches Harmony já são removidos pelo loader.
    /// </summary>
    public static void HandleSessionModeChanged(bool onlineOrRemote)
    {
        ModMenuController? inst = _instance;
        if (inst == null || inst._rootOverlay == null || !GodotObject.IsInstanceValid(inst._rootOverlay))
        {
            return;
        }

        try
        {
            if (onlineOrRemote && inst._rootOverlay.Visible)
            {
                inst.SetVisible(false, immediate: true);
                ModContext.NotifyDanger("Mod Menu desativado automaticamente: sessão Online/Remota detectada.");
            }
            else if (!onlineOrRemote && inst._rootOverlay.Visible)
            {
                inst.RefreshLiveStats();
            }
        }
        catch (Exception ex)
        {
            ModLogger.Warn($"Erro ao tratar mudança de sessão no ModMenu: {ex.Message}");
        }
    }

    // ==================== CONSTRUÇÃO DA UI ====================

    private void BuildUi(SceneTree tree)
    {
        _tree = tree;
        Vector2 vp = GetViewportSize();
        var metrics = new UiMetrics(vp);
        _lastViewportSize = vp;

        _layer = new CanvasLayer
        {
            Name = "GoFootModMenuLayer",
            Layer = 78
        };

        _rootOverlay = new Control
        {
            Name = "ModMenuOverlay",
            Visible = false,
            MouseFilter = Control.MouseFilterEnum.Stop,
            AutoTranslateMode = Node.AutoTranslateModeEnum.Disabled,
            Theme = ModMenuTheme.Build(metrics)
        };
        _rootOverlay.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

        var backdrop = new ColorRect
        {
            Color = new Color(0.02f, 0.04f, 0.08f, 0.62f),
            MouseFilter = Control.MouseFilterEnum.Stop
        };
        backdrop.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        backdrop.GuiInput += evt =>
        {
            if (evt is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left })
            {
                SetVisible(false);
            }
        };
        _rootOverlay.AddChild(backdrop);

        var center = new CenterContainer
        {
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        center.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _rootOverlay.AddChild(center);

        _mainPanel = new PanelContainer
        {
            MouseFilter = Control.MouseFilterEnum.Stop
        };
        _mainPanel.AddThemeStyleboxOverride("panel", ModMenuTheme.CreatePanelStyle(ModMenuTheme.BgRoot, ModMenuTheme.BorderSubtle, 12, 0, 1));
        center.AddChild(_mainPanel);

        var shellHBox = new HBoxContainer();
        shellHBox.AddThemeConstantOverride("separation", 0);
        _mainPanel.AddChild(shellHBox);

        BuildSidebar(shellHBox);

        var contentMargin = new MarginContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };
        contentMargin.AddThemeConstantOverride("margin_left", 16);
        contentMargin.AddThemeConstantOverride("margin_right", 16);
        contentMargin.AddThemeConstantOverride("margin_top", 14);
        contentMargin.AddThemeConstantOverride("margin_bottom", 12);
        shellHBox.AddChild(contentMargin);

        var rightVBox = new VBoxContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };
        rightVBox.AddThemeConstantOverride("separation", 10);
        contentMargin.AddChild(rightVBox);

        BuildHeader(rightVBox);
        BuildQuickActionsBar(rightVBox);

        var pageHost = new Control
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0, 260)
        };
        rightVBox.AddChild(pageHost);

        _pages.Clear();
        RegisterPage(pageHost, BuildFinancePage());
        RegisterPage(pageHost, BuildSquadPage());
        RegisterPage(pageHost, BuildMarketPage());
        RegisterPage(pageHost, BuildCareerPage());
        RegisterPage(pageHost, BuildMatchPage());

        BuildFooter(rightVBox);

        _layer.AddChild(_rootOverlay);
        tree.Root.CallDeferred(Node.MethodName.AddChild, _layer);
        tree.ProcessFrame += OnProcessFrame;

        ApplyResponsiveSize();
        SelectPage(0);
        SyncAllToggles();
        RefreshLiveStats();
    }

    private void BuildSidebar(HBoxContainer shell)
    {
        var sidebarPanel = new PanelContainer
        {
            CustomMinimumSize = new Vector2(210, 0),
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };
        StyleBoxFlat sideStyle = ModMenuTheme.CreatePanelStyle(ModMenuTheme.BgSidebar, ModMenuTheme.BorderSubtle, 0, 14, 0);
        sideStyle.CornerRadiusTopLeft = 12;
        sideStyle.CornerRadiusBottomLeft = 12;
        sideStyle.BorderWidthRight = 1;
        sideStyle.BorderColor = ModMenuTheme.BorderSubtle;
        sidebarPanel.AddThemeStyleboxOverride("panel", sideStyle);
        shell.AddChild(sidebarPanel);

        var sideCol = new VBoxContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };
        sideCol.AddThemeConstantOverride("separation", 8);
        sidebarPanel.AddChild(sideCol);

        // Marca
        var brandCol = new VBoxContainer();
        brandCol.AddThemeConstantOverride("separation", 1);
        sideCol.AddChild(brandCol);

        var kicker = new Label { Text = "GOFOOT", AutowrapMode = TextServer.AutowrapMode.Off };
        kicker.AddThemeFontSizeOverride("font_size", 11);
        kicker.AddThemeColorOverride("font_color", ModMenuTheme.TextMuted);
        brandCol.AddChild(kicker);

        var brandRow = new HBoxContainer();
        brandRow.AddThemeConstantOverride("separation", 6);
        brandCol.AddChild(brandRow);

        var title = new Label { Text = "MOD MENU", AutowrapMode = TextServer.AutowrapMode.Off };
        ModMenuTheme.ApplyBold(title, fontSize: 17, color: ModMenuTheme.Accent);
        brandRow.AddChild(title);

        var verLbl = new Label { Text = "v1.1", AutowrapMode = TextServer.AutowrapMode.Off };
        verLbl.AddThemeFontSizeOverride("font_size", 11);
        verLbl.AddThemeColorOverride("font_color", ModMenuTheme.TextMuted);
        verLbl.SizeFlagsVertical = Control.SizeFlags.ShrinkEnd;
        brandRow.AddChild(verLbl);

        _modePill = ModMenuTheme.CreatePillBadge("SINGLE-PLAYER", ModMenuTheme.Accent, ModMenuTheme.AccentSoft, out _modeBadgeLabel);
        _modePill.SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin;
        sideCol.AddChild(_modePill);

        sideCol.AddChild(new HSeparator());

        // Navegação
        var navBox = new VBoxContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };
        navBox.AddThemeConstantOverride("separation", 4);
        sideCol.AddChild(navBox);

        _navItems.Clear();
        AddNavItem(navBox, 0, "Finanças & Clube");
        AddNavItem(navBox, 1, "Elenco");
        AddNavItem(navBox, 2, "Mercado");
        AddNavItem(navBox, 3, "Carreira");
        AddNavItem(navBox, 4, "Partida");

        sideCol.AddChild(new HSeparator());

        // Rodapé da sidebar
        _activeCountLabel = new Label
        {
            Text = "0 patches ativos",
            AutowrapMode = TextServer.AutowrapMode.Off,
            ClipText = true,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis
        };
        _activeCountLabel.AddThemeFontSizeOverride("font_size", 12);
        _activeCountLabel.AddThemeColorOverride("font_color", ModMenuTheme.TextMuted);
        sideCol.AddChild(_activeCountLabel);

        var disableBtn = new Button
        {
            Text = "Desativar Patches",
            MouseDefaultCursorShape = Control.CursorShape.PointingHand
        };
        ModMenuTheme.ApplyDangerButton(disableBtn);
        disableBtn.Pressed += () =>
        {
            ModConfig.DisableAllToggles();
            SyncAllToggles();
            RefreshLiveStats();
            ModContext.NotifyWarning("Todos os patches Harmony foram desativados.");
        };
        sideCol.AddChild(disableBtn);

        var resetBtn = new Button
        {
            Text = "Resetar Padrões",
            MouseDefaultCursorShape = Control.CursorShape.PointingHand
        };
        resetBtn.Pressed += () =>
        {
            ModConfig.ResetDefaults();
            SyncAllToggles();
            RefreshLiveStats();
            ModContext.NotifySuccess("Configurações resetadas para os padrões.");
        };
        sideCol.AddChild(resetBtn);
    }

    private void AddNavItem(VBoxContainer parent, int index, string title)
    {
        var btn = new Button
        {
            Text = string.Empty,
            CustomMinimumSize = new Vector2(0, 38),
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            MouseDefaultCursorShape = Control.CursorShape.PointingHand
        };
        btn.Pressed += () => SelectPage(index);

        var margin = new MarginContainer
        {
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        margin.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        margin.AddThemeConstantOverride("margin_left", 12);
        margin.AddThemeConstantOverride("margin_right", 10);
        btn.AddChild(margin);

        var row = new HBoxContainer
        {
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        row.AddThemeConstantOverride("separation", 6);
        margin.AddChild(row);

        var titleLbl = new Label
        {
            Text = title,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            VerticalAlignment = VerticalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.Off,
            ClipText = true,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        row.AddChild(titleLbl);

        var badgeLbl = new Label
        {
            Text = string.Empty,
            VerticalAlignment = VerticalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.Off,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        ModMenuTheme.ApplyBold(badgeLbl, fontSize: 11, color: ModMenuTheme.Accent);
        row.AddChild(badgeLbl);

        parent.AddChild(btn);
        _navItems.Add((btn, titleLbl, badgeLbl));
    }

    private void SelectPage(int index)
    {
        if (index < 0 || index >= _pages.Count)
        {
            return;
        }
        _activePageIndex = index;

        for (int i = 0; i < _pages.Count; i++)
        {
            _pages[i].Visible = i == index;
        }

        for (int i = 0; i < _navItems.Count; i++)
        {
            bool selected = i == index;
            (Button btn, Label titleLbl, _) = _navItems[i];
            ModMenuTheme.ApplyNavButton(btn, selected);
            if (selected)
            {
                ModMenuTheme.ApplyBold(titleLbl, color: ModMenuTheme.TextPrimary);
            }
            else
            {
                Font? textFont = ModMenuTheme.TextFont;
                if (textFont != null)
                {
                    titleLbl.AddThemeFontOverride("font", textFont);
                }
                titleLbl.AddThemeColorOverride("font_color", ModMenuTheme.TextMuted);
            }
        }
    }

    private void RegisterPage(Control host, ScrollContainer page)
    {
        page.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        page.Visible = false;
        host.AddChild(page);
        _pages.Add(page);
    }

    private void BuildHeader(VBoxContainer parent)
    {
        var headerRow = new HBoxContainer();
        headerRow.AddThemeConstantOverride("separation", 10);
        parent.AddChild(headerRow);

        var titleCol = new VBoxContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
        };
        titleCol.AddThemeConstantOverride("separation", 1);
        headerRow.AddChild(titleCol);

        _clubNameLabel = new Label
        {
            Text = "Aguardando save ativo...",
            AutowrapMode = TextServer.AutowrapMode.Off,
            ClipText = true,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis
        };
        ModMenuTheme.ApplyBold(_clubNameLabel, fontSize: 16, color: ModMenuTheme.TextPrimary);
        titleCol.AddChild(_clubNameLabel);

        _clubMetaLabel = new Label
        {
            Text = "Entre em uma carreira single-player para gerenciar o clube.",
            AutowrapMode = TextServer.AutowrapMode.Off,
            ClipText = true,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis
        };
        _clubMetaLabel.AddThemeFontSizeOverride("font_size", 12);
        _clubMetaLabel.AddThemeColorOverride("font_color", ModMenuTheme.TextMuted);
        titleCol.AddChild(_clubMetaLabel);

        var closeBtn = new Button
        {
            Text = "✕",
            CustomMinimumSize = new Vector2(34, 34),
            TooltipText = "Fechar (Esc)",
            MouseDefaultCursorShape = Control.CursorShape.PointingHand
        };
        ModMenuTheme.ApplyGhostButton(closeBtn);
        closeBtn.Pressed += () => SetVisible(false);
        headerRow.AddChild(closeBtn);
    }

    private void BuildQuickActionsBar(VBoxContainer parent)
    {
        var bar = new PanelContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
        };
        bar.AddThemeStyleboxOverride("panel", ModMenuTheme.CreateBox(ModMenuTheme.BgSurfaceAlt, ModMenuTheme.BorderSubtle, 8, 10, 7, 1));
        parent.AddChild(bar);

        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 8);
        bar.AddChild(row);

        var tag = new Label
        {
            Text = "RÁPIDO",
            VerticalAlignment = VerticalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.Off
        };
        ModMenuTheme.ApplyBold(tag, fontSize: 11, color: ModMenuTheme.Accent);
        row.AddChild(tag);

        AddMoneyButton(row, "10M", 10_000_000L, softAccent: true);

        Button squadBtn = AddActionButton(row, "Restaurar Elenco", () => ModActions.RestoreSquadFull());
        ModMenuTheme.ApplySoftAccentButton(squadBtn);

        AddActionButton(row, "Confiança 100%", () => ModActions.MaxBoardConfidence());
        AddActionButton(row, "Energia Partida", () => ModActions.RestoreLiveEnergy());
    }

    private void BuildFooter(VBoxContainer parent)
    {
        var footerRow = new HBoxContainer();
        footerRow.AddThemeConstantOverride("separation", 10);
        parent.AddChild(footerRow);

        _footerStatusLabel = new Label
        {
            Text = "Pronto. Pressione F8 ou Insert para alternar o painel.",
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            AutowrapMode = TextServer.AutowrapMode.Off,
            ClipText = true,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis
        };
        _footerStatusLabel.AddThemeFontSizeOverride("font_size", 12);
        _footerStatusLabel.AddThemeColorOverride("font_color", ModMenuTheme.TextMuted);
        footerRow.AddChild(_footerStatusLabel);

        var hint = new Label
        {
            Text = "F8 / Insert  •  Esc fechar",
            AutowrapMode = TextServer.AutowrapMode.Off
        };
        hint.AddThemeFontSizeOverride("font_size", 12);
        hint.AddThemeColorOverride("font_color", ModMenuTheme.TextMuted);
        footerRow.AddChild(hint);
    }

    // ==================== PÁGINAS ====================

    private ScrollContainer BuildFinancePage()
    {
        VBoxContainer box = CreateScrollPage("Finanças", out ScrollContainer scroll);

        HBoxContainer kpiRow = CreateRow();
        box.AddChild(kpiRow);
        kpiRow.AddChild(ModMenuTheme.CreateKpiCard("Saldo", out _kpiBalanceVal, out _kpiBalanceSub));
        kpiRow.AddChild(ModMenuTheme.CreateKpiCard("Dívida", out _kpiDebtVal, out _kpiDebtSub));
        kpiRow.AddChild(ModMenuTheme.CreateKpiCard("Estádio", out _kpiStadiumVal, out _kpiStadiumSub));
        kpiRow.AddChild(ModMenuTheme.CreateKpiCard("Gramado", out _kpiPitchVal, out _kpiPitchSub));

        AddCardSection(box, "Injeção de Saldo e Banco", "Créditos registrados no caixa e limpeza de empréstimos.", card =>
        {
            HBoxContainer row = CreateRow();
            card.AddChild(row);
            AddMoneyButton(row, "1M", 1_000_000L);
            AddMoneyButton(row, "10M", 10_000_000L);
            AddMoneyButton(row, "100M", 100_000_000L);
            AddMoneyButton(row, "500M", 500_000_000L);
            AddActionButton(row, "Zerar Dívida", () => ModActions.ClearBankDebt());
        });

        AddCardSection(box, "Regras Financeiras (Harmony)", "Interceptações em tempo real para o clube humano.", card =>
        {
            AddToggleRow(
                card,
                "Dinheiro Infinito / Sem Débitos do Clube",
                "Ignora verificação de saldo e bloqueia débitos/pagamentos de transferência do clube humano.",
                () => ModConfig.Current.InfiniteMoney,
                v => ModConfig.Current.InfiniteMoney = v);

            AddToggleRow(
                card,
                "Patrocinador Sempre Aceita Renovação (100%)",
                "Qualquer valor proposto na renovação de patrocínio é aceito por 12 meses.",
                () => ModConfig.Current.SponsorAlwaysAccept,
                v => ModConfig.Current.SponsorAlwaysAccept = v);
        });

        AddCardSection(box, "Estádio e Categorias de Base", "Evolução instantânea de infraestrutura.", card =>
        {
            HBoxContainer row = CreateRow();
            card.AddChild(row);
            AddActionButton(row, "Concluir Obras", () => ModActions.CompleteStadiumWorks());
            AddActionButton(row, "Estádio + Gramado Máx", () => ModActions.MaxOutStadium(), accent: true);
            AddActionButton(row, "Academia Nível Máx (5)", () => ModActions.MaxOutAcademy(), accent: true);
        });

        return scroll;
    }

    private ScrollContainer BuildSquadPage()
    {
        VBoxContainer box = CreateScrollPage("Elenco", out ScrollContainer scroll);

        HBoxContainer kpiRow = CreateRow();
        box.AddChild(kpiRow);
        kpiRow.AddChild(ModMenuTheme.CreateKpiCard("Elenco", out _kpiSquadTotalVal, out _kpiSquadTotalSub));
        kpiRow.AddChild(ModMenuTheme.CreateKpiCard("Energia Média", out _kpiSquadEnergyVal, out _kpiSquadEnergySub));
        kpiRow.AddChild(ModMenuTheme.CreateKpiCard("Lesionados", out _kpiSquadInjuredVal, out _kpiSquadInjuredSub));
        kpiRow.AddChild(ModMenuTheme.CreateKpiCard("Suspensos", out _kpiSquadSuspVal, out _kpiSquadSuspSub));

        AddCardSection(box, "Ações Imediatas no Elenco", "Recuperação instantânea de condição física, DM e disciplina.", card =>
        {
            HBoxContainer row = CreateRow();
            card.AddChild(row);
            AddActionButton(row, "Restaurar Tudo", () => ModActions.RestoreSquadFull(), accent: true);
            AddActionButton(row, "Energia 100%", () => ModActions.RestoreSquadEnergy());
            AddActionButton(row, "Curar Lesionados", () => ModActions.HealSquadInjuries());
            AddActionButton(row, "Limpar Cartões", () => ModActions.ClearSquadDiscipline());
        });

        AddCardSection(box, "Proteções Automáticas (Harmony)", "Mantém seus atletas disponíveis partida após partida.", card =>
        {
            AddToggleRow(
                card,
                "Sem Fadiga em Partida (Energia 100%)",
                "Impede desgaste em campo e mantém 100% de energia ao fim de cada jogo.",
                () => ModConfig.Current.NoMatchFatigue,
                v => ModConfig.Current.NoMatchFatigue = v);

            AddToggleRow(
                card,
                "Sem Lesões no Time Humano",
                "Anula novas lesões durante partidas para os jogadores do seu clube.",
                () => ModConfig.Current.NoInjuries,
                v => ModConfig.Current.NoInjuries = v);

            AddToggleRow(
                card,
                "Ignorar Cartões e Suspensões",
                "Limpa automaticamente cartões amarelos e suspensões do elenco após cada rodada.",
                () => ModConfig.Current.NoDiscipline,
                v => ModConfig.Current.NoDiscipline = v);
        });

        AddCardSection(box, "Editor Rápido de Atributos (Todo o Elenco)", "Ajusta os atributos principais e OVR dos jogadores do clube.", card =>
        {
            HBoxContainer row = CreateRow();
            card.AddChild(row);
            AddActionButton(row, "+2 OVR/Atr", () => ModActions.BoostSquadAttributes(2));
            AddActionButton(row, "+5 OVR/Atr", () => ModActions.BoostSquadAttributes(5));
            AddActionButton(row, "+10 OVR/Atr", () => ModActions.BoostSquadAttributes(10));
            AddActionButton(row, "Maximizar Tudo (99)", () => ModActions.BoostSquadAttributes(0, setToMax: true), danger: true);
        });

        return scroll;
    }

    private ScrollContainer BuildMarketPage()
    {
        VBoxContainer box = CreateScrollPage("Mercado", out ScrollContainer scroll);

        AddCardSection(box, "Regras de Transferência e Contratos (Harmony)", "Libera negociações, janela e limites de empréstimo.", card =>
        {
            AddToggleRow(
                card,
                "Janela de Transferências Sempre Aberta",
                "Permite compras e vendas em qualquer data do calendário.",
                () => ModConfig.Current.WindowAlwaysOpen,
                v => ModConfig.Current.WindowAlwaysOpen = v);

            AddToggleRow(
                card,
                "Jogadores Nunca Recusam o Clube",
                "Remove recusas por reputação, nível do clube, ambição esportiva ou jogador inegociável.",
                () => ModConfig.Current.PlayersNeverRefuse,
                v => ModConfig.Current.PlayersNeverRefuse = v);

            AddToggleRow(
                card,
                "Preço Pedido Reduzido em 90%",
                "Derruba o valor pedido pelos clubes vendedores para 10% (mínimo 1.000).",
                () => ModConfig.Current.DiscountAskingPrice,
                v => ModConfig.Current.DiscountAskingPrice = v);

            AddToggleRow(
                card,
                "Jogadores Sempre Aceitam Proposta Salarial",
                "Qualquer oferta salarial positiva é aceita na hora na renovação ou contratação.",
                () => ModConfig.Current.AlwaysAcceptContracts,
                v => ModConfig.Current.AlwaysAcceptContracts = v);

            AddToggleRow(
                card,
                "Empréstimos Ilimitados (Entrada e Saída)",
                "Ignora o teto de empréstimos ativos da dificuldade tanto para receber quanto para emprestar.",
                () => ModConfig.Current.UnlimitedLoans,
                v => ModConfig.Current.UnlimitedLoans = v);
        });

        AddCardSection(box, "Contratação Gratuita Instantânea", "Filtre por nome/time, posição e OVR mínimo (ordenado pelo maior OVR).", card =>
        {
            HBoxContainer searchRow = CreateRow();
            card.AddChild(searchRow);

            _searchInput = new LineEdit
            {
                PlaceholderText = "Nome do jogador ou clube (vazio = top OVR)...",
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
            };
            _searchInput.TextSubmitted += _ => RunPlayerSearch();
            searchRow.AddChild(_searchInput);

            _searchPosFilter = new OptionButton
            {
                CustomMinimumSize = new Vector2(118, 0),
                MouseDefaultCursorShape = Control.CursorShape.PointingHand
            };
            foreach ((string label, _) in PositionFilters)
            {
                _searchPosFilter.AddItem(label);
            }
            _searchPosFilter.Select(0);
            _searchPosFilter.ItemSelected += _ => RunPlayerSearch();
            searchRow.AddChild(_searchPosFilter);

            _searchMinOvrFilter = new OptionButton
            {
                CustomMinimumSize = new Vector2(112, 0),
                MouseDefaultCursorShape = Control.CursorShape.PointingHand
            };
            foreach ((string label, _) in MinOverFilters)
            {
                _searchMinOvrFilter.AddItem(label);
            }
            _searchMinOvrFilter.Select(0);
            _searchMinOvrFilter.ItemSelected += _ => RunPlayerSearch();
            searchRow.AddChild(_searchMinOvrFilter);

            AddActionButton(searchRow, "Buscar", RunPlayerSearch, accent: true, expand: false);

            _searchResultsBox = new VBoxContainer();
            _searchResultsBox.AddThemeConstantOverride("separation", 6);
            card.AddChild(_searchResultsBox);
            _searchResultsBox.AddChild(ModMenuTheme.CreateInfoLabel("Pesquise ou aplique um filtro para listar atletas disponíveis (limite do elenco: 35)."));
        });

        return scroll;
    }

    private ScrollContainer BuildCareerPage()
    {
        VBoxContainer box = CreateScrollPage("Carreira", out ScrollContainer scroll);

        HBoxContainer kpiRow = CreateRow();
        box.AddChild(kpiRow);
        kpiRow.AddChild(ModMenuTheme.CreateKpiCard("Confiança", out _kpiConfidenceVal, out _kpiConfidenceSub));
        kpiRow.AddChild(ModMenuTheme.CreateKpiCard("Diretoria", out _kpiBoardVal, out _kpiBoardSub));
        kpiRow.AddChild(ModMenuTheme.CreateKpiCard("Torcida", out _kpiFanVal, out _kpiFanSub));
        kpiRow.AddChild(ModMenuTheme.CreateKpiCard("Reputação", out _kpiRepVal, out _kpiRepSub));

        AddCardSection(box, "Segurança no Cargo e Visibilidade (Harmony)", "Proteções de carreira e recursos de dificuldade do GoFoot 0.5.0.", card =>
        {
            AddToggleRow(
                card,
                "Imunidade Total a Demissão",
                "Impede demissão por queda de confiança, objetivos ou derrotas em clássicos.",
                () => ModConfig.Current.DismissalImmunity,
                v => ModConfig.Current.DismissalImmunity = v);

            AddToggleRow(
                card,
                "Revelar Talentos Ocultos (0.5.0)",
                "Exibe o valor numérico de TAL nos cards mesmo quando a dificuldade oculta talentos.",
                () => ModConfig.Current.RevealHiddenTalents,
                v => ModConfig.Current.RevealHiddenTalents = v);

            HBoxContainer row = CreateRow();
            card.AddChild(row);
            AddActionButton(row, "Confiança 100% + Apoio Máximo", () => ModActions.MaxBoardConfidence(), accent: true);
        });

        AddCardSection(box, "Reputação", "Ajuste imediato da reputação do clube e do técnico humano.", card =>
        {
            HBoxContainer teamRow = CreateRow();
            card.AddChild(teamRow);
            AddActionButton(teamRow, "Reputação Clube +10", () => ModActions.AdjustTeamReputation(10));
            AddActionButton(teamRow, "Reputação Clube = 100", () => ModActions.AdjustTeamReputation(0, exact: 100), accent: true);

            HBoxContainer coachRow = CreateRow();
            card.AddChild(coachRow);
            AddActionButton(coachRow, "Reputação Técnico +10", () => ModActions.AdjustCoachReputation(10.0));
            AddActionButton(coachRow, "Reputação Técnico = 100", () => ModActions.AdjustCoachReputation(0.0, exact: 100.0), accent: true);
        });

        return scroll;
    }

    private ScrollContainer BuildMatchPage()
    {
        VBoxContainer box = CreateScrollPage("Partida", out ScrollContainer scroll);

        HBoxContainer kpiRow = CreateRow();
        box.AddChild(kpiRow);
        kpiRow.AddChild(ModMenuTheme.CreateKpiCard("Placar", out _kpiMatchScoreVal, out _kpiMatchScoreSub));
        kpiRow.AddChild(ModMenuTheme.CreateKpiCard("Minuto / Estado", out _kpiMatchTimeVal, out _kpiMatchTimeSub));
        kpiRow.AddChild(ModMenuTheme.CreateKpiCard("Velocidade", out _kpiMatchSpeedVal, out _kpiMatchSpeedSub));

        AddCardSection(box, "Velocidade da Simulação", "Persistida entre partidas e aplicada automaticamente ao iniciar.", card =>
        {
            HBoxContainer row = CreateRow();
            card.AddChild(row);
            _speedButtons.Clear();
            AddSpeedButton(row, "1x", 1f);
            AddSpeedButton(row, "2x", 2f);
            AddSpeedButton(row, "4x", 4f);
            AddSpeedButton(row, "8x", 8f);
            AddSpeedButton(row, "12x", 12f);
        });

        AddCardSection(box, "Placar e Rodada Ao Vivo", "Gols do time humano exigem partida pausada (fora de lance 2D) para registrar autor e estatísticas.", card =>
        {
            HBoxContainer scoreRow = CreateRow();
            card.AddChild(scoreRow);
            AddActionButton(scoreRow, "Casa +1 Gol", () => OnPlusGoal(home: true), accent: true);
            AddActionButton(scoreRow, "Casa -1 Gol", () => ModActions.AdjustLiveScore(true, -1));
            AddActionButton(scoreRow, "Fora +1 Gol", () => OnPlusGoal(home: false), accent: true);
            AddActionButton(scoreRow, "Fora -1 Gol", () => ModActions.AdjustLiveScore(false, -1));

            BuildGoalPicker(card);

            HBoxContainer roundRow = CreateRow();
            card.AddChild(roundRow);
            AddActionButton(roundRow, "Finalizar Rodada Instantaneamente", () => ModActions.FinishCurrentRound(), danger: true);
        });

        AddCardSection(box, "Time Humano em Campo", "Efeito imediato nos atletas ativos na partida atual.", card =>
        {
            HBoxContainer row = CreateRow();
            card.AddChild(row);
            AddActionButton(row, "Energia 100%", () => ModActions.RestoreLiveEnergy(), accent: true);
            AddActionButton(row, "Buff +10 Atr", () => ModActions.BuffLiveTeam(10));
            AddActionButton(row, "Maximizar 99", () => ModActions.BuffLiveTeam(0, setToMax: true), danger: true);
            AddActionButton(row, "Limpar Cartões/Lesões", () => ModActions.ClearLiveCardsAndInjuries());
        });

        return scroll;
    }

    // ==================== LOOP E INPUT ====================

    private void OnProcessFrame()
    {
        if (_rootOverlay == null || !GodotObject.IsInstanceValid(_rootOverlay))
        {
            return;
        }

        if (_rootOverlay.Visible && ModContext.IsOnlineOrRemote())
        {
            SetVisible(false, immediate: true);
            ModContext.NotifyDanger("Mod Menu desativado automaticamente: sessão Online/Remota detectada.");
            return;
        }

        bool toggleDown = Input.IsKeyPressed(Key.F8) || Input.IsKeyPressed(Key.Insert)
                          || Input.IsPhysicalKeyPressed(Key.F8) || Input.IsPhysicalKeyPressed(Key.Insert);
        if (toggleDown && !_prevToggleKeyDown)
        {
            if (!_rootOverlay.Visible && ModContext.IsOnlineOrRemote())
            {
                ModContext.NotifyDanger("Mod Menu bloqueado em sessões Online/Multiplayer.");
            }
            else
            {
                SetVisible(!_rootOverlay.Visible);
            }
        }
        _prevToggleKeyDown = toggleDown;

        bool escDown = Input.IsKeyPressed(Key.Escape) || Input.IsPhysicalKeyPressed(Key.Escape);
        if (escDown && !_prevEscDown && _rootOverlay.Visible)
        {
            SetVisible(false);
        }
        _prevEscDown = escDown;

        if (_rootOverlay.Visible)
        {
            _refreshAccumulator += _tree?.Root?.GetProcessDeltaTime() ?? 0.016;
            if (_refreshAccumulator >= 0.45)
            {
                _refreshAccumulator = 0.0;
                RefreshLiveStats();
            }
        }
    }

    private void SetVisible(bool visible, bool immediate = false)
    {
        if (_rootOverlay == null || !GodotObject.IsInstanceValid(_rootOverlay))
        {
            return;
        }

        if (_animTween != null && GodotObject.IsInstanceValid(_animTween))
        {
            _animTween.Kill();
            _animTween = null;
        }

        if (visible)
        {
            ApplyResponsiveSize();
            SyncAllToggles();
            RefreshLiveStats();
            _rootOverlay.Visible = true;

            if (immediate || _mainPanel == null)
            {
                _rootOverlay.Modulate = Colors.White;
                if (_mainPanel != null)
                {
                    _mainPanel.Scale = Vector2.One;
                }
                return;
            }

            _rootOverlay.Modulate = new Color(1f, 1f, 1f, 0f);
            _mainPanel.Scale = new Vector2(0.97f, 0.97f);

            _animTween = _rootOverlay.CreateTween();
            _animTween.SetParallel(true);
            _animTween.SetEase(Tween.EaseType.Out);
            _animTween.SetTrans(Tween.TransitionType.Cubic);
            _animTween.TweenProperty(_rootOverlay, "modulate:a", 1.0f, 0.14);
            _animTween.TweenProperty(_mainPanel, "scale", Vector2.One, 0.14);
        }
        else
        {
            if (immediate || !_rootOverlay.Visible || _mainPanel == null)
            {
                _rootOverlay.Visible = false;
                _rootOverlay.Modulate = Colors.White;
                return;
            }

            _animTween = _rootOverlay.CreateTween();
            _animTween.SetParallel(true);
            _animTween.SetEase(Tween.EaseType.In);
            _animTween.SetTrans(Tween.TransitionType.Cubic);
            _animTween.TweenProperty(_rootOverlay, "modulate:a", 0.0f, 0.10);
            _animTween.TweenProperty(_mainPanel, "scale", new Vector2(0.97f, 0.97f), 0.10);
            _animTween.Finished += () =>
            {
                if (_rootOverlay != null && GodotObject.IsInstanceValid(_rootOverlay))
                {
                    _rootOverlay.Visible = false;
                    _rootOverlay.Modulate = Colors.White;
                }
            };
        }
    }

    private Vector2 GetViewportSize()
    {
        Vector2 vp = _tree?.Root?.GetVisibleRect().Size ?? new Vector2(1280f, 720f);
        if (vp.X < 100f || vp.Y < 100f)
        {
            vp = new Vector2(1280f, 720f);
        }
        return vp;
    }

    private void ApplyResponsiveSize()
    {
        if (_mainPanel == null || _rootOverlay == null)
        {
            return;
        }

        Vector2 vp = GetViewportSize();
        float maxW = Math.Max(640f, vp.X - 32f);
        float maxH = Math.Max(460f, vp.Y - 32f);
        float width = Math.Min(maxW, Math.Clamp(vp.X * 0.72f, 780f, 1060f));
        float height = Math.Min(maxH, Math.Clamp(vp.Y * 0.80f, 520f, 740f));

        _mainPanel.CustomMinimumSize = new Vector2(width, height);
        _mainPanel.PivotOffset = new Vector2(width * 0.5f, height * 0.5f);

        if (Math.Abs(vp.X - _lastViewportSize.X) > 24f || Math.Abs(vp.Y - _lastViewportSize.Y) > 24f)
        {
            _lastViewportSize = vp;
            _rootOverlay.Theme = ModMenuTheme.Build(new UiMetrics(vp));
        }
    }

    // ==================== REFRESH & KPIs ====================

    private void RefreshLiveStats()
    {
        SyncCurrencyLabels();
        UpdateNavBadges();

        bool online = ModContext.IsOnlineOrRemote();
        if (_modeBadgeLabel != null && _modePill != null)
        {
            _modeBadgeLabel.Text = online ? "ONLINE (BLOQUEADO)" : "SINGLE-PLAYER";
            Color fg = online ? ModMenuTheme.DangerRed : ModMenuTheme.Accent;
            Color bg = online ? ModMenuTheme.DangerSoft : ModMenuTheme.AccentSoft;
            _modeBadgeLabel.AddThemeColorOverride("font_color", fg);
            _modePill.AddThemeStyleboxOverride("panel", ModMenuTheme.CreateBox(bg, fg with { A = 0.65f }, 10, 8, 2, 1));
        }

        if (ModContext.TryGetHumanTeam(out SysDict save, out string teamId, out GDict team))
        {
            string teamName = TeamService.GetName(team, teamId);
            string date = ModContext.GetCurrentDate(save);
            long balance = FinanceService.GetBalance(team);
            long debt = ClubBankService.GetDebt(team);
            int capacity = StadiumService.AvailableCapacity(team);
            PitchView pitch = PitchService.Read(team, date);
            string pitchName = Loc.T(PitchService.Name(pitch.Condition));
            int teamRep = team.TryGetValue("reputacao", out Variant tr) ? tr.AsInt32() : 30;
            double confidence = team.TryGetValue("coach_confidence", out Variant cc) ? cc.AsDouble() : 80.0;

            GDict? coach = ModContext.GetHumanCoach(save);
            double coachRep = coach != null && coach.TryGetValue("reputacao", out Variant cr) ? cr.AsDouble() : 35.0;
            CoachSupportState boardState = CoachSupportService.GetBoardState(team);
            CoachSupportState fanState = CoachSupportService.GetFanState(team);

            if (_clubNameLabel != null)
            {
                _clubNameLabel.Text = teamName;
            }
            if (_clubMetaLabel != null)
            {
                _clubMetaLabel.Text = $"Data: {(string.IsNullOrEmpty(date) ? "-" : date)}  •  Caixa: {FinanceService.FormatShort(balance)}";
            }

            // KPIs Finanças
            SetKpi(_kpiBalanceVal, _kpiBalanceSub, FinanceService.FormatShort(balance), FinanceService.Format(balance),
                balance >= 0 ? ModMenuTheme.Accent : ModMenuTheme.DangerRed);
            SetKpi(_kpiDebtVal, _kpiDebtSub, debt > 0 ? FinanceService.FormatShort(debt) : "Sem dívida",
                debt > 0 ? FinanceService.Format(debt) : "Quitado",
                debt > 0 ? ModMenuTheme.WarningAmber : ModMenuTheme.Accent);
            SetKpi(_kpiStadiumVal, _kpiStadiumSub, $"{capacity:N0}", "lugares disponíveis", ModMenuTheme.TextPrimary);
            SetKpi(_kpiPitchVal, _kpiPitchSub, $"Nv. {pitch.Level}/{PitchService.MaxLevel}", pitchName, ModMenuTheme.TextPrimary);

            // KPIs Elenco
            (int total, int avgEnergy, int injured, int suspended) = ModActions.GetSquadHealthStats(save, team);
            SetKpi(_kpiSquadTotalVal, _kpiSquadTotalSub, $"{total} / {SquadCapacityService.MaximumPlayers}",
                total >= SquadCapacityService.MaximumPlayers ? "Elenco cheio" : $"{SquadCapacityService.MaximumPlayers - total} vaga(s) livre(s)",
                total >= SquadCapacityService.MaximumPlayers ? ModMenuTheme.WarningAmber : ModMenuTheme.TextPrimary);
            SetKpi(_kpiSquadEnergyVal, _kpiSquadEnergySub, $"{avgEnergy}%",
                avgEnergy >= 85 ? "Condição ótima" : "Abaixo do ideal",
                avgEnergy >= 85 ? ModMenuTheme.Accent : (avgEnergy >= 60 ? ModMenuTheme.WarningAmber : ModMenuTheme.DangerRed));
            SetKpi(_kpiSquadInjuredVal, _kpiSquadInjuredSub, injured.ToString(),
                injured == 0 ? "DM vazio" : "atleta(s) no DM",
                injured == 0 ? ModMenuTheme.Accent : ModMenuTheme.DangerRed);
            SetKpi(_kpiSquadSuspVal, _kpiSquadSuspSub, suspended.ToString(),
                suspended == 0 ? "Todos liberados" : "suspenso(s)",
                suspended == 0 ? ModMenuTheme.Accent : ModMenuTheme.WarningAmber);

            // KPIs Carreira
            SetKpi(_kpiConfidenceVal, _kpiConfidenceSub, $"{confidence:0.#}%",
                confidence >= 70 ? "Estável" : (confidence >= 35 ? "Atenção" : "Crítica"),
                confidence >= 70 ? ModMenuTheme.Accent : (confidence >= 35 ? ModMenuTheme.WarningAmber : ModMenuTheme.DangerRed));
            SetKpi(_kpiBoardVal, _kpiBoardSub, FormatSupportState(boardState), "Diretoria", SupportColor(boardState));
            SetKpi(_kpiFanVal, _kpiFanSub, FormatSupportState(fanState), "Torcida", SupportColor(fanState));
            SetKpi(_kpiRepVal, _kpiRepSub, $"{teamRep}/100", $"Técnico: {coachRep:0.#}/100", ModMenuTheme.InfoBlue);
        }
        else
        {
            if (_clubNameLabel != null)
            {
                _clubNameLabel.Text = "Nenhum clube humano carregado";
            }
            if (_clubMetaLabel != null)
            {
                _clubMetaLabel.Text = "Carregue ou inicie uma carreira single-player.";
            }

            SetKpi(_kpiBalanceVal, _kpiBalanceSub, "-", null, ModMenuTheme.TextMuted);
            SetKpi(_kpiDebtVal, _kpiDebtSub, "-", null, ModMenuTheme.TextMuted);
            SetKpi(_kpiStadiumVal, _kpiStadiumSub, "-", null, ModMenuTheme.TextMuted);
            SetKpi(_kpiPitchVal, _kpiPitchSub, "-", null, ModMenuTheme.TextMuted);

            SetKpi(_kpiSquadTotalVal, _kpiSquadTotalSub, "-", null, ModMenuTheme.TextMuted);
            SetKpi(_kpiSquadEnergyVal, _kpiSquadEnergySub, "-", null, ModMenuTheme.TextMuted);
            SetKpi(_kpiSquadInjuredVal, _kpiSquadInjuredSub, "-", null, ModMenuTheme.TextMuted);
            SetKpi(_kpiSquadSuspVal, _kpiSquadSuspSub, "-", null, ModMenuTheme.TextMuted);

            SetKpi(_kpiConfidenceVal, _kpiConfidenceSub, "-", null, ModMenuTheme.TextMuted);
            SetKpi(_kpiBoardVal, _kpiBoardSub, "-", null, ModMenuTheme.TextMuted);
            SetKpi(_kpiFanVal, _kpiFanSub, "-", null, ModMenuTheme.TextMuted);
            SetKpi(_kpiRepVal, _kpiRepSub, "-", null, ModMenuTheme.TextMuted);
        }

        // Partida voltou a rodar (ou acabou): fecha o seletor para não registrar autor desatualizado.
        if (_goalPickerBox != null && _goalPickerBox.Visible && !ModActions.CanAddAttributedGoal(_goalPickerHome, notify: false))
        {
            HideGoalPicker();
        }

        MatchSimulationController? ctrl = ModContext.GetActiveMatchController();
        MatchEngine.LiveMatch? match = ctrl?.PlayerMatch;
        float currentSpeed = ctrl != null ? ctrl.Speed : ModConfig.Current.MatchSpeedMultiplier;
        SyncSpeedButtons(currentSpeed);

        if (ctrl != null && match != null)
        {
            bool highlighting = ReferenceEquals(ctrl.HeldMatch, match) || ctrl.IsPausedFor(MatchPauseKind.Highlight);
            string stateText = match.Finished
                ? "Encerrada"
                : highlighting
                    ? "Lance 2D"
                    : ctrl.IsRemote
                        ? "Remoto"
                        : "Ao vivo";

            SetKpi(_kpiMatchScoreVal, _kpiMatchScoreSub,
                $"{match.HomeScore} x {match.AwayScore}",
                $"{match.HomeTeamName} vs {match.AwayTeamName}",
                ModMenuTheme.Accent);
            SetKpi(_kpiMatchTimeVal, _kpiMatchTimeSub,
                $"{match.CurrentMinute}'",
                stateText,
                highlighting ? ModMenuTheme.WarningAmber : ModMenuTheme.TextPrimary);
            SetKpi(_kpiMatchSpeedVal, _kpiMatchSpeedSub,
                $"{ctrl.Speed:0.#}x",
                $"Padrão: {ModConfig.Current.MatchSpeedMultiplier:0.#}x",
                ModMenuTheme.InfoBlue);
        }
        else
        {
            SetKpi(_kpiMatchScoreVal, _kpiMatchScoreSub, "Sem jogo", "Nenhuma partida ao vivo", ModMenuTheme.TextMuted);
            SetKpi(_kpiMatchTimeVal, _kpiMatchTimeSub, "-", "Aguardando rodada", ModMenuTheme.TextMuted);
            SetKpi(_kpiMatchSpeedVal, _kpiMatchSpeedSub,
                $"{ModConfig.Current.MatchSpeedMultiplier:0.#}x",
                "Velocidade configurada",
                ModMenuTheme.InfoBlue);
        }
    }

    private void UpdateNavBadges()
    {
        ModConfig cfg = ModConfig.Current;
        SetNavBadge(0, cfg.CountFinanceToggles());
        SetNavBadge(1, cfg.CountSquadToggles());
        SetNavBadge(2, cfg.CountMarketToggles());
        SetNavBadge(3, cfg.CountCareerToggles());

        if (_navItems.Count > 4)
        {
            MatchSimulationController? ctrl = ModContext.GetActiveMatchController();
            bool live = ctrl != null && ctrl.PlayerMatch != null && !ctrl.PlayerMatch.Finished;
            Label matchBadge = _navItems[4].BadgeLabel;
            matchBadge.Text = live ? "AO VIVO" : string.Empty;
            matchBadge.AddThemeColorOverride("font_color", ModMenuTheme.Accent);
        }

        if (_activeCountLabel != null)
        {
            int total = cfg.CountAllActiveToggles();
            _activeCountLabel.Text = total switch
            {
                0 => "Nenhum patch ativo",
                1 => "1 patch ativo",
                _ => $"{total} patches ativos"
            };
            _activeCountLabel.AddThemeColorOverride("font_color", total > 0 ? ModMenuTheme.Accent : ModMenuTheme.TextMuted);
        }
    }

    private void SetNavBadge(int index, int count)
    {
        if (index < 0 || index >= _navItems.Count)
        {
            return;
        }
        Label badge = _navItems[index].BadgeLabel;
        badge.Text = count > 0 ? count.ToString() : string.Empty;
        badge.AddThemeColorOverride("font_color", ModMenuTheme.Accent);
    }

    private static void SetKpi(Label? valueLbl, Label? subLbl, string value, string? sub, Color valueColor)
    {
        if (valueLbl != null)
        {
            valueLbl.Text = value;
            valueLbl.AddThemeColorOverride("font_color", valueColor);
        }
        if (subLbl != null)
        {
            bool hasSub = !string.IsNullOrEmpty(sub);
            subLbl.Visible = hasSub;
            if (hasSub)
            {
                subLbl.Text = sub!;
            }
        }
    }

    private static Color SupportColor(CoachSupportState state) => state switch
    {
        CoachSupportState.Backing => ModMenuTheme.Accent,
        CoachSupportState.Pressure => ModMenuTheme.DangerRed,
        _ => ModMenuTheme.TextPrimary
    };

    // ==================== GOL COM AUTOR ====================

    private void BuildGoalPicker(VBoxContainer card)
    {
        _goalPickerBox = new PanelContainer { Visible = false };
        _goalPickerBox.AddThemeStyleboxOverride("panel", ModMenuTheme.CreatePanelStyle(ModMenuTheme.BgSurfaceAlt, ModMenuTheme.Accent, 8, 10, 1));
        card.AddChild(_goalPickerBox);

        var inner = new VBoxContainer();
        inner.AddThemeConstantOverride("separation", 8);
        _goalPickerBox.AddChild(inner);

        _goalPickerTitle = ModMenuTheme.CreateSectionTitle("Autor do gol");
        inner.AddChild(_goalPickerTitle);

        HBoxContainer scorerRow = CreateRow();
        inner.AddChild(scorerRow);
        scorerRow.AddChild(new Label { Text = "Autor:", CustomMinimumSize = new Vector2(90, 0), AutowrapMode = TextServer.AutowrapMode.Off });
        _goalScorerOption = new OptionButton { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        _goalScorerOption.ItemSelected += _ => RebuildAssistOptions();
        scorerRow.AddChild(_goalScorerOption);

        HBoxContainer assistRow = CreateRow();
        inner.AddChild(assistRow);
        assistRow.AddChild(new Label { Text = "Assistência:", CustomMinimumSize = new Vector2(90, 0), AutowrapMode = TextServer.AutowrapMode.Off });
        _goalAssistOption = new OptionButton { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        assistRow.AddChild(_goalAssistOption);

        HBoxContainer actionRow = CreateRow();
        inner.AddChild(actionRow);
        AddActionButton(actionRow, "Confirmar Gol", ConfirmGoalPicker, accent: true);
        AddActionButton(actionRow, "Cancelar", HideGoalPicker);
    }

    private void OnPlusGoal(bool home)
    {
        MatchEngine.LiveMatch? match = ModContext.GetActivePlayerMatch();
        if (match == null || !ModActions.IsHumanSide(match, home))
        {
            HideGoalPicker();
            ModActions.AdjustLiveScore(home, 1);
            return;
        }

        if (!ModActions.CanAddAttributedGoal(home))
        {
            HideGoalPicker();
            return;
        }

        OpenGoalPicker(home, match);
    }

    private void OpenGoalPicker(bool home, MatchEngine.LiveMatch match)
    {
        if (_goalPickerBox == null || _goalScorerOption == null)
        {
            return;
        }

        List<MatchEngine.MatchPlayer> players = ModActions.GetActiveSidePlayers(home);
        if (players.Count == 0)
        {
            ModContext.NotifyWarning("Nenhum jogador ativo em campo para marcar o gol.");
            return;
        }

        _goalPickerHome = home;
        _goalScorerIds.Clear();
        _goalScorerOption.Clear();

        players.Sort((a, b) => ScorerSortKey(a).CompareTo(ScorerSortKey(b)));
        foreach (MatchEngine.MatchPlayer p in players)
        {
            _goalScorerOption.AddItem(FormatPlayer(p));
            _goalScorerIds.Add(p.Id);
        }
        _goalScorerOption.Select(0);
        RebuildAssistOptions();

        if (_goalPickerTitle != null)
        {
            string teamName = home ? match.HomeTeamName : match.AwayTeamName;
            _goalPickerTitle.Text = $"Gol de {teamName} — minuto {match.ClockMinute}'";
        }
        _goalPickerBox.Visible = true;
    }

    private void RebuildAssistOptions()
    {
        if (_goalAssistOption == null || _goalScorerOption == null)
        {
            return;
        }

        string? scorerId = SelectedScorerId();
        _goalAssistIds.Clear();
        _goalAssistOption.Clear();
        _goalAssistOption.AddItem("Sem assistência");
        _goalAssistIds.Add(null);

        List<MatchEngine.MatchPlayer> players = ModActions.GetActiveSidePlayers(_goalPickerHome);
        players.Sort((a, b) => ScorerSortKey(a).CompareTo(ScorerSortKey(b)));
        foreach (MatchEngine.MatchPlayer p in players)
        {
            if (p.Id == scorerId)
            {
                continue;
            }
            _goalAssistOption.AddItem(FormatPlayer(p));
            _goalAssistIds.Add(p.Id);
        }
        _goalAssistOption.Select(0);
    }

    private void ConfirmGoalPicker()
    {
        string? scorerId = SelectedScorerId();
        if (scorerId == null)
        {
            ModContext.NotifyWarning("Selecione o autor do gol.");
            return;
        }

        int assistIndex = _goalAssistOption?.Selected ?? 0;
        string? assistId = assistIndex >= 0 && assistIndex < _goalAssistIds.Count ? _goalAssistIds[assistIndex] : null;

        if (ModActions.AddAttributedGoal(_goalPickerHome, scorerId, assistId))
        {
            HideGoalPicker();
        }
    }

    private void HideGoalPicker()
    {
        if (_goalPickerBox != null)
        {
            _goalPickerBox.Visible = false;
        }
    }

    private string? SelectedScorerId()
    {
        int index = _goalScorerOption?.Selected ?? -1;
        return index >= 0 && index < _goalScorerIds.Count ? _goalScorerIds[index] : null;
    }

    private static int ScorerSortKey(MatchEngine.MatchPlayer p)
    {
        if (p.IsGoalkeeper)
        {
            return 3;
        }
        string pos = (p.Position ?? string.Empty).ToUpperInvariant();
        return pos switch
        {
            "CA" or "A" or "ATA" or "P" or "PE" or "PD" => 0,
            "M" or "V" => 1,
            "L" or "LE" or "LD" or "Z" => 2,
            _ => 1
        };
    }

    private static string FormatPlayer(MatchEngine.MatchPlayer p)
    {
        string pos = string.IsNullOrEmpty(p.Position) ? "-" : p.Position;
        string goals = p.GoalsScored > 0 ? $"  •  {p.GoalsScored} gol(s)" : string.Empty;
        return $"[{pos}] {p.Name}{goals}";
    }

    private static string FormatSupportState(CoachSupportState state) => state switch
    {
        CoachSupportState.Backing => "Apoio",
        CoachSupportState.Pressure => "Pressão",
        _ => "Neutro"
    };

    // ==================== BUSCA DE MERCADO ====================

    private void RunPlayerSearch()
    {
        if (_searchResultsBox == null)
        {
            return;
        }

        foreach (Node child in _searchResultsBox.GetChildren())
        {
            child.QueueFree();
        }

        if (!ModContext.CanUseMod())
        {
            _searchResultsBox.AddChild(ModMenuTheme.CreateInfoLabel("Busca bloqueada em sessão Online/Remota."));
            return;
        }

        string query = _searchInput?.Text ?? string.Empty;
        int posIdx = _searchPosFilter?.Selected ?? 0;
        string posFilter = posIdx >= 0 && posIdx < PositionFilters.Length ? PositionFilters[posIdx].Code : "ALL";
        int ovrIdx = _searchMinOvrFilter?.Selected ?? 0;
        int minOvr = ovrIdx >= 0 && ovrIdx < MinOverFilters.Length ? MinOverFilters[ovrIdx].MinOvr : 0;

        List<PlayerSearchEntry> entries = ModActions.SearchPlayers(query, posFilter, minOvr, maxResults: 30);
        if (entries.Count == 0)
        {
            _searchResultsBox.AddChild(ModMenuTheme.CreateInfoLabel("Nenhum jogador encontrado com esse filtro."));
            return;
        }

        foreach (PlayerSearchEntry entry in entries)
        {
            var itemCard = new PanelContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            itemCard.AddThemeStyleboxOverride("panel", ModMenuTheme.CreateBox(ModMenuTheme.BgSurfaceAlt, ModMenuTheme.BorderSubtle, 6, 10, 7, 1));

            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 8);
            itemCard.AddChild(row);

            PanelContainer posPill = ModMenuTheme.CreatePillBadge(entry.Position, ModMenuTheme.InfoBlue, ModMenuTheme.BgSurface, out _);
            row.AddChild(posPill);

            var infoCol = new VBoxContainer
            {
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
            };
            infoCol.AddThemeConstantOverride("separation", 1);
            row.AddChild(infoCol);

            var nameLbl = new Label
            {
                Text = entry.PlayerName,
                AutowrapMode = TextServer.AutowrapMode.Off,
                ClipText = true,
                TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis
            };
            ModMenuTheme.ApplyBold(nameLbl, fontSize: 13, color: ModMenuTheme.TextPrimary);
            infoCol.AddChild(nameLbl);

            string valueStr = entry.MarketValue > 0 ? $"  •  Valor: {FinanceService.FormatShort(entry.MarketValue)}" : string.Empty;
            var metaLbl = new Label
            {
                Text = $"{entry.TeamName}  •  {entry.Age}a{valueStr}",
                AutowrapMode = TextServer.AutowrapMode.Off,
                ClipText = true,
                TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis
            };
            metaLbl.AddThemeFontSizeOverride("font_size", 11);
            metaLbl.AddThemeColorOverride("font_color", ModMenuTheme.TextMuted);
            infoCol.AddChild(metaLbl);

            PanelContainer ovrPill = ModMenuTheme.CreatePillBadge($"OVR {entry.Over}", ModMenuTheme.Accent, ModMenuTheme.AccentSoft, out _);
            row.AddChild(ovrPill);

            PanelContainer talPill = ModMenuTheme.CreatePillBadge($"TAL {entry.Talent}", ModMenuTheme.TextPrimary, ModMenuTheme.BgSurface, out _);
            row.AddChild(talPill);

            PlayerSearchEntry captured = entry;
            var signBtn = new Button
            {
                Text = "Contratar",
                MouseDefaultCursorShape = Control.CursorShape.PointingHand
            };
            ModMenuTheme.ApplyAccentButton(signBtn);
            signBtn.Pressed += () =>
            {
                if (ModActions.SignPlayerFree(captured.TeamId, captured.PlayerKey))
                {
                    signBtn.Disabled = true;
                    signBtn.Text = "Contratado";
                    RefreshLiveStats();
                }
            };
            row.AddChild(signBtn);

            _searchResultsBox.AddChild(itemCard);
        }
    }

    private void OnStatusMessage(string message, bool isError)
    {
        if (_footerStatusLabel == null || !GodotObject.IsInstanceValid(_footerStatusLabel))
        {
            return;
        }
        _footerStatusLabel.Text = message;
        _footerStatusLabel.AddThemeColorOverride("font_color", isError ? ModMenuTheme.WarningAmber : ModMenuTheme.Accent);
    }

    // ==================== HELPERS DE CONSTRUÇÃO ====================

    private static VBoxContainer CreateScrollPage(string title, out ScrollContainer scroll)
    {
        scroll = new ScrollContainer
        {
            Name = title,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
        };
        var content = new VBoxContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
        };
        content.AddThemeConstantOverride("separation", 10);
        scroll.AddChild(content);
        return content;
    }

    private static void AddCardSection(VBoxContainer parent, string sectionTitle, string? subtitle, Action<VBoxContainer> build)
    {
        PanelContainer card = ModMenuTheme.CreateCard();
        parent.AddChild(card);

        var inner = new VBoxContainer();
        inner.AddThemeConstantOverride("separation", 9);
        card.AddChild(inner);

        inner.AddChild(ModMenuTheme.CreateSectionHeader(sectionTitle, subtitle));
        build(inner);
    }

    private static HBoxContainer CreateRow()
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 8);
        return row;
    }

    private void AddMoneyButton(HBoxContainer row, string suffix, long displayAmount, bool softAccent = false)
    {
        Button btn = AddActionButton(
            row,
            $"+{FormatCurrencyPrefix(MoneyFormatter.Current)}{suffix}",
            () => ModActions.AddMoney(displayAmount),
            accent: !softAccent);
        if (softAccent)
        {
            ModMenuTheme.ApplySoftAccentButton(btn);
        }
        _moneyButtons.Add((btn, suffix));
    }

    private void AddSpeedButton(HBoxContainer row, string label, float speed)
    {
        Button btn = AddActionButton(row, label, () => ModActions.SetMatchSpeed(speed));
        _speedButtons.Add((btn, speed));
    }

    private void SyncSpeedButtons(float activeSpeed)
    {
        if (Math.Abs(_lastHighlightedSpeed - activeSpeed) < 0.01f)
        {
            return;
        }
        _lastHighlightedSpeed = activeSpeed;

        foreach ((Button btn, float spd) in _speedButtons)
        {
            if (!GodotObject.IsInstanceValid(btn))
            {
                continue;
            }
            if (Math.Abs(spd - activeSpeed) < 0.05f)
            {
                ModMenuTheme.ApplySoftAccentButton(btn);
            }
            else
            {
                ClearButtonOverrides(btn);
            }
        }
    }

    private static void ClearButtonOverrides(Button btn)
    {
        btn.RemoveThemeStyleboxOverride("normal");
        btn.RemoveThemeStyleboxOverride("hover");
        btn.RemoveThemeStyleboxOverride("pressed");
        btn.RemoveThemeStyleboxOverride("focus");
        btn.RemoveThemeColorOverride("font_color");
        btn.RemoveThemeColorOverride("font_hover_color");
        btn.RemoveThemeColorOverride("font_pressed_color");
    }

    private void SyncCurrencyLabels()
    {
        FinanceCurrency current = MoneyFormatter.Current;
        if (_lastRenderedCurrency == current)
        {
            return;
        }
        _lastRenderedCurrency = current;
        string prefix = FormatCurrencyPrefix(current);
        foreach ((Button btn, string suffix) in _moneyButtons)
        {
            if (GodotObject.IsInstanceValid(btn))
            {
                btn.Text = $"+{prefix}{suffix}";
            }
        }
    }

    private static string FormatCurrencyPrefix(FinanceCurrency currency)
    {
        return currency == FinanceCurrency.Real ? "R$ " : "€";
    }

    private Button AddActionButton(
        HBoxContainer row,
        string text,
        Action action,
        bool accent = false,
        bool danger = false,
        bool expand = true)
    {
        var btn = new Button
        {
            Text = text,
            MouseDefaultCursorShape = Control.CursorShape.PointingHand
        };
        if (expand)
        {
            btn.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        }
        if (accent)
        {
            ModMenuTheme.ApplyAccentButton(btn);
        }
        else if (danger)
        {
            ModMenuTheme.ApplyDangerButton(btn);
        }

        btn.Pressed += () =>
        {
            action();
            RefreshLiveStats();
        };
        row.AddChild(btn);
        return btn;
    }

    private void AddToggleRow(
        VBoxContainer parent,
        string title,
        string description,
        Func<bool> getter,
        Action<bool> setter)
    {
        var rowCard = new PanelContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            MouseDefaultCursorShape = Control.CursorShape.PointingHand
        };

        var row = new HBoxContainer
        {
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        row.AddThemeConstantOverride("separation", 12);
        rowCard.AddChild(row);

        var textCol = new VBoxContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        textCol.AddThemeConstantOverride("separation", 2);
        row.AddChild(textCol);

        var titleLbl = new Label
        {
            Text = title,
            AutowrapMode = TextServer.AutowrapMode.Off,
            ClipText = true,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        ModMenuTheme.ApplyBold(titleLbl, fontSize: 13, color: ModMenuTheme.TextPrimary);
        textCol.AddChild(titleLbl);

        var descLbl = new Label
        {
            Text = description,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        descLbl.AddThemeFontSizeOverride("font_size", 11);
        descLbl.AddThemeColorOverride("font_color", ModMenuTheme.TextMuted);
        textCol.AddChild(descLbl);

        var stateBtn = new Button
        {
            CustomMinimumSize = new Vector2(88, 30),
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
            MouseDefaultCursorShape = Control.CursorShape.PointingHand
        };
        row.AddChild(stateBtn);

        void ApplyVisual(bool active)
        {
            if (active)
            {
                rowCard.AddThemeStyleboxOverride("panel", ModMenuTheme.CreateBox(ModMenuTheme.AccentSoft, ModMenuTheme.Accent, 7, 10, 8, 1));
                stateBtn.Text = "ATIVADO";
                ModMenuTheme.ApplyAccentButton(stateBtn);
            }
            else
            {
                rowCard.AddThemeStyleboxOverride("panel", ModMenuTheme.CreateBox(ModMenuTheme.BgSurfaceAlt with { A = 0.55f }, ModMenuTheme.BorderSubtle, 7, 10, 8, 1));
                stateBtn.Text = "OFF";
                ClearButtonOverrides(stateBtn);
                stateBtn.AddThemeStyleboxOverride("normal", ModMenuTheme.CreateBox(ModMenuTheme.BgSurface, ModMenuTheme.BorderSubtle, 6, 10, 5, 1));
                stateBtn.AddThemeStyleboxOverride("hover", ModMenuTheme.CreateBox(ModMenuTheme.BgSurfaceAlt, ModMenuTheme.Accent, 6, 10, 5, 1));
                stateBtn.AddThemeColorOverride("font_color", ModMenuTheme.TextMuted);
            }
        }

        void Toggle()
        {
            if (_suppressToggleEvents)
            {
                return;
            }
            bool next = !getter();
            setter(next);
            ModConfig.Save();
            ApplyVisual(next);
            UpdateNavBadges();
            ModContext.NotifySuccess($"{title}: {(next ? "ATIVADO" : "desativado")}");
        }

        stateBtn.Pressed += Toggle;
        rowCard.GuiInput += evt =>
        {
            if (evt is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left })
            {
                Toggle();
            }
        };

        _syncToggleCallbacks.Add(() => ApplyVisual(getter()));
        ApplyVisual(getter());
        parent.AddChild(rowCard);
    }

    private void SyncAllToggles()
    {
        _suppressToggleEvents = true;
        try
        {
            foreach (Action sync in _syncToggleCallbacks)
            {
                sync();
            }
        }
        finally
        {
            _suppressToggleEvents = false;
        }
        UpdateNavBadges();
    }
}
