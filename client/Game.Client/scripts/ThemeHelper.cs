using Godot;

namespace JiaHu.Client;

public static class ThemeHelper
{
    public static readonly Color BgInk = Color.FromHtml("#14171D");
    public static readonly Color PanelBg = Color.FromHtml("#1D222B");
    public static readonly Color PanelAlt = Color.FromHtml("#252C38");
    public static readonly Color BorderSubtle = Color.FromHtml("#3A4455");
    public static readonly Color PlayerAccent = Color.FromHtml("#38B2AC");
    public static readonly Color EnemyAccent = Color.FromHtml("#E05A5A");
    public static readonly Color GoldAccent = Color.FromHtml("#E6B85C");
    public static readonly Color QiCyan = Color.FromHtml("#4FC3F7");
    public static readonly Color BleedRed = Color.FromHtml("#FF6B6B");
    public static readonly Color SuccessGreen = Color.FromHtml("#68D391");
    public static readonly Color WarnAmber = Color.FromHtml("#F6AD55");
    public static readonly Color FocusRing = Color.FromHtml("#7CE8FF");
    public static readonly Color TextMain = Color.FromHtml("#E8ECF2");
    public static readonly Color TextMuted = Color.FromHtml("#A9B5C7");
    private static readonly Color DisabledText = Color.FromHtml("#758399");

    public static Theme CreateWuxiaTheme()
    {
        var theme = new Theme();
        var font = new SystemFont
        {
            FontNames =
            [
                "Microsoft JhengHei UI",
                "Microsoft JhengHei",
                "PingFang TC",
                "Noto Sans CJK TC",
                "Microsoft YaHei"
            ]
        };

        theme.DefaultFont = font;
        theme.DefaultFontSize = 15;

        theme.SetColor("font_color", "Label", TextMain);
        theme.SetColor("font_color", "Button", TextMain);
        theme.SetColor("font_disabled_color", "Button", DisabledText);
        theme.SetColor("font_color", "OptionButton", TextMain);
        theme.SetColor("font_disabled_color", "OptionButton", DisabledText);
        theme.SetColor("font_color", "LineEdit", TextMain);
        theme.SetColor("font_placeholder_color", "LineEdit", TextMuted with { A = 0.7f });

        theme.SetStylebox("panel", "PanelContainer", MakeBox(PanelBg, BorderSubtle, 1, 8, 10));

        var btnNormal = MakeBox(PanelAlt, BorderSubtle, 1, 6, 8);
        var btnHover = MakeBox(Color.FromHtml("#2F394A"), GoldAccent, 1, 6, 8);
        var btnPressed = MakeBox(Color.FromHtml("#39465B"), GoldAccent, 2, 6, 8);
        var btnDisabled = MakeBox(Color.FromHtml("#181C24"), Color.FromHtml("#282F3B"), 1, 6, 8);
        var btnFocus = MakeBox(Color.FromHtml("#283344"), FocusRing, 2, 6, 8);

        theme.SetStylebox("normal", "Button", btnNormal);
        theme.SetStylebox("hover", "Button", btnHover);
        theme.SetStylebox("pressed", "Button", btnPressed);
        theme.SetStylebox("disabled", "Button", btnDisabled);
        theme.SetStylebox("focus", "Button", btnFocus);

        theme.SetStylebox("normal", "OptionButton", btnNormal);
        theme.SetStylebox("hover", "OptionButton", btnHover);
        theme.SetStylebox("pressed", "OptionButton", btnPressed);
        theme.SetStylebox("disabled", "OptionButton", btnDisabled);
        theme.SetStylebox("focus", "OptionButton", btnFocus);

        theme.SetStylebox("normal", "LineEdit", MakeBox(Color.FromHtml("#141922"), BorderSubtle, 1, 6, 8));
        theme.SetStylebox("focus", "LineEdit", MakeBox(Color.FromHtml("#19202C"), FocusRing, 2, 6, 8));

        theme.SetStylebox("panel", "PopupMenu", MakeBox(Color.FromHtml("#161B24"), BorderSubtle, 1, 6, 6));
        theme.SetStylebox("hover", "PopupMenu", MakeBox(Color.FromHtml("#2D3748"), GoldAccent, 1, 4, 6));

        theme.SetStylebox("panel", "TooltipPanel", MakeBox(Color.FromHtml("#11161F"), GoldAccent, 1, 6, 8));
        theme.SetColor("font_color", "TooltipLabel", TextMain);
        theme.SetFontSize("font_size", "TooltipLabel", 13);
        return theme;
    }

    public static void ApplyFullRect(Control control)
    {
        control.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
    }

    public static (PanelContainer Panel, Label Label) CreateBadgePill(string text, Color accentColor, Color? bgColor = null, int fontSize = 12)
    {
        var panel = new PanelContainer
        {
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
            MouseFilter = Control.MouseFilterEnum.Pass
        };
        var bg = bgColor ?? new Color(accentColor.R * 0.22f + 0.08f, accentColor.G * 0.22f + 0.08f, accentColor.B * 0.22f + 0.08f, 0.92f);
        panel.AddThemeStyleboxOverride("panel", MakeBox(bg, accentColor with { A = 0.78f }, 1, 6, 5));
        var lbl = new Label
        {
            Text = text,
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        lbl.AddThemeFontSizeOverride("font_size", fontSize);
        lbl.AddThemeColorOverride("font_color", accentColor);
        panel.AddChild(lbl);
        return (panel, lbl);
    }

    public static StyleBoxFlat MakeBox(Color bg, Color border, int borderWidth = 1, int radius = 6, int pad = 6)
    {
        var sb = new StyleBoxFlat
        {
            BgColor = bg,
            BorderColor = border,
            BorderWidthLeft = borderWidth,
            BorderWidthRight = borderWidth,
            BorderWidthTop = borderWidth,
            BorderWidthBottom = borderWidth,
            CornerRadiusTopLeft = radius,
            CornerRadiusTopRight = radius,
            CornerRadiusBottomLeft = radius,
            CornerRadiusBottomRight = radius,
            ContentMarginLeft = pad,
            ContentMarginRight = pad,
            ContentMarginTop = pad,
            ContentMarginBottom = pad
        };
        return sb;
    }

    public static ProgressBar CreateBar(Color fillColor, float height, double maxValue = 100)
    {
        var bar = new ProgressBar
        {
            MaxValue = maxValue,
            Value = maxValue,
            ShowPercentage = false,
            CustomMinimumSize = new Vector2(0, height)
        };
        bar.AddThemeStyleboxOverride("background", MakeBox(Color.FromHtml("#111419"), Color.FromHtml("#2B3240"), 1, 3, 0));
        bar.AddThemeStyleboxOverride("fill", MakeBox(fillColor, fillColor, 0, 3, 0));
        return bar;
    }

    public static void UpdateBarFill(ProgressBar bar, Color fillColor)
    {
        bar.AddThemeStyleboxOverride("fill", MakeBox(fillColor, fillColor, 0, 3, 0));
    }

    public static Button CreateAccentButton(string text, Color borderColor, Color bgColor, int fontSize = 16, bool focusable = true)
    {
        var btn = new Button
        {
            Text = text,
            FocusMode = focusable ? Control.FocusModeEnum.All : Control.FocusModeEnum.None
        };
        btn.AddThemeFontSizeOverride("font_size", fontSize);
        btn.AddThemeStyleboxOverride("normal", MakeBox(bgColor, borderColor, 2, 6, 8));
        btn.AddThemeStyleboxOverride("hover", MakeBox(bgColor.Lightened(0.12f), GoldAccent, 2, 6, 8));
        btn.AddThemeStyleboxOverride("pressed", MakeBox(bgColor.Darkened(0.1f), GoldAccent, 2, 6, 8));
        btn.AddThemeStyleboxOverride("focus", MakeBox(bgColor.Lightened(0.08f), FocusRing, 2, 6, 8));
        btn.AddThemeStyleboxOverride("disabled", MakeBox(Color.FromHtml("#181C24"), Color.FromHtml("#2C3545"), 1, 6, 8));
        return btn;
    }
}
