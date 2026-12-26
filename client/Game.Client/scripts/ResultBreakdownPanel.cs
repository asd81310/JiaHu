using Godot;
using JiaHu.Core.Models;

namespace JiaHu.Client;

public partial class ResultBreakdownPanel : ColorRect
{
    public event Action? RematchRequested;
    public event Action? NextStageRequested;
    public event Action? ReturnToWorldRequested;

    private Label _headlineLabel = null!;
    private Label _metaLabel = null!;
    private Label _campaignSummaryLabel = null!;
    private VBoxContainer _unitRows = null!;
    private VBoxContainer _skillRows = null!;
    private Button _nextBtn = null!;
    private Button _returnWorldBtn = null!;

    public override void _Ready()
    {
        Color = new Color(0.04f, 0.05f, 0.07f, 0.82f);
        AnchorsPreset = (int)LayoutPreset.FullRect;
        AnchorRight = 1;
        AnchorBottom = 1;
        Visible = false;
        ZIndex = 50;

        var center = new CenterContainer
        {
            AnchorsPreset = (int)LayoutPreset.FullRect,
            AnchorRight = 1,
            AnchorBottom = 1
        };
        AddChild(center);

        var card = new PanelContainer
        {
            CustomMinimumSize = new Vector2(1260, 720)
        };
        card.AddThemeStyleboxOverride("panel", ThemeHelper.MakeBox(ThemeHelper.PanelBg, ThemeHelper.GoldAccent, 2, 12, 18));
        center.AddChild(card);

        var root = new VBoxContainer();
        root.AddThemeConstantOverride("separation", 12);
        card.AddChild(root);

        var header = new HBoxContainer();
        root.AddChild(header);

        _headlineLabel = new Label
        {
            Text = "演武結算",
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        _headlineLabel.AddThemeFontSizeOverride("font_size", 28);
        header.AddChild(_headlineLabel);

        _metaLabel = new Label { Text = "" };
        _metaLabel.AddThemeFontSizeOverride("font_size", 15);
        _metaLabel.AddThemeColorOverride("font_color", ThemeHelper.TextMuted);
        header.AddChild(_metaLabel);

        _campaignSummaryLabel = new Label { Text = "", AutowrapMode = TextServer.AutowrapMode.WordSmart, Visible = false };
        _campaignSummaryLabel.AddThemeFontSizeOverride("font_size", 14);
        _campaignSummaryLabel.AddThemeColorOverride("font_color", Color.FromHtml("#9AE6B4"));
        root.AddChild(_campaignSummaryLabel);

        var columns = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        columns.AddThemeConstantOverride("separation", 16);
        root.AddChild(columns);

        // Left: unit stats
        var leftPanel = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        columns.AddChild(leftPanel);
        var leftVBox = new VBoxContainer();
        leftPanel.AddChild(leftVBox);
        var leftTitle = new Label { Text = "我方弟子戰績統計" };
        leftTitle.AddThemeFontSizeOverride("font_size", 18);
        leftTitle.AddThemeColorOverride("font_color", ThemeHelper.PlayerAccent);
        leftVBox.AddChild(leftTitle);
        var leftScroll = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        leftVBox.AddChild(leftScroll);
        _unitRows = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _unitRows.AddThemeConstantOverride("separation", 6);
        leftScroll.AddChild(_unitRows);

        // Right: skill & synergy contribution
        var rightPanel = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        columns.AddChild(rightPanel);
        var rightVBox = new VBoxContainer();
        rightPanel.AddChild(rightVBox);
        var rightTitle = new Label { Text = "我方武學／心法觸發與貢獻佔比" };
        rightTitle.AddThemeFontSizeOverride("font_size", 18);
        rightTitle.AddThemeColorOverride("font_color", ThemeHelper.GoldAccent);
        rightVBox.AddChild(rightTitle);
        var rightScroll = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        rightVBox.AddChild(rightScroll);
        _skillRows = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _skillRows.AddThemeConstantOverride("separation", 6);
        rightScroll.AddChild(_skillRows);

        var footer = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.End };
        footer.AddThemeConstantOverride("separation", 12);
        root.AddChild(footer);

        var rematchBtn = ThemeHelper.CreateAccentButton("調整配招再戰", ThemeHelper.PlayerAccent, Color.FromHtml("#1D383A"), 16);
        rematchBtn.Pressed += () =>
        {
            Visible = false;
            RematchRequested?.Invoke();
        };
        footer.AddChild(rematchBtn);

        _nextBtn = ThemeHelper.CreateAccentButton("挑戰下一關", ThemeHelper.GoldAccent, Color.FromHtml("#3C311D"), 16);
        _nextBtn.Pressed += () =>
        {
            Visible = false;
            NextStageRequested?.Invoke();
        };
        footer.AddChild(_nextBtn);

        _returnWorldBtn = ThemeHelper.CreateAccentButton("返回江湖地圖", ThemeHelper.GoldAccent, Color.FromHtml("#3C311D"), 16);
        _returnWorldBtn.Visible = false;
        _returnWorldBtn.Pressed += () =>
        {
            Visible = false;
            ReturnToWorldRequested?.Invoke();
        };
        footer.AddChild(_returnWorldBtn);
    }

    public void ShowResult(BattleResult result, bool hasNextStage, IReadOnlyList<string>? campaignSummary = null, bool isCampaignBattle = false)
    {
        var playerWon = result.Winner == TeamSide.Player;
        _headlineLabel.Text = playerWon ? "演武大勝！" : "惜敗退陣";
        _headlineLabel.AddThemeColorOverride("font_color", playerWon ? ThemeHelper.GoldAccent : ThemeHelper.EnemyAccent);
        _metaLabel.Text = $"歷時 {result.DurationSeconds:F1}s  |  總 Tick {result.TotalTicks}  |  種子 {result.Seed}";
        _nextBtn.Visible = !isCampaignBattle && hasNextStage;
        _returnWorldBtn.Visible = isCampaignBattle;
        if (campaignSummary is { Count: > 0 })
        {
            _campaignSummaryLabel.Text = string.Join("  |  ", campaignSummary);
            _campaignSummaryLabel.Visible = true;
        }
        else
        {
            _campaignSummaryLabel.Visible = false;
        }

        ClearChildren(_unitRows);
        ClearChildren(_skillRows);

        foreach (var u in result.UnitReports.Where(x => x.Team == TeamSide.Player).OrderByDescending(x => x.DamageDealt))
        {
            var box = new PanelContainer();
            box.AddThemeStyleboxOverride("panel", ThemeHelper.MakeBox(ThemeHelper.PanelAlt, ThemeHelper.BorderSubtle, 1, 6, 8));
            var v = new VBoxContainer();
            box.AddChild(v);

            var top = new Label { Text = $"{u.Name}  ({(u.Alive ? $"餘血 {(int)u.RemainingHp}" : "退場")})" };
            top.AddThemeFontSizeOverride("font_size", 15);
            v.AddChild(top);

            var detail = new Label
            {
                Text = $"輸出 {(int)u.DamageDealt} | 承傷 {(int)u.DamageTaken} | 援護 {(int)u.InterceptedDamage} | 治療 {(int)u.HealingDone} | 破韌 {u.GuardBreaksCaused} | 連攜 {u.SynergyTriggers}次"
            };
            detail.AddThemeFontSizeOverride("font_size", 12);
            detail.AddThemeColorOverride("font_color", ThemeHelper.TextMuted);
            v.AddChild(detail);

            _unitRows.AddChild(box);
        }

        foreach (var s in result.SkillReports.Where(x => x.Team == TeamSide.Player))
        {
            var box = new PanelContainer();
            box.AddThemeStyleboxOverride("panel", ThemeHelper.MakeBox(ThemeHelper.PanelAlt, ThemeHelper.BorderSubtle, 1, 6, 8));
            var v = new VBoxContainer();
            v.AddThemeConstantOverride("separation", 3);
            box.AddChild(v);

            var topRow = new HBoxContainer();
            v.AddChild(topRow);
            var nameLbl = new Label
            {
                Text = $"[{s.SourceCategory}] {s.SourceName}",
                SizeFlagsHorizontal = SizeFlags.ExpandFill
            };
            nameLbl.AddThemeFontSizeOverride("font_size", 14);
            topRow.AddChild(nameLbl);

            var pctLbl = new Label { Text = $"{s.DamageSharePercent:F1}%  ({(int)s.TotalDamage} 傷)" };
            pctLbl.AddThemeFontSizeOverride("font_size", 13);
            pctLbl.AddThemeColorOverride("font_color", ThemeHelper.GoldAccent);
            topRow.AddChild(pctLbl);

            var barColor = s.SourceCategory switch
            {
                "心法" => ThemeHelper.GoldAccent,
                "內功" => ThemeHelper.QiCyan,
                "流血" => ThemeHelper.BleedRed,
                "掌門" => Color.FromHtml("#B794F4"),
                _ => ThemeHelper.PlayerAccent
            };
            var bar = ThemeHelper.CreateBar(barColor, 8, 100);
            bar.Value = s.DamageSharePercent;
            v.AddChild(bar);

            var meta = new Label
            {
                Text = $"觸發 {s.TriggerCount} 次  |  削韌 {(int)s.TotalGuardDamage}  |  治療 {(int)s.TotalHealing}"
            };
            meta.AddThemeFontSizeOverride("font_size", 12);
            meta.AddThemeColorOverride("font_color", ThemeHelper.TextMuted);
            v.AddChild(meta);

            _skillRows.AddChild(box);
        }

        Visible = true;
    }

    private static void ClearChildren(Node parent)
    {
        foreach (var child in parent.GetChildren())
        {
            parent.RemoveChild(child);
            child.QueueFree();
        }
    }
}
