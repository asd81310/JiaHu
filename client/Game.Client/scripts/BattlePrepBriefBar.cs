using Godot;
using JiaHu.Core.Bridge;

namespace JiaHu.Client;

public partial class BattlePrepBriefBar : PanelContainer
{
    private PanelContainer _verdictPill = null!;
    private Label _verdictLabel = null!;
    private Label _metricsLabel = null!;
    private Label _synergyLabel = null!;
    private Label _counterLabel = null!;

    public override void _Ready()
    {
        AddThemeStyleboxOverride("panel", ThemeHelper.MakeBox(Color.FromHtml("#18202B"), ThemeHelper.BorderSubtle, 1, 8, 8));

        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 14);
        AddChild(row);

        // Left: Verdict Pill + Key Metrics
        var leftCol = new VBoxContainer { CustomMinimumSize = new Vector2(360, 0) };
        leftCol.AddThemeConstantOverride("separation", 4);
        row.AddChild(leftCol);

        (_verdictPill, _verdictLabel) = ThemeHelper.CreateBadgePill("勝率 --% · 推演中", ThemeHelper.GoldAccent, Color.FromHtml("#2B2616"), 14);
        _verdictPill.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
        leftCol.AddChild(_verdictPill);

        _metricsLabel = new Label
        {
            Text = "",
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        };
        _metricsLabel.AddThemeFontSizeOverride("font_size", 12);
        _metricsLabel.AddThemeColorOverride("font_color", ThemeHelper.TextMain);
        leftCol.AddChild(_metricsLabel);

        row.AddChild(new VSeparator());

        // Right: Tactical Diagnostics
        var rightCol = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        rightCol.AddThemeConstantOverride("separation", 3);
        row.AddChild(rightCol);

        _synergyLabel = new Label
        {
            Text = "",
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        };
        _synergyLabel.AddThemeFontSizeOverride("font_size", 12);
        _synergyLabel.AddThemeColorOverride("font_color", ThemeHelper.QiCyan);
        rightCol.AddChild(_synergyLabel);

        _counterLabel = new Label
        {
            Text = "",
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            Visible = false
        };
        _counterLabel.AddThemeFontSizeOverride("font_size", 12);
        _counterLabel.AddThemeColorOverride("font_color", ThemeHelper.GoldAccent);
        rightCol.AddChild(_counterLabel);
    }

    public void UpdateForecast(BattleForecastReport report)
    {
        var accent = report.WinRatePercent >= 60 ? ThemeHelper.SuccessGreen
            : report.WinRatePercent >= 40 ? ThemeHelper.GoldAccent
            : ThemeHelper.EnemyAccent;
        var bg = report.WinRatePercent >= 60 ? Color.FromHtml("#182B22")
            : report.WinRatePercent >= 40 ? Color.FromHtml("#2E2615")
            : Color.FromHtml("#33181C");
        var icon = report.WinRatePercent >= 60 ? "✓"
            : report.WinRatePercent >= 40 ? "⚖"
            : "⚠";

        _verdictLabel.Text = $"{icon} 勝率 {report.WinRatePercent:F0}% ({report.SimulatedWins}/{report.SimulatedTotal}) · {report.VerdictLabel}";
        _verdictLabel.AddThemeColorOverride("font_color", accent);
        _verdictPill.AddThemeStyleboxOverride("panel", ThemeHelper.MakeBox(bg, accent, 1, 6, 5));

        var riskText = report.AtRiskUnitNames is { Count: > 0 }
            ? $"高危：{string.Join("、", report.AtRiskUnitNames)}"
            : "預估零戰損";
        _metricsLabel.Text = $"戰力 {report.PlayerPower} vs {report.EnemyPower}  |  均時 {report.AverageDurationSeconds:F1}s  |  {riskText}";

        var synNotes = report.SynergyNotes?.Take(3).ToList() ?? [];
        var hasWarning = synNotes.Any(n => n.Contains('⚠') || n.Contains("零契合") || n.Contains("無前排援護"));
        if (synNotes.Count > 0)
        {
            _synergyLabel.Text = $"{(hasWarning ? "⚠ 陣型檢核：" : "✦ 陣型檢核：")}{string.Join(" · ", synNotes)}";
            _synergyLabel.AddThemeColorOverride("font_color", hasWarning ? ThemeHelper.WarnAmber : ThemeHelper.QiCyan);
            _synergyLabel.Visible = true;
        }
        else
        {
            _synergyLabel.Visible = false;
        }

        var threatParts = new List<string>();
        if (report.EnemyThreatHints.Count > 0)
            threatParts.Add($"威脅：{string.Join("/", report.EnemyThreatHints)}");
        if (report.CounterTips is { Count: > 0 })
            threatParts.Add($"對策：{string.Join("；", report.CounterTips)}");

        if (threatParts.Count > 0)
        {
            _counterLabel.Text = $"✦ {string.Join("  |  ", threatParts)}";
            _counterLabel.Visible = true;
        }
        else
        {
            _counterLabel.Visible = false;
        }
    }
}
