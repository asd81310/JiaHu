using Godot;
using JiaHu.Core.Campaign;

namespace JiaHu.Client;

public partial class DecadeSummaryModal : ColorRect
{
    public event Action? Closed;
    public event Action? GoToCultivationRequested;

    private Label _titleLabel = null!;
    private Label _yieldLabel = null!;
    private PanelContainer _breakthroughBox = null!;
    private Label _breakthroughLabel = null!;
    private PanelContainer _qiyuBox = null!;
    private Label _qiyuLabel = null!;
    private RichTextLabel _logsLabel = null!;
    private Button _goCultBtn = null!;

    public override void _Ready()
    {
        Color = new Color(0.04f, 0.05f, 0.07f, 0.78f);
        AnchorsPreset = (int)LayoutPreset.FullRect;
        AnchorRight = 1;
        AnchorBottom = 1;
        Visible = false;
        ZIndex = 55;

        var center = new CenterContainer
        {
            AnchorsPreset = (int)LayoutPreset.FullRect,
            AnchorRight = 1,
            AnchorBottom = 1
        };
        AddChild(center);

        var card = new PanelContainer { CustomMinimumSize = new Vector2(760, 520) };
        card.AddThemeStyleboxOverride("panel", ThemeHelper.MakeBox(ThemeHelper.PanelBg, ThemeHelper.GoldAccent, 2, 12, 18));
        center.AddChild(card);

        var root = new VBoxContainer();
        root.AddThemeConstantOverride("separation", 12);
        card.AddChild(root);

        _titleLabel = new Label { Text = "本旬結算報告", HorizontalAlignment = HorizontalAlignment.Center };
        _titleLabel.AddThemeFontSizeOverride("font_size", 24);
        _titleLabel.AddThemeColorOverride("font_color", ThemeHelper.GoldAccent);
        root.AddChild(_titleLabel);

        var yieldBox = new PanelContainer();
        yieldBox.AddThemeStyleboxOverride("panel", ThemeHelper.MakeBox(ThemeHelper.PanelAlt, ThemeHelper.PlayerAccent, 1, 8, 10));
        root.AddChild(yieldBox);
        _yieldLabel = new Label { Text = "", HorizontalAlignment = HorizontalAlignment.Center };
        _yieldLabel.AddThemeFontSizeOverride("font_size", 16);
        _yieldLabel.AddThemeColorOverride("font_color", Color.FromHtml("#9AE6B4"));
        yieldBox.AddChild(_yieldLabel);

        _breakthroughBox = new PanelContainer { Visible = false };
        _breakthroughBox.AddThemeStyleboxOverride("panel", ThemeHelper.MakeBox(Color.FromHtml("#2B2616"), ThemeHelper.GoldAccent, 1, 8, 8));
        root.AddChild(_breakthroughBox);
        var btRow = new HBoxContainer();
        btRow.AddThemeConstantOverride("separation", 10);
        _breakthroughBox.AddChild(btRow);
        _breakthroughLabel = new Label { Text = "", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _breakthroughLabel.AddThemeFontSizeOverride("font_size", 14);
        _breakthroughLabel.AddThemeColorOverride("font_color", ThemeHelper.GoldAccent);
        btRow.AddChild(_breakthroughLabel);
        _goCultBtn = ThemeHelper.CreateAccentButton("前往弟子破境 →", ThemeHelper.GoldAccent, Color.FromHtml("#3C311D"), 13);
        _goCultBtn.Pressed += () =>
        {
            Visible = false;
            GoToCultivationRequested?.Invoke();
        };
        btRow.AddChild(_goCultBtn);

        _qiyuBox = new PanelContainer { Visible = false };
        _qiyuBox.AddThemeStyleboxOverride("panel", ThemeHelper.MakeBox(Color.FromHtml("#221C30"), Color.FromHtml("#B794F4"), 1, 8, 8));
        root.AddChild(_qiyuBox);
        _qiyuLabel = new Label { Text = "", HorizontalAlignment = HorizontalAlignment.Center };
        _qiyuLabel.AddThemeFontSizeOverride("font_size", 14);
        _qiyuLabel.AddThemeColorOverride("font_color", Color.FromHtml("#D6BCFA"));
        _qiyuBox.AddChild(_qiyuLabel);

        var logPanel = new PanelContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        logPanel.AddThemeStyleboxOverride("panel", ThemeHelper.MakeBox(Color.FromHtml("#14171D"), ThemeHelper.BorderSubtle, 1, 8, 10));
        root.AddChild(logPanel);
        _logsLabel = new RichTextLabel { BbcodeEnabled = true, SizeFlagsVertical = SizeFlags.ExpandFill };
        logPanel.AddChild(_logsLabel);

        var footer = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.End };
        footer.AddThemeConstantOverride("separation", 12);
        root.AddChild(footer);

        var okBtn = ThemeHelper.CreateAccentButton("確認繼續", ThemeHelper.PlayerAccent, Color.FromHtml("#1D383A"), 15);
        okBtn.CustomMinimumSize = new Vector2(140, 0);
        okBtn.Pressed += () =>
        {
            Visible = false;
            Closed?.Invoke();
        };
        footer.AddChild(okBtn);
    }

    public void ShowReport(DecadeResolutionReport report)
    {
        var monthTag = report.WasMonthEnd ? " 【月結】" : "";
        _titleLabel.Text = $"第 {report.FinishedYear} 年 {report.FinishedMonth} 月 {CampaignEngine.GetDecadeDisplayName(report.FinishedDecade)} 結算報告{monthTag}";
        _yieldLabel.Text = $"本旬產出：銀兩 +{report.SilverGained}   |   礦材 +{report.OreGained}   |   藥材 +{report.HerbGained}";

        if (report.ReadyBreakthroughCount > 0)
        {
            _breakthroughLabel.Text = $"★ 有 {report.ReadyBreakthroughCount} 名核心弟子已達破境門檻，可立即衝擊下一境界！";
            _breakthroughBox.Visible = true;
        }
        else
        {
            _breakthroughBox.Visible = false;
        }

        if (!string.IsNullOrEmpty(report.TriggeredQiyuTitle))
        {
            _qiyuLabel.Text = $"✦ 觸發江湖奇遇：【{report.TriggeredQiyuTitle}】（關閉後立即展開抉擇）";
            _qiyuBox.Visible = true;
        }
        else
        {
            _qiyuBox.Visible = false;
        }

        _logsLabel.Clear();
        foreach (var line in report.Logs)
        {
            var col = line.Contains("突破") || line.Contains("晉升") ? "#E6B85C"
                : line.Contains("奇遇") ? "#D6BCFA"
                : line.Contains("大劫") ? "#FC8181"
                : "#E2E8F0";
            _logsLabel.AppendText($"[color={col}]• {line}[/color]\n");
        }

        Visible = true;
    }
}
