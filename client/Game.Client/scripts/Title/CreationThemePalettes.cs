using Godot;
using JiaHu.Core.Campaign;
using JiaHu.Core.Models;

namespace JiaHu.Client;

internal static class CreationThemePalettes
{
    public static HBoxContainer CreateDividedHeading(
        string text,
        int fontSize,
        Color textColor,
        float lineAlpha,
        bool outline = false)
    {
        var row = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        row.AddThemeConstantOverride("separation", 14);

        var lineColor = new Color(ThemeHelper.GoldAccent.R, ThemeHelper.GoldAccent.G, ThemeHelper.GoldAccent.B, lineAlpha);
        row.AddChild(new ColorRect { Color = lineColor, CustomMinimumSize = new Vector2(56, 1), SizeFlagsVertical = Control.SizeFlags.ShrinkCenter });

        var lbl = new Label { Text = text, HorizontalAlignment = HorizontalAlignment.Center };
        lbl.AddThemeFontSizeOverride("font_size", fontSize);
        lbl.AddThemeColorOverride("font_color", textColor);
        if (outline)
        {
            lbl.AddThemeColorOverride("font_outline_color", Colors.Black);
            lbl.AddThemeConstantOverride("outline_size", 6);
        }
        row.AddChild(lbl);

        row.AddChild(new ColorRect { Color = lineColor, CustomMinimumSize = new Vector2(56, 1), SizeFlagsVertical = Control.SizeFlags.ShrinkCenter });
        return row;
    }

    public static Color GetOriginAccentColor(SectOriginDef origin)
    {
        if (origin.EvilRelationDelta > 0) return Color.FromHtml("#E05A5A");
        if (origin.OrthodoxRelationDelta <= 0 && origin.EvilRelationDelta <= 0) return Color.FromHtml("#48B5A0");
        return ThemeHelper.GoldAccent;
    }

    public static (Color Text, Color Border, Color Bg) GetBadgePalette(string tone) => tone switch
    {
        "gold" => (Color.FromHtml("#F2CE7E"), Color.FromHtml("#A88438"), Color.FromHtml("#2E2615")),
        "green" => (Color.FromHtml("#7CE0A0"), Color.FromHtml("#3E8A5E"), Color.FromHtml("#162B22")),
        "red" => (Color.FromHtml("#F48A8A"), Color.FromHtml("#A44444"), Color.FromHtml("#301A1D")),
        "purple" => (Color.FromHtml("#D6A8F5"), Color.FromHtml("#7B539E"), Color.FromHtml("#261B33")),
        _ => (Color.FromHtml("#84C9FA"), Color.FromHtml("#3E6E94"), Color.FromHtml("#162532"))
    };

    public static (string ShortLabel, Color Text, Color Border, Color Bg) GetRolePalette(RoleTemplate role) => role switch
    {
        RoleTemplate.Vanguard => ("護衛", Color.FromHtml("#84C9FA"), Color.FromHtml("#3E6E94"), Color.FromHtml("#162532")),
        RoleTemplate.Striker => ("輸出", Color.FromHtml("#F48A8A"), Color.FromHtml("#A44444"), Color.FromHtml("#301A1D")),
        RoleTemplate.Assassin => ("刺客", Color.FromHtml("#D6A8F5"), Color.FromHtml("#7B539E"), Color.FromHtml("#261B33")),
        _ => ("策應", Color.FromHtml("#7CE0A0"), Color.FromHtml("#3E8A5E"), Color.FromHtml("#162B22"))
    };

    public static void GrabFocusDeferred(Control? target)
    {
        if (target is null) return;
        Callable.From(() =>
        {
            if (GodotObject.IsInstanceValid(target) && target.IsInsideTree() && target.Visible)
                target.GrabFocus();
        }).CallDeferred();
    }
}
