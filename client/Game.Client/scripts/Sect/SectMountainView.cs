using Godot;
using JiaHu.Core.Campaign;
using JiaHu.Core.Progression;

namespace JiaHu.Client;

public partial class SectMountainView : Control
{
    public event Action? StateChanged;

    private ConstructionCatalog _catalog = null!;
    private CampaignEngine _engine = null!;
    private GameState _state = null!;
    private int _selectedX = 1;
    private int _selectedY = 1;
    private (int X, int Y)? _recommendedTile;

    private SectGridCanvas _gridCanvas = null!;
    private Label _feedbackLabel = null!;
    private PanelContainer _kpiHallsPill = null!;
    private Label _kpiHallsLabel = null!;
    private PanelContainer _kpiEconPill = null!;
    private Label _kpiEconLabel = null!;
    private Label _kpiSynLabel = null!;
    private Label _tileTitleLabel = null!;
    private Label _tileHintLabel = null!;
    private VBoxContainer _tileActionsBox = null!;
    private RichTextLabel _synergySummary = null!;

    public override void _Ready()
    {
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        SizeFlagsVertical = SizeFlags.ExpandFill;
        BuildUi();
    }

    public void Initialize(ConstructionCatalog catalog, CampaignEngine engine, GameState state)
    {
        _catalog = catalog;
        _engine = engine;
        _state = state;
        ResetDefaultSelectedTile();
        RefreshAll();
    }

    public void BindState(GameState state)
    {
        _state = state;
        ResetDefaultSelectedTile();
        RefreshAll();
    }

    public void SetRecommendedTile(int? x, int? y)
    {
        _recommendedTile = x is int rx && y is int ry ? (rx, ry) : null;
        if (_state is not null && _catalog is not null && _gridCanvas is not null)
        {
            _gridCanvas.Bind(_catalog, _engine, _state, _selectedX, _selectedY, _recommendedTile);
        }
    }

    private void ResetDefaultSelectedTile()
    {
        var t11 = _state.Sect.MountainGrid.GetTile(1, 1);
        if (t11 is { Cleared: true, BuildingDefId: null })
        {
            _selectedX = 1;
            _selectedY = 1;
        }
    }

    private void BuildUi()
    {
        var root = new VBoxContainer();
        ThemeHelper.ApplyFullRect(root);
        root.AddThemeConstantOverride("separation", 8);
        AddChild(root);

        // Structured KPI Header Bar
        var kpiPanel = new PanelContainer();
        kpiPanel.AddThemeStyleboxOverride("panel", ThemeHelper.MakeBox(ThemeHelper.PanelBg, ThemeHelper.BorderSubtle, 1, 8, 8));
        root.AddChild(kpiPanel);
        var kpiRow = new HBoxContainer();
        kpiRow.AddThemeConstantOverride("separation", 10);
        kpiPanel.AddChild(kpiRow);

        _feedbackLabel = new Label
        {
            Text = "白手起家：點擊 6×4 山門地塊建造堂口與輔助設施，相鄰建築或天然靈地將觸發風水金線加成！",
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            VerticalAlignment = VerticalAlignment.Center,
            ClipText = true,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis
        };
        _feedbackLabel.AddThemeFontSizeOverride("font_size", 13);
        _feedbackLabel.AddThemeColorOverride("font_color", ThemeHelper.TextMuted);
        kpiRow.AddChild(_feedbackLabel);

        (_kpiHallsPill, _kpiHallsLabel) = ThemeHelper.CreateBadgePill("核心堂口 0/6", ThemeHelper.GoldAccent, Color.FromHtml("#262015"), 12);
        kpiRow.AddChild(_kpiHallsPill);

        (_kpiEconPill, _kpiEconLabel) = ThemeHelper.CreateBadgePill("每旬銀+0 · 月俸-0", ThemeHelper.SuccessGreen, Color.FromHtml("#182820"), 12);
        kpiRow.AddChild(_kpiEconPill);

        var (synPill, synLbl) = ThemeHelper.CreateBadgePill("風水羈絆 0 條", ThemeHelper.PlayerAccent, Color.FromHtml("#162628"), 12);
        _kpiSynLabel = synLbl;
        kpiRow.AddChild(synPill);

        var cols = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        cols.AddThemeConstantOverride("separation", 12);
        root.AddChild(cols);

        // Left: 6x4 Grid Canvas + Legend
        var leftCol = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsStretchRatio = 1.55f, SizeFlagsVertical = SizeFlags.ExpandFill };
        leftCol.AddThemeConstantOverride("separation", 6);
        cols.AddChild(leftCol);

        var gridPanel = new PanelContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        gridPanel.AddThemeStyleboxOverride("panel", ThemeHelper.MakeBox(Color.FromHtml("#141820"), ThemeHelper.BorderSubtle, 2, 10, 4));
        leftCol.AddChild(gridPanel);
        _gridCanvas = new SectGridCanvas();
        _gridCanvas.TileSelected += (x, y) =>
        {
            _selectedX = x;
            _selectedY = y;
            _gridCanvas.SetPreviewBuilding(null);
            RefreshInspector();
        };
        gridPanel.AddChild(_gridCanvas);

        var legend = new Label
        {
            Text = "圖例：■ 藍底=靈泉  ■ 琥珀=礦脈  ■ 翠綠=竹林  ■ 荒石=可開墾(+4礦)  │  金框=核心堂口  青框=輔助設施  金線=已啟動  虛線=預覽羈絆",
            HorizontalAlignment = HorizontalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        };
        legend.AddThemeFontSizeOverride("font_size", 12);
        legend.AddThemeColorOverride("font_color", ThemeHelper.TextMuted);
        leftCol.AddChild(legend);

        // Right: Tile Inspector + Synergy Summary
        var rightCol = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsStretchRatio = 1.0f, SizeFlagsVertical = SizeFlags.ExpandFill };
        rightCol.AddThemeConstantOverride("separation", 10);
        cols.AddChild(rightCol);

        var inspPanel = new PanelContainer { SizeFlagsVertical = SizeFlags.ExpandFill, SizeFlagsStretchRatio = 1.6f };
        inspPanel.AddThemeStyleboxOverride("panel", ThemeHelper.MakeBox(ThemeHelper.PanelBg, ThemeHelper.GoldAccent, 1, 8, 12));
        rightCol.AddChild(inspPanel);
        var inspVBox = new VBoxContainer();
        inspVBox.AddThemeConstantOverride("separation", 6);
        inspPanel.AddChild(inspVBox);

        _tileTitleLabel = new Label { Text = "" };
        _tileTitleLabel.AddThemeFontSizeOverride("font_size", 18);
        _tileTitleLabel.AddThemeColorOverride("font_color", ThemeHelper.GoldAccent);
        inspVBox.AddChild(_tileTitleLabel);

        _tileHintLabel = new Label { Text = "", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        _tileHintLabel.AddThemeFontSizeOverride("font_size", 12);
        _tileHintLabel.AddThemeColorOverride("font_color", ThemeHelper.TextMuted);
        inspVBox.AddChild(_tileHintLabel);

        var scroll = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        inspVBox.AddChild(scroll);
        _tileActionsBox = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _tileActionsBox.AddThemeConstantOverride("separation", 6);
        scroll.AddChild(_tileActionsBox);

        var synPanel = new PanelContainer { SizeFlagsVertical = SizeFlags.ExpandFill, SizeFlagsStretchRatio = 0.85f };
        synPanel.AddThemeStyleboxOverride("panel", ThemeHelper.MakeBox(ThemeHelper.PanelAlt, ThemeHelper.PlayerAccent, 1, 8, 10));
        rightCol.AddChild(synPanel);
        var synVBox = new VBoxContainer();
        synVBox.AddThemeConstantOverride("separation", 4);
        synPanel.AddChild(synVBox);
        var synTitle = new Label { Text = "目前風水羈絆與額外產出總覽" };
        synTitle.AddThemeFontSizeOverride("font_size", 15);
        synTitle.AddThemeColorOverride("font_color", ThemeHelper.PlayerAccent);
        synVBox.AddChild(synTitle);
        _synergySummary = new RichTextLabel { BbcodeEnabled = true, SizeFlagsVertical = SizeFlags.ExpandFill };
        synVBox.AddChild(_synergySummary);
    }

    public void RefreshAll()
    {
        if (_state is null || _catalog is null) return;
        _gridCanvas.SetPreviewBuilding(null);
        _gridCanvas.Bind(_catalog, _engine, _state, _selectedX, _selectedY, _recommendedTile);
        RefreshInspector();
        RefreshSynergySummary();
    }

    public void SelectTile(int x, int y)
    {
        _selectedX = x;
        _selectedY = y;
        RefreshAll();
    }

    private void RefreshInspector()
    {
        ClearChildren(_tileActionsBox);
        var tile = _state.Sect.MountainGrid.GetTile(_selectedX, _selectedY);
        if (tile is null) return;

        var terrainName = SectGridCanvas.GetTerrainDisplayName(tile.Terrain);
        _tileHintLabel.AddThemeColorOverride("font_color", ThemeHelper.TextMuted);
        if (!tile.Cleared)
        {
            _tileTitleLabel.Text = $"地塊 ({tile.X},{tile.Y}) · {terrainName}";
            _tileHintLabel.Text = "此處堆滿荒石，開墾後可變為可建造平地並額外回收 4 份精鐵礦材。";
            var canClear = _state.Sect.Resources.Silver >= CampaignEngine.BoulderClearSilverCost;
            var clearText = $"開墾荒石 (-{CampaignEngine.BoulderClearSilverCost} 銀兩 / +4 礦材)";
            if (!canClear)
                clearText += $" · 缺 {CampaignEngine.BoulderClearSilverCost - _state.Sect.Resources.Silver}銀";
            var clearBtn = ThemeHelper.CreateAccentButton(clearText, ThemeHelper.GoldAccent, Color.FromHtml("#3C311D"), 14);
            clearBtn.Disabled = !canClear;
            clearBtn.Pressed += () => Notify(_engine.ClearMountainBoulders(_state, tile.X, tile.Y));
            _tileActionsBox.AddChild(clearBtn);
            return;
        }

        if (tile.BuildingDefId is not null)
        {
            var def = _catalog.GetBuilding(tile.BuildingDefId);
            _tileTitleLabel.Text = $"({tile.X},{tile.Y}) 【{def.Name}】 Lv.{tile.Level}/{def.MaxLevel}";
            _tileHintLabel.Text = $"{def.Description}\n地形：{terrainName}";

            var canUp = tile.Level < def.MaxLevel;
            var upText = "已達最高等級";
            var upAffordable = false;
            if (canUp)
            {
                var silverCost = def.UpgradeSilverCosts[tile.Level];
                var oreCost = def.UpgradeOreCosts[tile.Level];
                var shortage = FormatResourceShortage(silverCost, oreCost);
                upAffordable = shortage.Length == 0;
                upText = $"升級至 Lv.{tile.Level + 1} ({silverCost}銀 / {oreCost}礦)";
                if (!upAffordable)
                    upText += $" · 缺 {shortage}";
            }
            var upBtn = ThemeHelper.CreateAccentButton(upText, ThemeHelper.PlayerAccent, Color.FromHtml("#1D383A"), 14);
            upBtn.Disabled = !canUp || !upAffordable;
            upBtn.Pressed += () => Notify(_engine.UpgradeTileBuilding(_state, tile.X, tile.Y));
            _tileActionsBox.AddChild(upBtn);

            if (canUp)
            {
                var previewLbl = new Label
                {
                    Text = $"升級效果：{_engine.GetBuildingUpgradeEffectPreview(def.Id, tile.Level, tile.Level + 1)}",
                    AutowrapMode = TextServer.AutowrapMode.WordSmart
                };
                previewLbl.AddThemeFontSizeOverride("font_size", 12);
                previewLbl.AddThemeColorOverride("font_color", Color.FromHtml("#68D391"));
                _tileActionsBox.AddChild(previewLbl);
            }

            if (def.IsCoreHall && _state.Sect.Halls.TryGetValue(def.Id, out var hs))
            {
                var headLbl = new Label { Text = "指派堂主（基礎效率 +10% + 特質加成）" };
                headLbl.AddThemeFontSizeOverride("font_size", 12);
                headLbl.AddThemeColorOverride("font_color", ThemeHelper.GoldAccent);
                _tileActionsBox.AddChild(headLbl);

                var headOpt = new OptionButton();
                headOpt.AddItem("堂主：無");
                var alive = _state.Disciples.Where(d => d.InjuryStatus != InjuryStatus.Dead).ToList();
                var selIdx = 0;
                for (var i = 0; i < alive.Count; i++)
                {
                    headOpt.AddItem($"堂主：{_engine.GetHallHeadCandidateLabel(def.Id, alive[i])}");
                    if (hs.HeadDiscipleId == alive[i].Id) selIdx = i + 1;
                }
                headOpt.Selected = selIdx;
                var hid = def.Id;
                headOpt.ItemSelected += idx =>
                {
                    var did = idx == 0 ? null : alive[(int)idx - 1].Id;
                    Notify(_engine.AssignHallHead(_state, hid, did));
                };
                _tileActionsBox.AddChild(headOpt);

                var hasActiveHead = hs.HeadDiscipleId is not null
                    && alive.Any(d => d.Id == hs.HeadDiscipleId);
                var headEffectLbl = new Label
                {
                    Text = _engine.GetHallHeadEffectSummary(_state, def.Id),
                    AutowrapMode = TextServer.AutowrapMode.WordSmart
                };
                headEffectLbl.AddThemeFontSizeOverride("font_size", 11);
                headEffectLbl.AddThemeColorOverride("font_color", hasActiveHead ? Color.FromHtml("#68D391") : ThemeHelper.TextMuted);
                _tileActionsBox.AddChild(headEffectLbl);
            }

            if (def.Id != "MainHall")
            {
                var demoBtn = new Button { Text = $"拆除退還半價 (+{def.BuildSilverCost / 2}銀 / +{def.BuildOreCost / 2}礦)" };
                demoBtn.Pressed += () => Notify(_engine.DemolishTileBuilding(_state, tile.X, tile.Y));
                _tileActionsBox.AddChild(demoBtn);
            }
            return;
        }

        _tileTitleLabel.Text = $"空地 ({tile.X},{tile.Y}) · {terrainName}";
        _tileHintLabel.Text = "可在此建造核心堂口（解鎖對應功能）或輔助設施（湊風水加成）。";
        var terrainSyns = _engine.GetTerrainSynergies(tile.Terrain);
        if (terrainSyns.Count > 0)
        {
            var synNames = string.Join("、", terrainSyns.Select(s => $"【{s.Name}】"));
            _tileHintLabel.Text += $"\n★ 天然靈地提示：{terrainName}的風水加成（{synNames}）需將對應建築蓋在「相鄰」地塊才會觸發，直接蓋在此格不會啟用！";
            _tileHintLabel.AddThemeColorOverride("font_color", Color.FromHtml("#E6B85C"));
        }

        var buildCandidates = _catalog.Buildings
            .Select(def => (
                Def: def,
                BuiltCount: _state.Sect.MountainGrid.Tiles.Count(t => t.BuildingDefId == def.Id),
                PreviewSyns: _engine.PreviewBuildSynergyDetails(_state, tile.X, tile.Y, def.Id)))
            .Where(x => x.BuiltCount < x.Def.MaxCount)
            .OrderByDescending(x => x.PreviewSyns.Count > 0)
            .ThenByDescending(x => x.Def.IsCoreHall)
            .ThenBy(x => x.Def.BuildSilverCost)
            .ToList();

        foreach (var (def, builtCount, previewSyns) in buildCandidates)
        {
            var card = new PanelContainer();
            card.AddThemeStyleboxOverride("panel", ThemeHelper.MakeBox(
                ThemeHelper.PanelAlt,
                previewSyns.Count > 0 ? Color.FromHtml("#68D391") : (def.IsCoreHall ? ThemeHelper.GoldAccent : ThemeHelper.BorderSubtle),
                previewSyns.Count > 0 || def.IsCoreHall ? 2 : 1, 6, 8));
            var v = new VBoxContainer();
            v.AddThemeConstantOverride("separation", 3);
            card.AddChild(v);

            var top = new HBoxContainer();
            top.AddThemeConstantOverride("separation", 6);
            v.AddChild(top);
            var tag = def.IsCoreHall ? "[核心]" : $"[輔助 {builtCount}/{def.MaxCount}]";
            var lbl = new Label
            {
                Text = $"{tag} {def.Name}",
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                ClipText = true,
                TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis
            };
            lbl.AddThemeFontSizeOverride("font_size", 15);
            lbl.AddThemeColorOverride("font_color", def.IsCoreHall ? ThemeHelper.GoldAccent : ThemeHelper.TextMain);
            top.AddChild(lbl);

            if (previewSyns.Count > 0)
            {
                var (synBadge, _) = ThemeHelper.CreateBadgePill($"★+{previewSyns.Count}風水", ThemeHelper.SuccessGreen, Color.FromHtml("#182820"), 11);
                top.AddChild(synBadge);
            }

            var buildSilverCost = _engine.GetBuildSilverCost(_state, def);
            var buildShortage = FormatResourceShortage(buildSilverCost, def.BuildOreCost);
            var canBuild = buildShortage.Length == 0;
            var discountTag = buildSilverCost < def.BuildSilverCost
                ? $" (省{def.BuildSilverCost - buildSilverCost}銀)"
                : "";
            var actionRow = new HBoxContainer();
            actionRow.AddThemeConstantOverride("separation", 8);
            v.AddChild(actionRow);

            var costLbl = new Label
            {
                Text = canBuild
                    ? $"{buildSilverCost}銀 / {def.BuildOreCost}礦{discountTag} · ✓ 資源充足"
                    : $"{buildSilverCost}銀 / {def.BuildOreCost}礦{discountTag} · ✗ 缺 {buildShortage}",
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                VerticalAlignment = VerticalAlignment.Center,
                AutowrapMode = TextServer.AutowrapMode.WordSmart
            };
            costLbl.AddThemeFontSizeOverride("font_size", 12);
            costLbl.AddThemeColorOverride("font_color", canBuild ? ThemeHelper.SuccessGreen : ThemeHelper.BleedRed);
            actionRow.AddChild(costLbl);

            var buildBtn = ThemeHelper.CreateAccentButton("建造", canBuild ? ThemeHelper.GoldAccent : ThemeHelper.BorderSubtle, canBuild ? Color.FromHtml("#3C311D") : ThemeHelper.PanelBg, 13);
            buildBtn.CustomMinimumSize = new Vector2(82, 0);
            buildBtn.Disabled = !canBuild;
            var bid = def.Id;
            buildBtn.Pressed += () => Notify(_engine.BuildStructureOnTile(_state, tile.X, tile.Y, bid));
            buildBtn.MouseEntered += () => _gridCanvas.SetPreviewBuilding(bid);
            buildBtn.MouseExited += () => _gridCanvas.SetPreviewBuilding(null);
            actionRow.AddChild(buildBtn);

            card.MouseEntered += () => _gridCanvas.SetPreviewBuilding(bid);
            card.MouseExited += () => _gridCanvas.SetPreviewBuilding(null);

            if (previewSyns.Count > 0)
            {
                var synLines = string.Join("\n", previewSyns.Select(s => $"★ 可啟動風水：【{s.Name}】{s.Description}"));
                var synHint = new Label { Text = synLines, AutowrapMode = TextServer.AutowrapMode.WordSmart };
                synHint.AddThemeFontSizeOverride("font_size", 11);
                synHint.AddThemeColorOverride("font_color", Color.FromHtml("#68D391"));
                v.AddChild(synHint);
            }

            var desc = new Label { Text = def.Description, AutowrapMode = TextServer.AutowrapMode.WordSmart };
            desc.AddThemeFontSizeOverride("font_size", 11);
            desc.AddThemeColorOverride("font_color", ThemeHelper.TextMuted);
            v.AddChild(desc);

            _tileActionsBox.AddChild(card);
        }
    }

    private string FormatResourceShortage(int silverCost, int oreCost)
    {
        var missing = new List<string>(2);
        var silverDiff = silverCost - _state.Sect.Resources.Silver;
        var oreDiff = oreCost - _state.Sect.Resources.Ore;
        if (silverDiff > 0) missing.Add($"{silverDiff}銀");
        if (oreDiff > 0) missing.Add($"{oreDiff}礦");
        return string.Join("/", missing);
    }

    private void RefreshSynergySummary()
    {
        var b = _engine.EvaluateMountainBonuses(_state);
        var yp = _engine.PreviewNextDecadeYield(_state);
        var monthlySalary = _engine.GetMonthlySalaryBase(_state);
        var diplo = _engine.GetDiplomacySummary(_state);
        var branchSilver = diplo.TotalBranchMonthlySilver;
        var branchText = diplo.BranchCount > 0 ? $" / 分舵淨+{branchSilver}銀" : "";
        var arrears = _state.Sect.Resources.SalaryArrears;

        // Update KPI Header Pills
        var builtCore = _state.Sect.Halls.Values.Count(h => h.Level > 0);
        var totalCore = _state.Sect.Halls.Count;
        var unbuiltNames = _catalog.Buildings
            .Where(d => d.IsCoreHall && (_state.Sect.Halls.GetValueOrDefault(d.Id)?.Level ?? 0) == 0)
            .Select(d => d.Name)
            .ToList();
        _kpiHallsLabel.Text = $"核心堂口 {builtCore}/{totalCore}";
        _kpiHallsLabel.AddThemeColorOverride("font_color", builtCore >= totalCore ? ThemeHelper.SuccessGreen : ThemeHelper.GoldAccent);
        _kpiHallsPill.TooltipText = unbuiltNames.Count > 0 ? $"待建：{string.Join("、", unbuiltNames)}" : "六大核心堂口已全部落成";

        var monthlyNetEst = yp.SilverGain * 3 + branchSilver - monthlySalary;
        var econAlert = arrears > 0 || monthlyNetEst < 0;
        _kpiEconLabel.Text = arrears > 0
            ? $"⚠ 欠薪{arrears} · 月俸-{monthlySalary}"
            : $"旬銀+{yp.SilverGain} · 月俸-{monthlySalary}";
        _kpiEconLabel.AddThemeColorOverride("font_color", econAlert ? ThemeHelper.WarnAmber : ThemeHelper.SuccessGreen);
        _kpiEconPill.AddThemeStyleboxOverride("panel", ThemeHelper.MakeBox(
            econAlert ? Color.FromHtml("#332312") : Color.FromHtml("#182820"),
            econAlert ? ThemeHelper.WarnAmber : ThemeHelper.SuccessGreen with { A = 0.78f },
            1, 6, 5));
        _kpiEconPill.TooltipText = $"估算每月銀兩淨流向：{monthlyNetEst:+#;-#;0}（含每旬產銀×3{branchText}，不含委託收入）";

        _kpiSynLabel.Text = $"風水羈絆 {b.ActiveLinks.Count} 條";

        _synergySummary.Clear();
        _synergySummary.AppendText($"[color=#68D391]每旬實領：[/color]銀+{yp.SilverGain} / 礦+{yp.OreGain} / 藥+{yp.HerbGain} │ 月結俸祿 -{monthlySalary}銀{branchText}\n");
        if (arrears > 0)
        {
            _synergySummary.AppendText($"[color=#FF6B6B]⚠ 目前積欠俸祿 {arrears} 銀兩（修煉效率 -25%，可於頂部列補發）[/color]\n");
        }

        var summaryParts = $"每旬 銀+{b.FlatSilverPerDecade}（+{b.SilverPercentBonus * 100:F0}%） / 礦+{b.FlatOrePerDecade} / 藥+{b.FlatHerbPerDecade} | 修為+{b.RealmExpBonusRate * 100:F0}% | 熟練+{b.SkillExpBonusRate * 100:F0}% | 編制+{b.ExtraMaxDisciples}";
        var extraParts = new List<string>(2);
        if (b.MonthlyReputationBonus > 0)
            extraParts.Add($"每月聲望+{b.MonthlyReputationBonus}");
        if (b.ExtraInjuryRecovery > 0)
            extraParts.Add($"療傷+{b.ExtraInjuryRecovery}旬");
        if (extraParts.Count > 0)
            summaryParts += "\n" + string.Join(" | ", extraParts);
        _synergySummary.AppendText($"[color=#E6B85C]輔助與風水總加成：[/color]{summaryParts}\n");

        if (b.ActiveLinks.Count == 0)
        {
            _synergySummary.AppendText("[color=#9AA6B8]尚未觸發任何風水羈絆。試著將「藏經閣」蓋在「演武場」旁，或將「外務商號」蓋在「議事殿」旁！[/color]\n");
            return;
        }

        foreach (var g in b.ActiveLinks.GroupBy(x => x.SynergyId))
        {
            var first = g.First();
            _synergySummary.AppendText($"[color=#68D391]★ 【{first.Name}】×{g.Count()}：{first.Description}[/color]\n");
        }
    }

    private void Notify(CampaignActionResult res)
    {
        _feedbackLabel.Text = res.Message;
        _feedbackLabel.TooltipText = res.Message;
        RefreshAll();
        StateChanged?.Invoke();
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
