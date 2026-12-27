using Godot;
using JiaHu.Core.Battle;
using JiaHu.Core.Bridge;
using JiaHu.Core.Models;
using JiaHu.Core.Progression;

namespace JiaHu.Client;

public partial class ResultBreakdownPanel : ColorRect
{
    public event Action? RematchRequested;
    public event Action? NextStageRequested;
    public event Action? ReturnToWorldRequested;
    public event Action? GoToCultivationRequested;

    private PanelContainer _card = null!;
    private Label _headlineLabel = null!;
    private Label _metaLabel = null!;
    private HFlowContainer _spoilsFlow = null!;
    private PanelContainer _manualBannerPanel = null!;
    private Label _manualBannerLabel = null!;
    private PanelContainer _gearBannerPanel = null!;
    private Label _gearBannerLabel = null!;
    private Label _campaignSummaryLabel = null!;
    private PanelContainer _coachingPanel = null!;
    private Label _diagnosisTitleLabel = null!;
    private Label _mvpLabel = null!;
    private Label _threatLabel = null!;
    private HSeparator _coachingSeparator = null!;
    private VBoxContainer _coachingTipsBox = null!;
    private Button _playerViewBtn = null!;
    private Button _enemyViewBtn = null!;
    private Label _toggleCountLabel = null!;
    private Label _leftTitleLabel = null!;
    private Label _rightTitleLabel = null!;
    private VBoxContainer _unitRows = null!;
    private VBoxContainer _skillRows = null!;
    private Button _rematchBtn = null!;
    private Button _goCultBtn = null!;
    private Button _nextBtn = null!;
    private Button _returnWorldBtn = null!;

    private BattleResult? _lastResult;
    private PostBattleInsight? _lastInsight;
    private TeamSide _viewTeam = TeamSide.Player;

    public override void _Ready()
    {
        Color = new Color(0.04f, 0.05f, 0.07f, 0.82f);
        ThemeHelper.ApplyFullRect(this);
        Visible = false;
        ZIndex = 50;

        var center = new CenterContainer();
        ThemeHelper.ApplyFullRect(center);
        AddChild(center);

        _card = new PanelContainer();
        _card.AddThemeStyleboxOverride("panel", ThemeHelper.MakeBox(ThemeHelper.PanelBg, ThemeHelper.GoldAccent, 2, 12, 16));
        center.AddChild(_card);
        UpdateCardSize();

        if (GetViewport() is { } viewport)
            viewport.SizeChanged += UpdateCardSize;

        var root = new VBoxContainer();
        root.AddThemeConstantOverride("separation", 8);
        _card.AddChild(root);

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

        _spoilsFlow = new HFlowContainer { Visible = false };
        _spoilsFlow.AddThemeConstantOverride("h_separation", 8);
        _spoilsFlow.AddThemeConstantOverride("v_separation", 6);
        root.AddChild(_spoilsFlow);

        _manualBannerPanel = new PanelContainer { Visible = false };
        _manualBannerPanel.AddThemeStyleboxOverride("panel", ThemeHelper.MakeBox(ThemeHelper.PanelAlt, ThemeHelper.GoldAccent, 2, 6, 8));
        _manualBannerLabel = new Label { Text = "", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        _manualBannerLabel.AddThemeFontSizeOverride("font_size", 14);
        _manualBannerLabel.AddThemeColorOverride("font_color", ThemeHelper.GoldAccent);
        _manualBannerPanel.AddChild(_manualBannerLabel);
        root.AddChild(_manualBannerPanel);

        _gearBannerPanel = new PanelContainer { Visible = false };
        _gearBannerPanel.AddThemeStyleboxOverride("panel", ThemeHelper.MakeBox(ThemeHelper.PanelAlt, ThemeHelper.PlayerAccent, 2, 6, 8));
        _gearBannerLabel = new Label { Text = "", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        _gearBannerLabel.AddThemeFontSizeOverride("font_size", 14);
        _gearBannerLabel.AddThemeColorOverride("font_color", ThemeHelper.PlayerAccent);
        _gearBannerPanel.AddChild(_gearBannerLabel);
        root.AddChild(_gearBannerPanel);

        _campaignSummaryLabel = new Label { Text = "", AutowrapMode = TextServer.AutowrapMode.WordSmart, Visible = false };
        _campaignSummaryLabel.AddThemeFontSizeOverride("font_size", 14);
        _campaignSummaryLabel.AddThemeColorOverride("font_color", Color.FromHtml("#9AE6B4"));
        root.AddChild(_campaignSummaryLabel);

        _coachingPanel = new PanelContainer();
        _coachingPanel.AddThemeStyleboxOverride("panel", ThemeHelper.MakeBox(ThemeHelper.PanelAlt, ThemeHelper.BorderSubtle, 1, 8, 10));
        var coachingVBox = new VBoxContainer();
        coachingVBox.AddThemeConstantOverride("separation", 4);
        _coachingPanel.AddChild(coachingVBox);

        _diagnosisTitleLabel = new Label { Text = "✦ 戰果亮點" };
        _diagnosisTitleLabel.AddThemeFontSizeOverride("font_size", 15);
        _diagnosisTitleLabel.AddThemeColorOverride("font_color", ThemeHelper.GoldAccent);
        coachingVBox.AddChild(_diagnosisTitleLabel);

        var insightTopRow = new HBoxContainer();
        insightTopRow.AddThemeConstantOverride("separation", 16);
        coachingVBox.AddChild(insightTopRow);

        _mvpLabel = new Label
        {
            Text = "",
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        };
        _mvpLabel.AddThemeFontSizeOverride("font_size", 13);
        _mvpLabel.AddThemeColorOverride("font_color", ThemeHelper.GoldAccent);
        insightTopRow.AddChild(_mvpLabel);

        _threatLabel = new Label
        {
            Text = "",
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            HorizontalAlignment = HorizontalAlignment.Right,
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        };
        _threatLabel.AddThemeFontSizeOverride("font_size", 13);
        _threatLabel.AddThemeColorOverride("font_color", ThemeHelper.EnemyAccent);
        insightTopRow.AddChild(_threatLabel);

        _coachingSeparator = new HSeparator { Visible = false };
        _coachingSeparator.AddThemeStyleboxOverride("separator", new StyleBoxLine
        {
            Color = ThemeHelper.BorderSubtle with { A = 0.45f },
            Thickness = 1
        });
        coachingVBox.AddChild(_coachingSeparator);

        _coachingTipsBox = new VBoxContainer { Visible = false };
        _coachingTipsBox.AddThemeConstantOverride("separation", 2);
        coachingVBox.AddChild(_coachingTipsBox);
        root.AddChild(_coachingPanel);

        var toggleBar = new HBoxContainer();
        toggleBar.AddThemeConstantOverride("separation", 8);
        root.AddChild(toggleBar);

        _playerViewBtn = ThemeHelper.CreateAccentButton("我方戰績", ThemeHelper.PlayerAccent, Color.FromHtml("#1D383A"), 14);
        _playerViewBtn.Pressed += () => SwitchBreakdownTeam(TeamSide.Player);
        toggleBar.AddChild(_playerViewBtn);

        _enemyViewBtn = ThemeHelper.CreateAccentButton("敵方威脅", ThemeHelper.EnemyAccent, Color.FromHtml("#402124"), 14);
        _enemyViewBtn.Pressed += () => SwitchBreakdownTeam(TeamSide.Enemy);
        toggleBar.AddChild(_enemyViewBtn);

        _toggleCountLabel = new Label
        {
            Text = "",
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center
        };
        _toggleCountLabel.AddThemeFontSizeOverride("font_size", 12);
        _toggleCountLabel.AddThemeColorOverride("font_color", ThemeHelper.TextMuted);
        toggleBar.AddChild(_toggleCountLabel);

        var columns = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        columns.AddThemeConstantOverride("separation", 16);
        root.AddChild(columns);

        // Left: unit stats
        var leftPanel = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        leftPanel.AddThemeStyleboxOverride("panel", ThemeHelper.MakeBox(Color.FromHtml("#171C24"), ThemeHelper.BorderSubtle, 1, 8, 10));
        columns.AddChild(leftPanel);
        var leftVBox = new VBoxContainer();
        leftVBox.AddThemeConstantOverride("separation", 6);
        leftPanel.AddChild(leftVBox);
        _leftTitleLabel = new Label { Text = "我方弟子戰績統計" };
        _leftTitleLabel.AddThemeFontSizeOverride("font_size", 18);
        _leftTitleLabel.AddThemeColorOverride("font_color", ThemeHelper.PlayerAccent);
        leftVBox.AddChild(_leftTitleLabel);
        var leftScroll = new ScrollContainer
        {
            SizeFlagsVertical = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            VerticalScrollMode = ScrollContainer.ScrollMode.Auto
        };
        leftVBox.AddChild(leftScroll);
        _unitRows = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _unitRows.AddThemeConstantOverride("separation", 5);
        leftScroll.AddChild(_unitRows);

        // Right: skill & synergy contribution
        var rightPanel = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        rightPanel.AddThemeStyleboxOverride("panel", ThemeHelper.MakeBox(Color.FromHtml("#171C24"), ThemeHelper.BorderSubtle, 1, 8, 10));
        columns.AddChild(rightPanel);
        var rightVBox = new VBoxContainer();
        rightVBox.AddThemeConstantOverride("separation", 6);
        rightPanel.AddChild(rightVBox);
        _rightTitleLabel = new Label { Text = "我方武學／心法觸發與貢獻佔比" };
        _rightTitleLabel.AddThemeFontSizeOverride("font_size", 18);
        _rightTitleLabel.AddThemeColorOverride("font_color", ThemeHelper.GoldAccent);
        rightVBox.AddChild(_rightTitleLabel);
        var rightScroll = new ScrollContainer
        {
            SizeFlagsVertical = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            VerticalScrollMode = ScrollContainer.ScrollMode.Auto
        };
        rightVBox.AddChild(rightScroll);
        _skillRows = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _skillRows.AddThemeConstantOverride("separation", 5);
        rightScroll.AddChild(_skillRows);

        var footer = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.End };
        footer.AddThemeConstantOverride("separation", 12);
        root.AddChild(footer);

        _rematchBtn = ThemeHelper.CreateAccentButton("調整配招再戰", ThemeHelper.PlayerAccent, Color.FromHtml("#1D383A"), 16);
        _rematchBtn.FocusMode = FocusModeEnum.All;
        _rematchBtn.Pressed += () =>
        {
            Visible = false;
            RematchRequested?.Invoke();
        };
        footer.AddChild(_rematchBtn);

        _goCultBtn = ThemeHelper.CreateAccentButton("前往弟子養成", ThemeHelper.WarnAmber, Color.FromHtml("#3D2B19"), 16);
        _goCultBtn.Visible = false;
        _goCultBtn.Pressed += () =>
        {
            Visible = false;
            GoToCultivationRequested?.Invoke();
        };
        footer.AddChild(_goCultBtn);

        _nextBtn = ThemeHelper.CreateAccentButton("挑戰下一關", ThemeHelper.GoldAccent, Color.FromHtml("#3C311D"), 16);
        _nextBtn.FocusMode = FocusModeEnum.All;
        _nextBtn.Pressed += () =>
        {
            Visible = false;
            NextStageRequested?.Invoke();
        };
        footer.AddChild(_nextBtn);

        _returnWorldBtn = ThemeHelper.CreateAccentButton("返回江湖地圖", ThemeHelper.GoldAccent, Color.FromHtml("#3C311D"), 16);
        _returnWorldBtn.FocusMode = FocusModeEnum.All;
        _returnWorldBtn.Visible = false;
        _returnWorldBtn.Pressed += () =>
        {
            Visible = false;
            ReturnToWorldRequested?.Invoke();
        };
        footer.AddChild(_returnWorldBtn);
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
        if (vp.X <= 0 || vp.Y <= 0)
            vp = new Vector2(1920, 1080);

        var maxW = Math.Max(640f, vp.X - 64f);
        var maxH = Math.Max(520f, vp.Y - 64f);
        _card.CustomMinimumSize = new Vector2(
            Math.Clamp(maxW, Math.Min(960f, maxW), 1560f),
            Math.Clamp(maxH, Math.Min(620f, maxH), 940f));
    }

    public void ShowResult(
        BattleResult result,
        bool hasNextStage,
        IReadOnlyList<string>? campaignSummary = null,
        bool isCampaignBattle = false,
        IReadOnlyList<SlotAssignment>? playerSlots = null,
        GameCatalog? catalog = null,
        BattleCampaignOutcome? campaignOutcome = null)
    {
        UpdateCardSize();
        _lastResult = result;
        _lastInsight = BattleInsightAnalyzer.AnalyzeResult(result, playerSlots, catalog);
        _viewTeam = TeamSide.Player;

        var playerWon = result.Winner == TeamSide.Player;
        _headlineLabel.Text = playerWon ? "演武大勝！" : "惜敗退陣";
        _headlineLabel.AddThemeColorOverride("font_color", playerWon ? ThemeHelper.GoldAccent : ThemeHelper.EnemyAccent);
        _metaLabel.Text = $"歷時 {result.DurationSeconds:F1}s  |  總 Tick {result.TotalTicks}  |  種子 {result.Seed}";
        _nextBtn.Visible = !isCampaignBattle && hasNextStage;
        _returnWorldBtn.Visible = isCampaignBattle;
        _goCultBtn.Visible = isCampaignBattle && !playerWon;

        // Style Diagnosis Hero Card based on Win / Loss
        if (!playerWon)
        {
            var fallenCount = result.UnitReports.Count(u => u.Team == TeamSide.Player && !u.Alive);
            var primaryReason = _lastInsight.CoachingTips.FirstOrDefault() ?? _lastInsight.TopEnemyThreat;
            _coachingPanel.AddThemeStyleboxOverride("panel", ThemeHelper.MakeBox(Color.FromHtml("#26181C"), ThemeHelper.EnemyAccent, 2, 8, 10));
            _diagnosisTitleLabel.Text = fallenCount > 0
                ? $"⚠ 敗因診斷（我方 {fallenCount} 人退場）— {primaryReason}"
                : $"⚠ 敗因診斷 — {primaryReason}";
            _diagnosisTitleLabel.AddThemeColorOverride("font_color", ThemeHelper.BleedRed);
        }
        else
        {
            _coachingPanel.AddThemeStyleboxOverride("panel", ThemeHelper.MakeBox(ThemeHelper.PanelAlt, ThemeHelper.PlayerAccent, 1, 8, 10));
            _diagnosisTitleLabel.Text = "✦ 戰果亮點與復盤建議";
            _diagnosisTitleLabel.AddThemeColorOverride("font_color", ThemeHelper.GoldAccent);
        }
        var primaryBtn = _returnWorldBtn.Visible ? _returnWorldBtn : (_nextBtn.Visible ? _nextBtn : _rematchBtn);
        Callable.From(() =>
        {
            if (IsInstanceValid(primaryBtn) && primaryBtn.IsInsideTree() && primaryBtn.Visible)
                primaryBtn.GrabFocus();
        }).CallDeferred();

        ClearChildren(_spoilsFlow);
        _spoilsFlow.Visible = false;
        _manualBannerPanel.Visible = false;
        _gearBannerPanel.Visible = false;

        var summaryLines = campaignSummary ?? campaignOutcome?.SummaryLines;
        if (campaignOutcome is not null && campaignOutcome.Victory)
        {
            var chips = new List<(string Text, Color Color)>();
            void AddLootChip(string label, int val, string hex)
            {
                if (val <= 0) return;
                chips.Add(($"{label} +{val}", Color.FromHtml(hex)));
            }

            AddLootChip("銀兩", campaignOutcome.SilverGained, "#E6B85C");
            AddLootChip("礦材", campaignOutcome.OreGained, "#9AA6B8");
            AddLootChip("藥材", campaignOutcome.HerbGained, "#68D391");
            AddLootChip("殘卷", campaignOutcome.ScrollGained, "#4FC3F7");
            AddLootChip("破境丹", campaignOutcome.PillsGained, "#B794F4");
            AddLootChip("聲望", campaignOutcome.ReputationGained, "#F6AD55");

            if (chips.Count > 0)
            {
                var headerLbl = new Label
                {
                    Text = "獲得戰利品：",
                    VerticalAlignment = VerticalAlignment.Center
                };
                headerLbl.AddThemeFontSizeOverride("font_size", 14);
                headerLbl.AddThemeColorOverride("font_color", ThemeHelper.TextMuted);
                _spoilsFlow.AddChild(headerLbl);

                foreach (var (text, col) in chips)
                {
                    var pill = new PanelContainer();
                    pill.AddThemeStyleboxOverride("panel", ThemeHelper.MakeBox(ThemeHelper.PanelAlt, col, 1, 6, 8));
                    var lbl = new Label { Text = text };
                    lbl.AddThemeFontSizeOverride("font_size", 14);
                    lbl.AddThemeColorOverride("font_color", col);
                    pill.AddChild(lbl);
                    _spoilsFlow.AddChild(pill);
                }
                _spoilsFlow.Visible = true;
            }

            if (!string.IsNullOrEmpty(campaignOutcome.UnlockedManualId))
            {
                var tier = campaignOutcome.UnlockedManualTier ?? MartialTier.Basic;
                var tierLabel = DiscipleProgressionService.GetMartialTierDisplayName(tier);
                var tierColor = Color.FromHtml(DiscipleProgressionService.GetMartialTierColorHex(tier));
                var manualName = campaignOutcome.UnlockedManualName ?? campaignOutcome.UnlockedManualId;
                _manualBannerPanel.AddThemeStyleboxOverride("panel", ThemeHelper.MakeBox(ThemeHelper.PanelAlt, tierColor, 2, 6, 8));
                _manualBannerLabel.Text = $"繳獲秘籍！[{tierLabel}] 《{manualName}》已收錄藏經閣";
                _manualBannerLabel.AddThemeColorOverride("font_color", tierColor);
                _manualBannerPanel.Visible = true;
            }

            if (!string.IsNullOrEmpty(campaignOutcome.DroppedEquipmentName))
            {
                var rarity = campaignOutcome.DroppedEquipmentRarity ?? ItemRarity.Common;
                var rarityLabel = DiscipleProgressionService.GetItemRarityDisplayName(rarity);
                var rarityColor = Color.FromHtml(DiscipleProgressionService.GetItemRarityColorHex(rarity));
                var affixSuffix = !string.IsNullOrWhiteSpace(campaignOutcome.DroppedEquipmentAffixSummary)
                    ? $"  ·  {campaignOutcome.DroppedEquipmentAffixSummary}"
                    : "";
                _gearBannerPanel.AddThemeStyleboxOverride("panel", ThemeHelper.MakeBox(ThemeHelper.PanelAlt, rarityColor, 2, 6, 8));
                _gearBannerLabel.Text = $"繳獲裝備！[{rarityLabel}] 《{campaignOutcome.DroppedEquipmentName}》{affixSuffix}";
                _gearBannerLabel.AddThemeColorOverride("font_color", rarityColor);
                _gearBannerPanel.Visible = true;
            }

            var nonLootLines = summaryLines?
                .Where(line =>
                    !line.StartsWith("獲得戰利品：")
                    && !line.StartsWith("意外繳獲")
                    && !line.StartsWith("繳獲戰利品裝備：")
                    && !line.StartsWith("原定秘籍已收錄"))
                .ToList();
            if (nonLootLines is { Count: > 0 })
            {
                _campaignSummaryLabel.Text = string.Join("  |  ", nonLootLines);
                _campaignSummaryLabel.AddThemeColorOverride("font_color", ThemeHelper.TextMuted);
                _campaignSummaryLabel.Visible = true;
            }
            else
            {
                _campaignSummaryLabel.Visible = false;
            }
        }
        else if (summaryLines is { Count: > 0 })
        {
            _campaignSummaryLabel.Text = string.Join("  |  ", summaryLines);
            _campaignSummaryLabel.AddThemeColorOverride("font_color", playerWon ? Color.FromHtml("#9AE6B4") : ThemeHelper.TextMuted);
            _campaignSummaryLabel.Visible = true;
        }
        else
        {
            _campaignSummaryLabel.Visible = false;
        }

        _mvpLabel.Text = _lastInsight.MvpSummary;
        _threatLabel.Text = _lastInsight.TopEnemyThreat;

        ClearChildren(_coachingTipsBox);
        var rawTips = _lastInsight.CoachingTips.Take(4).ToList();
        var tips = !playerWon && rawTips.Count > 0 ? rawTips.Skip(1).ToList() : rawTips;
        _coachingSeparator.Visible = tips.Count > 0;
        _coachingTipsBox.Visible = tips.Count > 0;
        if (tips.Count > 0)
        {
            var tipHeader = new Label { Text = "復盤建議" };
            tipHeader.AddThemeFontSizeOverride("font_size", 11);
            tipHeader.AddThemeColorOverride("font_color", ThemeHelper.TextMuted);
            _coachingTipsBox.AddChild(tipHeader);

            foreach (var tip in tips)
            {
                var isHighlight = tip.Contains("未觸發心法", StringComparison.Ordinal)
                    || tip.Contains("破韌", StringComparison.Ordinal)
                    || tip.Contains("高危", StringComparison.Ordinal);

                var row = new HBoxContainer();
                row.AddThemeConstantOverride("separation", 4);

                var bullet = new Label { Text = "•" };
                bullet.AddThemeFontSizeOverride("font_size", 12);
                bullet.AddThemeColorOverride("font_color", isHighlight ? ThemeHelper.GoldAccent : ThemeHelper.PlayerAccent);
                bullet.VerticalAlignment = VerticalAlignment.Top;
                row.AddChild(bullet);

                var textLbl = new Label
                {
                    Text = tip,
                    SizeFlagsHorizontal = SizeFlags.ExpandFill,
                    AutowrapMode = TextServer.AutowrapMode.WordSmart
                };
                textLbl.AddThemeFontSizeOverride("font_size", 12);
                textLbl.AddThemeColorOverride("font_color", ThemeHelper.TextMain with { A = 0.88f });
                row.AddChild(textLbl);

                _coachingTipsBox.AddChild(row);
            }
        }

        RenderTeamBreakdown();
        Visible = true;
    }

    private void SwitchBreakdownTeam(TeamSide team)
    {
        if (_lastResult is null) return;
        _viewTeam = team;
        RenderTeamBreakdown();
    }

    private void RenderTeamBreakdown()
    {
        if (_lastResult is null) return;

        var isPlayer = _viewTeam == TeamSide.Player;
        _leftTitleLabel.Text = isPlayer ? "我方弟子戰績統計" : "敵方單位威脅統計";
        _leftTitleLabel.AddThemeColorOverride("font_color", isPlayer ? ThemeHelper.PlayerAccent : ThemeHelper.EnemyAccent);
        _rightTitleLabel.Text = isPlayer ? "我方武學／心法觸發與貢獻佔比" : "敵方武學／心法觸發與傷害佔比";
        _rightTitleLabel.AddThemeColorOverride("font_color", isPlayer ? ThemeHelper.GoldAccent : ThemeHelper.EnemyAccent);

        _playerViewBtn.Modulate = isPlayer ? Colors.White : new Color(0.65f, 0.65f, 0.65f, 0.85f);
        _enemyViewBtn.Modulate = isPlayer ? new Color(0.65f, 0.65f, 0.65f, 0.85f) : Colors.White;

        ClearChildren(_unitRows);
        ClearChildren(_skillRows);

        var units = isPlayer
            ? _lastResult.UnitReports.Where(x => x.Team == TeamSide.Player).OrderByDescending(x => x.DamageDealt).ToList()
            : (_lastInsight?.EnemyUnits ?? _lastResult.UnitReports.Where(x => x.Team == TeamSide.Enemy).OrderByDescending(x => x.DamageDealt).ToList());

        var skills = isPlayer
            ? _lastResult.SkillReports.Where(x => x.Team == TeamSide.Player).ToList()
            : (_lastInsight?.EnemySkills ?? _lastResult.SkillReports.Where(x => x.Team == TeamSide.Enemy).OrderByDescending(x => x.TotalDamage).ToList());

        _toggleCountLabel.Text = $"共 {units.Count} 名單位 · {skills.Count} 項武學／心法貢獻";

        var maxUnitDmg = units.Count > 0 ? Math.Max(1.0, units.Max(x => x.DamageDealt)) : 1.0;
        var softGreen = Color.FromHtml("#68D391");

        foreach (var u in units)
        {
            var box = new PanelContainer();
            box.AddThemeStyleboxOverride("panel", ThemeHelper.MakeBox(ThemeHelper.PanelAlt, ThemeHelper.BorderSubtle, 1, 6, 6));
            var v = new VBoxContainer();
            v.AddThemeConstantOverride("separation", 3);
            box.AddChild(v);

            var topRow = new HBoxContainer();
            topRow.AddThemeConstantOverride("separation", 8);
            v.AddChild(topRow);

            var nameLbl = new Label { Text = u.Name };
            nameLbl.AddThemeFontSizeOverride("font_size", 14);
            nameLbl.AddThemeColorOverride("font_color", u.Alive ? ThemeHelper.TextMain : ThemeHelper.EnemyAccent);
            topRow.AddChild(nameLbl);

            var hpRatio = u.MaxHp > 0 ? u.RemainingHp / u.MaxHp : 1.0;
            var statusLbl = new Label
            {
                Text = u.Alive ? $"餘血 {(int)u.RemainingHp}" : "退場",
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                VerticalAlignment = VerticalAlignment.Center
            };
            statusLbl.AddThemeFontSizeOverride("font_size", 12);
            statusLbl.AddThemeColorOverride("font_color", !u.Alive
                ? ThemeHelper.EnemyAccent
                : (hpRatio >= 0.5 ? softGreen : ThemeHelper.GoldAccent));
            topRow.AddChild(statusLbl);

            var dmgLbl = new Label { Text = $"輸出 {(int)u.DamageDealt}" };
            dmgLbl.AddThemeFontSizeOverride("font_size", 13);
            dmgLbl.AddThemeColorOverride("font_color", isPlayer ? ThemeHelper.GoldAccent : ThemeHelper.EnemyAccent);
            topRow.AddChild(dmgLbl);

            var bar = ThemeHelper.CreateBar(isPlayer ? ThemeHelper.PlayerAccent : ThemeHelper.EnemyAccent, 5, 100);
            bar.Value = (u.DamageDealt / maxUnitDmg) * 100.0;
            v.AddChild(bar);

            var shieldPart = u.ShieldAbsorbed >= 1.0 ? $" | 護盾吸收 {(int)u.ShieldAbsorbed}" : "";
            var detail = new Label
            {
                Text = $"承傷 {(int)u.DamageTaken}{shieldPart} | 援護 {(int)u.InterceptedDamage} | 治療 {(int)u.HealingDone} | 破韌 {u.GuardBreaksCaused} | 連攜 {u.SynergyTriggers}次",
                AutowrapMode = TextServer.AutowrapMode.WordSmart
            };
            detail.AddThemeFontSizeOverride("font_size", 12);
            detail.AddThemeColorOverride("font_color", ThemeHelper.TextMuted);
            v.AddChild(detail);

            _unitRows.AddChild(box);
        }

        foreach (var s in skills)
        {
            var box = new PanelContainer();
            box.AddThemeStyleboxOverride("panel", ThemeHelper.MakeBox(ThemeHelper.PanelAlt, ThemeHelper.BorderSubtle, 1, 6, 6));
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
                _ => isPlayer ? ThemeHelper.PlayerAccent : ThemeHelper.EnemyAccent
            };
            var bar = ThemeHelper.CreateBar(barColor, 6, 100);
            bar.Value = s.DamageSharePercent;
            v.AddChild(bar);

            var meta = new Label
            {
                Text = $"觸發 {s.TriggerCount} 次  |  削韌 {(int)s.TotalGuardDamage}  |  治療 {(int)s.TotalHealing}",
                AutowrapMode = TextServer.AutowrapMode.WordSmart
            };
            meta.AddThemeFontSizeOverride("font_size", 12);
            meta.AddThemeColorOverride("font_color", ThemeHelper.TextMuted);
            v.AddChild(meta);

            _skillRows.AddChild(box);
        }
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
