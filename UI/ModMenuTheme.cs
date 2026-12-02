using System;
using Godot;

namespace GoFootModMenu.UI;

internal static class ModMenuTheme
{
    public static Color BgRoot => TryUiColor(() => UiTheme.Background, new Color(0.06f, 0.09f, 0.16f, 0.97f), 0.97f);
    public static Color BgSidebar => BgRoot.Darkened(0.20f) with { A = 0.99f };
    public static Color BgSurface => TryUiColor(() => UiTheme.Surface, new Color(0.11f, 0.15f, 0.23f, 0.98f), 0.98f);
    public static Color BgSurfaceAlt => TryUiColor(() => UiTheme.SurfaceAlt, new Color(0.15f, 0.21f, 0.30f, 1.0f), 1.0f);
    public static Color BgInput => BgRoot.Darkened(0.10f) with { A = 1.0f };
    public static Color BorderSubtle => TryUiColor(() => UiTheme.Border, new Color(0.24f, 0.32f, 0.44f, 0.92f));

    public static Color Accent => TryUiColor(() => UiTheme.Positive, new Color(0.06f, 0.72f, 0.51f, 1.0f));
    public static Color AccentHover => Accent.Lightened(0.12f);
    public static Color AccentSoft => BgSurface.Lerp(Accent, 0.16f) with { A = 1.0f };
    public static Color AccentSoftHover => BgSurface.Lerp(Accent, 0.25f) with { A = 1.0f };

    public static Color InfoBlue => TryUiColor(() => UiTheme.Info, new Color(0.22f, 0.65f, 0.95f, 1.0f));
    public static Color WarningAmber => TryUiColor(() => UiTheme.Warning, new Color(0.96f, 0.62f, 0.04f, 1.0f));
    public static Color WarningSoft => BgSurface.Lerp(WarningAmber, 0.16f) with { A = 1.0f };

    public static Color DangerRed => TryUiColor(() => UiTheme.Negative, new Color(0.86f, 0.24f, 0.24f, 1.0f));
    public static Color DangerHover => DangerRed.Lightened(0.12f);
    public static Color DangerSoft => BgSurface.Lerp(DangerRed, 0.18f) with { A = 1.0f };

    public static Color TextPrimary => TryUiColor(() => UiTheme.Text, new Color(0.95f, 0.97f, 0.99f, 1.0f));
    public static Color TextMuted => TryUiColor(() => UiTheme.Muted, new Color(0.64f, 0.71f, 0.82f, 1.0f));
    public static Color TextDisabled => TryUiColor(() => UiTheme.Disabled, new Color(0.42f, 0.49f, 0.60f, 1.0f));

    public static Font? TextFont => TryUiFont(() => UiTheme.TextFont);
    public static Font? BoldFont => TryUiFont(() => UiTheme.BoldFont);

    public static Theme Build(UiMetrics metrics)
    {
        var theme = new Theme();

        Font? textFont = TextFont;
        if (textFont != null)
        {
            theme.DefaultFont = textFont;
        }
        theme.DefaultFontSize = metrics.FontBody;

        theme.SetColor("font_color", "Label", TextPrimary);
        theme.SetColor("font_color", "Button", TextPrimary);
        theme.SetColor("font_hover_color", "Button", Colors.White);
        theme.SetColor("font_pressed_color", "Button", Colors.White);
        theme.SetColor("font_hover_pressed_color", "Button", Colors.White);
        theme.SetColor("font_focus_color", "Button", Colors.White);
        theme.SetColor("font_disabled_color", "Button", TextDisabled);

        theme.SetColor("font_color", "OptionButton", TextPrimary);
        theme.SetColor("font_hover_color", "OptionButton", Colors.White);
        theme.SetColor("font_pressed_color", "OptionButton", Colors.White);
        theme.SetColor("font_focus_color", "OptionButton", Colors.White);

        theme.SetColor("font_color", "PopupMenu", TextPrimary);
        theme.SetColor("font_hover_color", "PopupMenu", Colors.White);
        theme.SetColor("font_disabled_color", "PopupMenu", TextDisabled);

        theme.SetColor("font_color", "LineEdit", TextPrimary);
        theme.SetColor("font_placeholder_color", "LineEdit", TextMuted);

        theme.SetFontSize("font_size", "Label", metrics.FontBody);
        theme.SetFontSize("font_size", "Button", metrics.FontButton);
        theme.SetFontSize("font_size", "OptionButton", metrics.FontSm);
        theme.SetFontSize("font_size", "PopupMenu", metrics.FontSm);
        theme.SetFontSize("font_size", "LineEdit", metrics.FontBody);

        theme.SetStylebox("panel", "PanelContainer", CreatePanelStyle(BgRoot, BorderSubtle, 12, 0, 1));

        theme.SetStylebox("normal", "Button", CreateBox(BgSurfaceAlt, BorderSubtle, 6, 12, 7, 1));
        theme.SetStylebox("hover", "Button", CreateBox(BgSurfaceAlt.Lightened(0.08f), Accent, 6, 12, 7, 1));
        theme.SetStylebox("pressed", "Button", CreateBox(AccentSoft, Accent, 6, 12, 7, 1));
        theme.SetStylebox("hover_pressed", "Button", CreateBox(AccentSoftHover, AccentHover, 6, 12, 7, 1));
        theme.SetStylebox("focus", "Button", CreateBox(BgSurfaceAlt, Accent, 6, 12, 7, 1));
        theme.SetStylebox("disabled", "Button", CreateBox(BgSurface, BorderSubtle with { A = 0.45f }, 6, 12, 7, 1));

        theme.SetStylebox("normal", "OptionButton", CreateBox(BgInput, BorderSubtle, 6, 10, 6, 1));
        theme.SetStylebox("hover", "OptionButton", CreateBox(BgSurfaceAlt, Accent, 6, 10, 6, 1));
        theme.SetStylebox("pressed", "OptionButton", CreateBox(BgSurfaceAlt, Accent, 6, 10, 6, 1));
        theme.SetStylebox("focus", "OptionButton", CreateBox(BgInput, Accent, 6, 10, 6, 1));

        theme.SetStylebox("panel", "PopupMenu", CreatePanelStyle(BgSurface, BorderSubtle, 8, 6, 1));
        theme.SetStylebox("hover", "PopupMenu", CreateBox(AccentSoftHover, Accent, 5, 8, 5, 1));
        theme.SetStylebox("separator", "PopupMenu", new StyleBoxLine { Color = BorderSubtle, Thickness = 1 });

        theme.SetStylebox("normal", "LineEdit", CreateBox(BgInput, BorderSubtle, 6, 10, 7, 1));
        theme.SetStylebox("focus", "LineEdit", CreateBox(BgInput, Accent, 6, 10, 7, 1));

        theme.SetStylebox("separator", "HSeparator", new StyleBoxLine { Color = BorderSubtle with { A = 0.55f }, Thickness = 1 });

        var scrollTrack = CreateBox(BgInput with { A = 0.5f }, Colors.Transparent, 4, 3, 2, 0);
        scrollTrack.ContentMarginLeft = 4;
        scrollTrack.ContentMarginRight = 4;
        theme.SetStylebox("scroll", "VScrollBar", scrollTrack);
        theme.SetStylebox("grabber", "VScrollBar", CreateBox(BorderSubtle, Colors.Transparent, 4, 2, 2, 0));
        theme.SetStylebox("grabber_highlight", "VScrollBar", CreateBox(TextMuted, Colors.Transparent, 4, 2, 2, 0));
        theme.SetStylebox("grabber_pressed", "VScrollBar", CreateBox(Accent, Colors.Transparent, 4, 2, 2, 0));

        return theme;
    }

    public static StyleBoxFlat CreatePanelStyle(Color bg, Color border, int radius, float margin, int borderWidth)
    {
        var box = new StyleBoxFlat
        {
            BgColor = bg,
            BorderColor = border
        };
        box.SetCornerRadiusAll(radius);
        box.SetBorderWidthAll(borderWidth);
        box.SetContentMarginAll(margin);
        return box;
    }

    public static StyleBoxFlat CreateBox(Color bg, Color border, int radius, float marginH, float marginV, int borderWidth)
    {
        var box = new StyleBoxFlat
        {
            BgColor = bg,
            BorderColor = border,
            ContentMarginLeft = marginH,
            ContentMarginRight = marginH,
            ContentMarginTop = marginV,
            ContentMarginBottom = marginV
        };
        box.SetCornerRadiusAll(radius);
        box.SetBorderWidthAll(borderWidth);
        return box;
    }

    public static void ApplyBold(Control control, int? fontSize = null, Color? color = null)
    {
        Font? bold = BoldFont;
        if (bold != null)
        {
            control.AddThemeFontOverride("font", bold);
        }
        if (fontSize.HasValue)
        {
            control.AddThemeFontSizeOverride("font_size", fontSize.Value);
        }
        if (color.HasValue)
        {
            control.AddThemeColorOverride("font_color", color.Value);
        }
    }

    public static void ApplyAccentButton(Button btn)
    {
        Color bg = Accent.Darkened(0.24f);
        Color text = TryReadableText(bg);
        btn.AddThemeStyleboxOverride("normal", CreateBox(bg, Accent, 6, 12, 7, 1));
        btn.AddThemeStyleboxOverride("hover", CreateBox(Accent.Darkened(0.08f), AccentHover, 6, 12, 7, 1));
        btn.AddThemeStyleboxOverride("pressed", CreateBox(Accent, Colors.White, 6, 12, 7, 1));
        btn.AddThemeStyleboxOverride("focus", CreateBox(bg, AccentHover, 6, 12, 7, 1));
        btn.AddThemeColorOverride("font_color", text);
        btn.AddThemeColorOverride("font_hover_color", Colors.White);
        btn.AddThemeColorOverride("font_pressed_color", Colors.White);
    }

    public static void ApplySoftAccentButton(Button btn)
    {
        btn.AddThemeStyleboxOverride("normal", CreateBox(AccentSoft, Accent, 6, 10, 6, 1));
        btn.AddThemeStyleboxOverride("hover", CreateBox(AccentSoftHover, AccentHover, 6, 10, 6, 1));
        btn.AddThemeStyleboxOverride("pressed", CreateBox(Accent.Darkened(0.2f), Colors.White, 6, 10, 6, 1));
        btn.AddThemeStyleboxOverride("focus", CreateBox(AccentSoft, AccentHover, 6, 10, 6, 1));
        btn.AddThemeColorOverride("font_color", TextPrimary);
        btn.AddThemeColorOverride("font_hover_color", Colors.White);
    }

    public static void ApplyDangerButton(Button btn)
    {
        Color bg = DangerSoft;
        btn.AddThemeStyleboxOverride("normal", CreateBox(bg, DangerRed, 6, 12, 7, 1));
        btn.AddThemeStyleboxOverride("hover", CreateBox(DangerRed.Darkened(0.15f), DangerHover, 6, 12, 7, 1));
        btn.AddThemeStyleboxOverride("pressed", CreateBox(DangerRed, Colors.White, 6, 12, 7, 1));
        btn.AddThemeStyleboxOverride("focus", CreateBox(bg, DangerHover, 6, 12, 7, 1));
        btn.AddThemeColorOverride("font_color", TextPrimary);
        btn.AddThemeColorOverride("font_hover_color", Colors.White);
        btn.AddThemeColorOverride("font_pressed_color", Colors.White);
    }

    public static void ApplyGhostButton(Button btn)
    {
        btn.AddThemeStyleboxOverride("normal", CreateBox(Colors.Transparent, BorderSubtle with { A = 0.6f }, 6, 8, 5, 1));
        btn.AddThemeStyleboxOverride("hover", CreateBox(BgSurfaceAlt, DangerRed, 6, 8, 5, 1));
        btn.AddThemeStyleboxOverride("pressed", CreateBox(DangerSoft, DangerRed, 6, 8, 5, 1));
        btn.AddThemeColorOverride("font_color", TextMuted);
        btn.AddThemeColorOverride("font_hover_color", Colors.White);
    }

    public static void ApplyNavButton(Button btn, bool selected)
    {
        StyleBoxFlat CreateNavStyle(Color bg, Color border, int leftBorder)
        {
            var box = CreateBox(bg, border, 6, 10, 8, 0);
            box.BorderWidthLeft = leftBorder;
            box.BorderColor = border;
            return box;
        }

        btn.Alignment = HorizontalAlignment.Left;
        btn.MouseDefaultCursorShape = Control.CursorShape.PointingHand;

        if (selected)
        {
            btn.AddThemeStyleboxOverride("normal", CreateNavStyle(AccentSoft, Accent, 3));
            btn.AddThemeStyleboxOverride("hover", CreateNavStyle(AccentSoftHover, AccentHover, 3));
            btn.AddThemeStyleboxOverride("pressed", CreateNavStyle(AccentSoftHover, AccentHover, 3));
            btn.AddThemeStyleboxOverride("focus", CreateNavStyle(AccentSoft, Accent, 3));
            ApplyBold(btn, color: TextPrimary);
        }
        else
        {
            btn.AddThemeStyleboxOverride("normal", CreateNavStyle(Colors.Transparent, Colors.Transparent, 0));
            btn.AddThemeStyleboxOverride("hover", CreateNavStyle(BgSurfaceAlt with { A = 0.65f }, BorderSubtle, 0));
            btn.AddThemeStyleboxOverride("pressed", CreateNavStyle(BgSurfaceAlt, Accent, 0));
            btn.AddThemeStyleboxOverride("focus", CreateNavStyle(BgSurfaceAlt with { A = 0.65f }, BorderSubtle, 0));
            Font? textFont = TextFont;
            if (textFont != null)
            {
                btn.AddThemeFontOverride("font", textFont);
            }
            btn.AddThemeColorOverride("font_color", TextMuted);
            btn.AddThemeColorOverride("font_hover_color", TextPrimary);
        }
    }

    public static PanelContainer CreateCard(bool alt = false)
    {
        var card = new PanelContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
        };
        card.AddThemeStyleboxOverride("panel", CreatePanelStyle(alt ? BgSurfaceAlt : BgSurface, BorderSubtle, 8, 12, 1));
        return card;
    }

    public static PanelContainer CreateKpiCard(string title, out Label valueLabel, out Label subLabel)
    {
        var card = new PanelContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
        };
        card.AddThemeStyleboxOverride("panel", CreateBox(BgSurface, BorderSubtle, 8, 12, 9, 1));

        var col = new VBoxContainer();
        col.AddThemeConstantOverride("separation", 2);
        card.AddChild(col);

        var titleLbl = new Label
        {
            Text = title.ToUpperInvariant(),
            AutowrapMode = TextServer.AutowrapMode.Off,
            ClipText = true,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis
        };
        titleLbl.AddThemeFontSizeOverride("font_size", 11);
        titleLbl.AddThemeColorOverride("font_color", TextMuted);
        col.AddChild(titleLbl);

        valueLabel = new Label
        {
            Text = "-",
            AutowrapMode = TextServer.AutowrapMode.Off,
            ClipText = true,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis
        };
        ApplyBold(valueLabel, fontSize: 15, color: TextPrimary);
        col.AddChild(valueLabel);

        subLabel = new Label
        {
            Text = string.Empty,
            AutowrapMode = TextServer.AutowrapMode.Off,
            ClipText = true,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
            Visible = false
        };
        subLabel.AddThemeFontSizeOverride("font_size", 11);
        subLabel.AddThemeColorOverride("font_color", TextMuted);
        col.AddChild(subLabel);

        return card;
    }

    public static PanelContainer CreatePillBadge(string text, Color fg, Color bg, out Label label)
    {
        var pill = new PanelContainer
        {
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter
        };
        pill.AddThemeStyleboxOverride("panel", CreateBox(bg, fg with { A = 0.65f }, 10, 8, 2, 1));

        label = new Label
        {
            Text = text,
            AutowrapMode = TextServer.AutowrapMode.Off
        };
        ApplyBold(label, fontSize: 11, color: fg);
        pill.AddChild(label);
        return pill;
    }

    public static VBoxContainer CreateSectionHeader(string title, string? subtitle = null)
    {
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 2);

        var titleLbl = new Label
        {
            Text = title,
            AutowrapMode = TextServer.AutowrapMode.Off,
            ClipText = true,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis
        };
        ApplyBold(titleLbl, fontSize: 14, color: Accent);
        box.AddChild(titleLbl);

        if (!string.IsNullOrWhiteSpace(subtitle))
        {
            var subLbl = CreateInfoLabel(subtitle, fontSize: 12);
            box.AddChild(subLbl);
        }

        return box;
    }

    public static Label CreateSectionTitle(string text)
    {
        var label = new Label { Text = text };
        ApplyBold(label, fontSize: 14, color: Accent);
        return label;
    }

    public static Label CreateInfoLabel(string text = "", int fontSize = 12)
    {
        var label = new Label
        {
            Text = text,
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        };
        label.AddThemeColorOverride("font_color", TextMuted);
        label.AddThemeFontSizeOverride("font_size", fontSize);
        return label;
    }

    private static Color TryUiColor(Func<Color> getter, Color fallback, float? forceAlpha = null)
    {
        try
        {
            Color c = getter();
            if (forceAlpha.HasValue)
            {
                c.A = forceAlpha.Value;
            }
            return c;
        }
        catch
        {
            return fallback;
        }
    }

    private static Font? TryUiFont(Func<Font> getter)
    {
        try
        {
            return getter();
        }
        catch
        {
            return null;
        }
    }

    private static Color TryReadableText(Color background)
    {
        try
        {
            return UiTheme.ReadableText(background);
        }
        catch
        {
            return Colors.White;
        }
    }
}
