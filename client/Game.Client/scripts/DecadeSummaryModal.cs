using Godot;
using JiaHu.Core.Campaign;
using JiaHu.Core.Progression;

namespace JiaHu.Client;

public partial class DecadeSummaryModal : ColorRect
{
    public event Action? Closed;
    public event Action? GoToCultivationRequested;
    public event Action? GoToInjuredRequested;
    public event Action? BatchBreakthroughRequested;
    public event Action? PayArrearsRequested;

    private PanelContainer _card = null!;
    private Label _titleLabel = null!;
    private Label _yieldLabel = null!;
    private PanelContainer _breakthroughBox = null!;
    private Label _breakthroughLabel = null!;
    private Button _batchBreakBtn = null!;
    private Button _goCultBtn = null!;
    private PanelContainer _arrearsBox = null!;
    private Label _arrearsLabel = null!;
    private Button _payArrearsBtn = null!;
    private PanelContainer _injuredBox = null!;
    private Label _injuredLabel = null!;
    private PanelContainer _qiyuBox = null!;
    private Label _qiyuLabel = null!;
    private RichTextLabel _logsLabel = null!;
    private Button _okBtn = null!;

    public override void _Ready()
    {
        Color = new Color(0.04f, 0.05f, 0.07f, 0.78f);
        ThemeHelper.ApplyFullRect(this);
        Visible = false;
        ZIndex = 55;

        var center = new CenterContainer();
        ThemeHelper.ApplyFullRect(center);
        AddChild(center);

        _card = new PanelContainer();
        _card.AddThemeStyleboxOverride("panel", ThemeHelper.MakeBox(ThemeHelper.PanelBg, ThemeHelper.GoldAccent, 2, 12, 18));
        center.AddChild(_card);
        UpdateCardSize();

        if (GetViewport() is { } viewport)
            viewport.SizeChanged += UpdateCardSize;

        var root = new VBoxContainer();
        root.AddThemeConstantOverride("separation", 10);
        _card.AddChild(root);

        _titleLabel = new Label { Text = "本旬結算報告", HorizontalAlignment = HorizontalAlignment.Center };
        _titleLabel.AddThemeFontSizeOverride("font_size", 24);
        _titleLabel.AddThemeColorOverride("font_color", ThemeHelper.GoldAccent);
        root.AddChild(_titleLabel);

        var yieldBox = new PanelContainer();
        yieldBox.AddThemeStyleboxOverride("panel", ThemeHelper.MakeBox(ThemeHelper.PanelAlt, ThemeHelper.PlayerAccent, 1, 8, 10));
        root.AddChild(yieldBox);
        _yieldLabel = new Label
        {
            Text = "",
            HorizontalAlignment = HorizontalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        };
        _yieldLabel.AddThemeFontSizeOverride("font_size", 16);
        _yieldLabel.AddThemeColorOverride("font_color", Color.FromHtml("#9AE6B4"));
        yieldBox.AddChild(_yieldLabel);

        // Breakthrough Action Strip
        _breakthroughBox = new PanelContainer { Visible = false };
        _breakthroughBox.AddThemeStyleboxOverride("panel", ThemeHelper.MakeBox(Color.FromHtml("#2B2616"), ThemeHelper.GoldAccent, 1, 8, 8));
        root.AddChild(_breakthroughBox);
        var btRow = new HBoxContainer();
        btRow.AddThemeConstantOverride("separation", 8);
        _breakthroughBox.AddChild(btRow);
        _breakthroughLabel = new Label
        {
            Text = "",
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        };
        _breakthroughLabel.AddThemeFontSizeOverride("font_size", 14);
        _breakthroughLabel.AddThemeColorOverride("font_color", ThemeHelper.GoldAccent);
        btRow.AddChild(_breakthroughLabel);
        _batchBreakBtn = ThemeHelper.CreateAccentButton("一鍵全體破境", ThemeHelper.GoldAccent, Color.FromHtml("#4A3B1E"), 13);
        _batchBreakBtn.Pressed += () => BatchBreakthroughRequested?.Invoke();
        btRow.AddChild(_batchBreakBtn);
        _goCultBtn = ThemeHelper.CreateAccentButton("前往養成 →", ThemeHelper.PlayerAccent, Color.FromHtml("#1D383A"), 13);
        _goCultBtn.Pressed += () =>
        {
            Visible = false;
            GoToCultivationRequested?.Invoke();
        };
        btRow.AddChild(_goCultBtn);

        // Arrears Action Strip
        _arrearsBox = new PanelContainer { Visible = false };
        _arrearsBox.AddThemeStyleboxOverride("panel", ThemeHelper.MakeBox(Color.FromHtml("#33181C"), ThemeHelper.BleedRed, 1, 8, 8));
        root.AddChild(_arrearsBox);
        var arRow = new HBoxContainer();
        arRow.AddThemeConstantOverride("separation", 8);
        _arrearsBox.AddChild(arRow);
        _arrearsLabel = new Label
        {
            Text = "",
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        };
        _arrearsLabel.AddThemeFontSizeOverride("font_size", 14);
        _arrearsLabel.AddThemeColorOverride("font_color", ThemeHelper.BleedRed);
        arRow.AddChild(_arrearsLabel);
        _payArrearsBtn = ThemeHelper.CreateAccentButton("立即補發", ThemeHelper.BleedRed, Color.FromHtml("#4A2024"), 13);
        _payArrearsBtn.Pressed += () => PayArrearsRequested?.Invoke();
        arRow.AddChild(_payArrearsBtn);

        // Injured Action Strip
        _injuredBox = new PanelContainer { Visible = false };
        _injuredBox.AddThemeStyleboxOverride("panel", ThemeHelper.MakeBox(Color.FromHtml("#2B1F1E"), ThemeHelper.WarnAmber, 1, 8, 8));
        root.AddChild(_injuredBox);
        var injRow = new HBoxContainer();
        injRow.AddThemeConstantOverride("separation", 8);
        _injuredBox.AddChild(injRow);
        _injuredLabel = new Label
        {
            Text = "",
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        };
        _injuredLabel.AddThemeFontSizeOverride("font_size", 14);
        _injuredLabel.AddThemeColorOverride("font_color", ThemeHelper.WarnAmber);
        injRow.AddChild(_injuredLabel);
        var goInjBtn = ThemeHelper.CreateAccentButton("前往療傷 →", ThemeHelper.WarnAmber, Color.FromHtml("#3D2B19"), 13);
        goInjBtn.Pressed += () =>
        {
            Visible = false;
            GoToInjuredRequested?.Invoke();
        };
        injRow.AddChild(goInjBtn);

        _qiyuBox = new PanelContainer { Visible = false };
        _qiyuBox.AddThemeStyleboxOverride("panel", ThemeHelper.MakeBox(Color.FromHtml("#221C30"), Color.FromHtml("#B794F4"), 1, 8, 8));
        root.AddChild(_qiyuBox);
        _qiyuLabel = new Label
        {
            Text = "",
            HorizontalAlignment = HorizontalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        };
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

        _okBtn = ThemeHelper.CreateAccentButton("確認繼續", ThemeHelper.PlayerAccent, Color.FromHtml("#1D383A"), 15);
        _okBtn.CustomMinimumSize = new Vector2(140, 0);
        _okBtn.Pressed += () =>
        {
            Visible = false;
            Closed?.Invoke();
        };
        footer.AddChild(_okBtn);
    }

    public override void _ExitTree()
    {
        if (GetViewport() is { } viewport)
            viewport.SizeChanged -= UpdateCardSize;
    }

    private void UpdateCardSize()
    {
        if (_card is null || !IsInstanceValid(_card)) return;
        var vp = GetViewportRect().Size;
        if (vp.X <= 0 || vp.Y <= 0) vp = new Vector2(1920, 1080);
        _card.CustomMinimumSize = new Vector2(
            Math.Clamp(vp.X - 120f, 680f, 880f),
            Math.Clamp(vp.Y - 120f, 480f, 660f));
    }

    public void ShowReport(DecadeResolutionReport report, GameState? state = null, CampaignEngine? engine = null)
    {
        UpdateCardSize();
        var monthTag = report.WasMonthEnd ? " 【月結】" : "";
        _titleLabel.Text = $"第 {report.FinishedYear} 年 {report.FinishedMonth} 月 {CampaignEngine.GetDecadeDisplayName(report.FinishedDecade)} 結算報告{monthTag}";
        _yieldLabel.Text = $"本旬產出：銀兩 +{report.SilverGained}   |   礦材 +{report.OreGained}   |   藥材 +{report.HerbGained}";

        if (state is not null && engine is not null)
        {
            RefreshActionStrips(state, engine);
        }
        else
        {
            if (report.ReadyBreakthroughCount > 0)
            {
                _breakthroughLabel.Text = $"★ 有 {report.ReadyBreakthroughCount} 名核心弟子已達破境門檻，可立即衝擊下一境界！";
                _breakthroughBox.Visible = true;
                _batchBreakBtn.Visible = false;
            }
            else
            {
                _breakthroughBox.Visible = false;
            }
            _arrearsBox.Visible = false;
            _injuredBox.Visible = false;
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
                : line.Contains("欠薪") || line.Contains("大劫") ? "#FC8181"
                : "#E2E8F0";
            _logsLabel.AppendText($"[color={col}]• {line}[/color]\n");
        }

        Visible = true;
        Callable.From(() =>
        {
            if (IsInstanceValid(_okBtn) && _okBtn.IsInsideTree() && _okBtn.Visible)
                _okBtn.GrabFocus();
        }).CallDeferred();
    }

    public void RefreshActionStrips(GameState state, CampaignEngine engine)
    {
        var readyCount = engine.CountReadyBreakthroughs(state);
        if (readyCount > 0)
        {
            _breakthroughLabel.Text = $"★ 有 {readyCount} 名核心弟子已達破境門檻，可立即衝擊下一境界！";
            _breakthroughBox.Visible = true;
            _batchBreakBtn.Visible = true;
            _batchBreakBtn.Disabled = false;
        }
        else
        {
            _breakthroughBox.Visible = false;
        }

        var arrears = state.Sect.Resources.SalaryArrears;
        if (arrears > 0)
        {
            _arrearsLabel.Text = $"⚠ 目前積欠俸祿 {arrears} 銀兩，全門修煉效率 -25%！";
            _arrearsBox.Visible = true;
            _payArrearsBtn.Disabled = state.Sect.Resources.Silver <= 0;
            _payArrearsBtn.TooltipText = state.Sect.Resources.Silver <= 0
                ? "銀兩不足，無法補發"
                : $"補發積欠俸祿（最多扣 {Math.Min(state.Sect.Resources.Silver, arrears)} 銀兩）";
        }
        else
        {
            _arrearsBox.Visible = false;
        }

        var injuredCount = state.Disciples.Count(d => d.InjuryStatus is InjuryStatus.LightInjury or InjuryStatus.SevereInjury);
        if (injuredCount > 0)
        {
            _injuredLabel.Text = $"✚ 有 {injuredCount} 名弟子負傷（可排程休養或醫館急診）";
            _injuredBox.Visible = true;
        }
        else
        {
            _injuredBox.Visible = false;
        }
    }
}
