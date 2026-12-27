using Godot;
using JiaHu.Core.Campaign;
using JiaHu.Core.Progression;

namespace JiaHu.Client;

public partial class SectDashboardView : Control
{
    public event Action? StateChanged;
    public event Action? SaveRequested;
    public event Action? LoadRequested;
    public event Action? TriggerQiyuRequested;
    public event Action? AdvanceDecadeRequested;

    private ProgressionCatalog _progCatalog = null!;
    private WorldCatalog _worldCatalog = null!;
    private DiscipleProgressionService _progService = null!;
    private CampaignEngine _engine = null!;
    private GameState _state = null!;

    private VBoxContainer _hallsList = null!;
    private VBoxContainer _scheduleList = null!;
    private VBoxContainer _recruitList = null!;
    private RichTextLabel _chronicleLog = null!;
    private OptionButton _craftOption = null!;
    private OptionButton _legendaryOption = null!;
    private OptionButton _invItemOption = null!;
    private Label _invItemPreviewLabel = null!;
    private OptionButton _fusionDiscOption = null!;
    private OptionButton _fusionPrimaryOption = null!;
    private OptionButton _fusionSecondaryOption = null!;
    private Label _fusionPreviewLabel = null!;
    private LineEdit _fusionNameInput = null!;
    private readonly List<string> _craftDefIds = [];
    private readonly List<string> _legendaryDefIds = [];
    private readonly List<string> _invItemIds = [];
    private readonly List<string> _fusionPrimaryIds = [];
    private readonly List<string> _fusionSecondaryIds = [];
    private Label _statusBanner = null!;
    private Button _autoAssignHallHeadsBtn = null!;
    private Button _qiyuBtn = null!;
    private Button _advanceBtn = null!;
    private Button _craftBtn = null!;
    private Button _legBtn = null!;
    private Button _pillBtn = null!;
    private Button _scrollBtn = null!;
    private Button _enhBtn = null!;
    private Button _refBtn = null!;
    private Button _fuseBtn = null!;

    public override void _Ready()
    {
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        SizeFlagsVertical = SizeFlags.ExpandFill;
        BuildUi();
    }

    public void Initialize(ProgressionCatalog progCatalog, WorldCatalog worldCatalog, DiscipleProgressionService progService, CampaignEngine engine, GameState state)
    {
        _progCatalog = progCatalog;
        _worldCatalog = worldCatalog;
        _progService = progService;
        _engine = engine;
        _state = state;

        RefreshCraftOptions();
        RefreshAll();
    }

    public void BindState(GameState state)
    {
        _state = state;
        RefreshAll();
    }

    private void BuildUi()
    {
        var root = new VBoxContainer
        {
            AnchorsPreset = (int)LayoutPreset.FullRect,
            AnchorRight = 1,
            AnchorBottom = 1
        };
        root.AddThemeConstantOverride("separation", 10);
        AddChild(root);

        // Top action strip
        var strip = new PanelContainer();
        root.AddChild(strip);
        var stripRow = new HBoxContainer();
        stripRow.AddThemeConstantOverride("separation", 10);
        strip.AddChild(stripRow);

        _statusBanner = new Label { Text = "排程本旬堂口與修煉後，點擊推進結算。", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _statusBanner.AddThemeFontSizeOverride("font_size", 14);
        _statusBanner.AddThemeColorOverride("font_color", ThemeHelper.TextMuted);
        stripRow.AddChild(_statusBanner);

        _qiyuBtn = new Button { Text = "江湖探訪（奇遇）" };
        _qiyuBtn.Pressed += () => TriggerQiyuRequested?.Invoke();
        stripRow.AddChild(_qiyuBtn);

        var saveBtn = new Button { Text = "儲存進度" };
        saveBtn.Pressed += () => SaveRequested?.Invoke();
        stripRow.AddChild(saveBtn);

        var loadBtn = new Button { Text = "讀取存檔" };
        loadBtn.Pressed += () => LoadRequested?.Invoke();
        stripRow.AddChild(loadBtn);

        _advanceBtn = ThemeHelper.CreateAccentButton("結束本旬 → 推進結算", ThemeHelper.GoldAccent, Color.FromHtml("#3C311D"), 16);
        _advanceBtn.Pressed += () =>
        {
            if (_state is null || _state.Clock.Phase == CampaignPhase.GameOver) return;
            AdvanceDecadeRequested?.Invoke();
        };
        stripRow.AddChild(_advanceBtn);

        // 3 Columns
        var cols = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        cols.AddThemeConstantOverride("separation", 12);
        root.AddChild(cols);

        // Left: 6 Core Halls
        var hallPanel = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill };
        cols.AddChild(hallPanel);
        var hallVBox = new VBoxContainer();
        hallVBox.AddThemeConstantOverride("separation", 6);
        hallPanel.AddChild(hallVBox);
        var hallHeaderRow = new HBoxContainer();
        hallHeaderRow.AddThemeConstantOverride("separation", 8);
        hallVBox.AddChild(hallHeaderRow);
        var hallTitle = new Label { Text = "六大核心堂口（可升級 / 指派堂主）", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        hallTitle.AddThemeFontSizeOverride("font_size", 16);
        hallTitle.AddThemeColorOverride("font_color", ThemeHelper.GoldAccent);
        hallHeaderRow.AddChild(hallTitle);
        _autoAssignHallHeadsBtn = ThemeHelper.CreateAccentButton("一鍵指派堂主", ThemeHelper.GoldAccent, Color.FromHtml("#3C311D"), 12);
        _autoAssignHallHeadsBtn.Pressed += () => Notify(_engine.AutoAssignHallHeads(_state));
        hallHeaderRow.AddChild(_autoAssignHallHeadsBtn);
        var hallScroll = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        hallVBox.AddChild(hallScroll);
        _hallsList = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _hallsList.AddThemeConstantOverride("separation", 6);
        hallScroll.AddChild(_hallsList);

        // Center: Disciple Decade Schedule
        var schPanel = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill };
        cols.AddChild(schPanel);
        var schVBox = new VBoxContainer();
        schVBox.AddThemeConstantOverride("separation", 6);
        schPanel.AddChild(schVBox);
        var schHeaderRow = new HBoxContainer();
        schHeaderRow.AddThemeConstantOverride("separation", 8);
        schVBox.AddChild(schHeaderRow);
        var schTitle = new Label { Text = "弟子本旬排程", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        schTitle.AddThemeFontSizeOverride("font_size", 16);
        schTitle.AddThemeColorOverride("font_color", ThemeHelper.PlayerAccent);
        schHeaderRow.AddChild(schTitle);
        var smartBtn = ThemeHelper.CreateAccentButton("一鍵智慧排程", ThemeHelper.PlayerAccent, Color.FromHtml("#1D383A"), 12);
        smartBtn.Pressed += () => Notify(_engine.ApplySmartSchedule(_state));
        schHeaderRow.AddChild(smartBtn);
        var schScroll = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        schVBox.AddChild(schScroll);
        _scheduleList = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _scheduleList.AddThemeConstantOverride("separation", 6);
        schScroll.AddChild(_scheduleList);

        // Right: Workshop / Library / Recruit / Chronicle
        var rightPanel = new PanelContainer { CustomMinimumSize = new Vector2(450, 0), SizeFlagsVertical = SizeFlags.ExpandFill };
        cols.AddChild(rightPanel);
        var rVBox = new VBoxContainer();
        rVBox.AddThemeConstantOverride("separation", 8);
        rightPanel.AddChild(rVBox);

        var craftTitle = new Label { Text = "工坊 / 丹房 / 藏經閣" };
        craftTitle.AddThemeFontSizeOverride("font_size", 16);
        craftTitle.AddThemeColorOverride("font_color", ThemeHelper.GoldAccent);
        rVBox.AddChild(craftTitle);

        var craftRow = new HBoxContainer();
        craftRow.AddThemeConstantOverride("separation", 6);
        rVBox.AddChild(craftRow);
        _craftOption = new OptionButton
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            ClipText = true,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis
        };
        _craftOption.ItemSelected += _ => UpdateActionButtonStates();
        craftRow.AddChild(_craftOption);
        _craftBtn = new Button { Text = "打造" };
        _craftBtn.Pressed += () =>
        {
            if (_craftOption.Selected >= 0 && _craftOption.Selected < _craftDefIds.Count)
            {
                Notify(_engine.CraftEquipment(_state, _craftDefIds[_craftOption.Selected]));
            }
        };
        craftRow.AddChild(_craftBtn);

        var legRow = new HBoxContainer();
        legRow.AddThemeConstantOverride("separation", 6);
        rVBox.AddChild(legRow);
        _legendaryOption = new OptionButton
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            ClipText = true,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis
        };
        _legendaryOption.ItemSelected += _ => UpdateActionButtonStates();
        legRow.AddChild(_legendaryOption);
        _legBtn = ThemeHelper.CreateAccentButton("鍛造傳世", ThemeHelper.GoldAccent, Color.FromHtml("#3C311D"), 13);
        _legBtn.Pressed += () =>
        {
            if (_legendaryOption.Selected >= 0 && _legendaryOption.Selected < _legendaryDefIds.Count)
                Notify(_engine.ForgeLegendaryEquipment(_state, _legendaryDefIds[_legendaryOption.Selected]));
        };
        legRow.AddChild(_legBtn);

        var utilRow = new HBoxContainer();
        utilRow.AddThemeConstantOverride("separation", 6);
        rVBox.AddChild(utilRow);
        _pillBtn = new Button { Text = "煉破境丹 (10藥+80銀)", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _pillBtn.Pressed += () => Notify(_engine.RefineBreakthroughPill(_state));
        utilRow.AddChild(_pillBtn);
        _scrollBtn = new Button { Text = "解鎖秘籍 (2殘卷)", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _scrollBtn.Pressed += () => Notify(_engine.UnlockManualFromScrolls(_state));
        utilRow.AddChild(_scrollBtn);

        var invRow = new HBoxContainer();
        invRow.AddThemeConstantOverride("separation", 6);
        rVBox.AddChild(invRow);
        _invItemOption = new OptionButton
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            ClipText = true,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis
        };
        _invItemOption.ItemSelected += _ => UpdateActionButtonStates();
        invRow.AddChild(_invItemOption);
        _enhBtn = new Button { Text = "強化(6礦+90銀)" };
        _enhBtn.Pressed += () =>
        {
            if (_invItemOption.Selected >= 0 && _invItemOption.Selected < _invItemIds.Count)
                Notify(_engine.EnhanceEquipment(_state, _invItemIds[_invItemOption.Selected]));
        };
        invRow.AddChild(_enhBtn);
        _refBtn = new Button { Text = "洗詞條(8礦+110銀)" };
        _refBtn.Pressed += () =>
        {
            if (_invItemOption.Selected >= 0 && _invItemOption.Selected < _invItemIds.Count)
                Notify(_engine.ReforgeEquipmentAffixes(_state, _invItemIds[_invItemOption.Selected]));
        };
        invRow.AddChild(_refBtn);

        _invItemPreviewLabel = new Label { Text = "", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        _invItemPreviewLabel.AddThemeFontSizeOverride("font_size", 11);
        _invItemPreviewLabel.AddThemeColorOverride("font_color", ThemeHelper.TextMuted);
        rVBox.AddChild(_invItemPreviewLabel);

        // Slice 7: Level-5 Custom Skill Fusion Panel
        var fuseBox = new PanelContainer();
        fuseBox.AddThemeStyleboxOverride("panel", ThemeHelper.MakeBox(ThemeHelper.PanelAlt, ThemeHelper.GoldAccent, 1, 6, 8));
        rVBox.AddChild(fuseBox);
        var fuseVBox = new VBoxContainer();
        fuseVBox.AddThemeConstantOverride("separation", 4);
        fuseBox.AddChild(fuseVBox);
        var fuseTitle = new Label { Text = "滿層武學融會自創（主外功Lv5 + 輔武學Lv3+ / 2殘卷+250銀）" };
        fuseTitle.AddThemeFontSizeOverride("font_size", 12);
        fuseTitle.AddThemeColorOverride("font_color", ThemeHelper.GoldAccent);
        fuseVBox.AddChild(fuseTitle);
        var fuseRow = new HBoxContainer();
        fuseRow.AddThemeConstantOverride("separation", 6);
        fuseVBox.AddChild(fuseRow);
        _fusionDiscOption = new OptionButton { CustomMinimumSize = new Vector2(105, 0) };
        _fusionDiscOption.ItemSelected += _ => RefreshFusionSkillOptions();
        fuseRow.AddChild(_fusionDiscOption);
        _fusionNameInput = new LineEdit { PlaceholderText = "自創絕學名稱", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        fuseRow.AddChild(_fusionNameInput);
        _fuseBtn = new Button { Text = "融會自創" };
        _fuseBtn.Pressed += TryFuseCustomSkill;
        fuseRow.AddChild(_fuseBtn);

        var fuseSkillRow = new HBoxContainer();
        fuseSkillRow.AddThemeConstantOverride("separation", 6);
        fuseVBox.AddChild(fuseSkillRow);
        _fusionPrimaryOption = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _fusionPrimaryOption.ItemSelected += _ => UpdateFusionPreview();
        fuseSkillRow.AddChild(_fusionPrimaryOption);
        _fusionSecondaryOption = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _fusionSecondaryOption.ItemSelected += _ => UpdateFusionPreview();
        fuseSkillRow.AddChild(_fusionSecondaryOption);

        _fusionPreviewLabel = new Label { Text = "", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        _fusionPreviewLabel.AddThemeFontSizeOverride("font_size", 11);
        _fusionPreviewLabel.AddThemeColorOverride("font_color", ThemeHelper.TextMuted);
        fuseVBox.AddChild(_fusionPreviewLabel);

        var recTitle = new Label { Text = "招募名冊（月初刷新）" };
        recTitle.AddThemeFontSizeOverride("font_size", 15);
        recTitle.AddThemeColorOverride("font_color", ThemeHelper.PlayerAccent);
        rVBox.AddChild(recTitle);

        _recruitList = new VBoxContainer();
        _recruitList.AddThemeConstantOverride("separation", 4);
        rVBox.AddChild(_recruitList);

        var logTitle = new Label { Text = "宗門記事" };
        logTitle.AddThemeFontSizeOverride("font_size", 15);
        logTitle.AddThemeColorOverride("font_color", ThemeHelper.TextMuted);
        rVBox.AddChild(logTitle);

        _chronicleLog = new RichTextLabel
        {
            BbcodeEnabled = true,
            SizeFlagsVertical = SizeFlags.ExpandFill
        };
        rVBox.AddChild(_chronicleLog);
    }

    public void RefreshAll()
    {
        if (_state is null) return;
        _advanceBtn.Disabled = _state.Clock.Phase == CampaignPhase.GameOver;

        if (!string.IsNullOrEmpty(_state.World.PendingQiyuEventId))
        {
            _qiyuBtn.Text = "待處理奇遇（開啟）";
            _qiyuBtn.Disabled = false;
            _qiyuBtn.TooltipText = "目前有尚未決斷的江湖奇遇，點擊重新開啟（不會重新抽取）。";
        }
        else if (_state.World.ExploredThisDecade)
        {
            _qiyuBtn.Text = "本旬已探訪";
            _qiyuBtn.Disabled = true;
            _qiyuBtn.TooltipText = "本旬已探訪過江湖，推進至下旬後可再次出發。";
        }
        else
        {
            _qiyuBtn.Text = "江湖探訪（奇遇）";
            _qiyuBtn.Disabled = _state.Clock.Phase == CampaignPhase.GameOver;
            _qiyuBtn.TooltipText = "派遣弟子探訪九州江湖（每旬限 1 次）";
        }

        var res = _state.Sect.Resources;
        var aliveCount = _state.Disciples.Count(x => x.InjuryStatus != InjuryStatus.Dead);
        var maxCount = _engine.GetMaxCoreDisciples(_state);
        var builtHallCount = _state.Sect.Halls.Values.Count(h => h.Level > 0);
        if (_autoAssignHallHeadsBtn is not null)
            _autoAssignHallHeadsBtn.Disabled = builtHallCount == 0 || aliveCount == 0;

        RefreshCraftOptions();

        var yp = _engine.PreviewNextDecadeYield(_state);
        var dutyRepNote = yp.DutyReputationGain > 0 ? $" / 望+{yp.DutyReputationGain}" : "";
        var monthNote = yp.IsMonthEndNext
            ? $"  |  月結俸祿-{yp.MonthlySalaryIfEnd} / 分舵+{yp.MonthlyBranchSilverIfEnd}銀+{yp.MonthlyBranchRepIfEnd}望"
              + (yp.MonthlySynergyRepIfEnd > 0 ? $" / 風水+{yp.MonthlySynergyRepIfEnd}望" : "")
              + (yp.MonthlyMainHallRepIfEnd > 0 ? $" / 堂主+{yp.MonthlyMainHallRepIfEnd}望" : "")
            : "";
        _statusBanner.Text = $"下旬預估：銀+{yp.SilverGain} / 礦+{yp.OreGain} / 藥+{yp.HerbGain}{dutyRepNote}" + (yp.ActiveSynergyCount > 0 ? $"（含{yp.ActiveSynergyCount}條風水）" : "") + monthNote;

        // Halls
        ClearChildren(_hallsList);
        foreach (var def in _worldCatalog.Halls)
        {
            var hs = _state.Sect.Halls[def.Id];
            var box = new PanelContainer();
            box.AddThemeStyleboxOverride("panel", ThemeHelper.MakeBox(ThemeHelper.PanelAlt, ThemeHelper.BorderSubtle, 1, 6, 8));
            var v = new VBoxContainer();
            v.AddThemeConstantOverride("separation", 4);
            box.AddChild(v);

            var top = new HBoxContainer();
            v.AddChild(top);
            var isBuilt = hs.Level > 0;
            var lbl = new Label
            {
                Text = isBuilt ? $"{def.Name}  Lv.{hs.Level}/{def.MaxLevel}" : $"{def.Name}  [未建造 — 請至「山門建設」]",
                SizeFlagsHorizontal = SizeFlags.ExpandFill
            };
            lbl.AddThemeFontSizeOverride("font_size", 15);
            if (!isBuilt) lbl.AddThemeColorOverride("font_color", ThemeHelper.TextMuted);
            top.AddChild(lbl);

            var canUp = isBuilt && hs.Level < def.MaxLevel;
            var silverCost = canUp ? def.UpgradeSilverCosts[hs.Level] : 0;
            var oreCost = canUp ? def.UpgradeOreCosts[hs.Level] : 0;
            var missingParts = new List<string>(2);
            if (canUp)
            {
                if (silverCost > res.Silver) missingParts.Add($"{silverCost - res.Silver}銀");
                if (oreCost > res.Ore) missingParts.Add($"{oreCost - res.Ore}礦");
            }
            var shortage = string.Join("/", missingParts);
            var canAffordUp = canUp && missingParts.Count == 0;
            string upTooltip;
            if (!isBuilt)
            {
                upTooltip = $"請先至「山門建設」選地建造【{def.Name}】。";
            }
            else if (!canUp)
            {
                upTooltip = $"【{def.Name}】已達最高等級。";
            }
            else if (!canAffordUp)
            {
                upTooltip = FormatShortfallTooltip("升級資源不足", Math.Max(0, silverCost - res.Silver), Math.Max(0, oreCost - res.Ore), 0, 0);
            }
            else
            {
                upTooltip = $"升級【{def.Name}】至 Lv.{hs.Level + 1}（消耗 {silverCost}銀/{oreCost}礦）";
            }
            var upBtnText = !isBuilt
                ? "需先建造"
                : (canUp
                    ? (canAffordUp ? $"升級 ({silverCost}銀/{oreCost}礦)" : $"升級 ({silverCost}銀/{oreCost}礦) · 缺 {shortage}")
                    : "已滿級");
            var upBtn = new Button
            {
                Text = upBtnText,
                Disabled = !canUp || !canAffordUp,
                TooltipText = upTooltip
            };
            var hid = def.Id;
            upBtn.Pressed += () => Notify(_engine.UpgradeHall(_state, hid));
            top.AddChild(upBtn);

            var desc = new Label { Text = def.Description, AutowrapMode = TextServer.AutowrapMode.WordSmart };
            desc.AddThemeFontSizeOverride("font_size", 12);
            desc.AddThemeColorOverride("font_color", ThemeHelper.TextMuted);
            v.AddChild(desc);

            if (canUp)
            {
                var upPreview = new Label
                {
                    Text = $"Lv.{hs.Level}→{hs.Level + 1}：{_engine.GetBuildingUpgradeEffectPreview(def.Id, hs.Level, hs.Level + 1)}",
                    AutowrapMode = TextServer.AutowrapMode.WordSmart
                };
                upPreview.AddThemeFontSizeOverride("font_size", 11);
                upPreview.AddThemeColorOverride("font_color", ThemeHelper.PlayerAccent);
                v.AddChild(upPreview);
            }

            if (isBuilt)
            {
                var hasActiveHead = hs.HeadDiscipleId is not null
                    && _state.Disciples.Any(d => d.Id == hs.HeadDiscipleId && d.InjuryStatus != InjuryStatus.Dead);
                var headEffectLbl = new Label
                {
                    Text = _engine.GetHallHeadEffectSummary(_state, def.Id),
                    AutowrapMode = TextServer.AutowrapMode.WordSmart
                };
                headEffectLbl.AddThemeFontSizeOverride("font_size", 11);
                headEffectLbl.AddThemeColorOverride("font_color", hasActiveHead ? Color.FromHtml("#68D391") : ThemeHelper.TextMuted);
                v.AddChild(headEffectLbl);
            }

            var headOpt = new OptionButton();
            if (!isBuilt)
            {
                headOpt.AddItem("堂主：未建造");
                headOpt.Selected = 0;
                headOpt.Disabled = true;
                headOpt.TooltipText = $"需先於「山門建設」建造【{def.Name}】後方可指派堂主。";
            }
            else
            {
                headOpt.AddItem("堂主：無");
                var alive = _state.Disciples.Where(d => d.InjuryStatus != InjuryStatus.Dead).ToList();
                var selectedIdx = 0;
                for (var i = 0; i < alive.Count; i++)
                {
                    headOpt.AddItem($"堂主：{_engine.GetHallHeadCandidateLabel(def.Id, alive[i])}");
                    if (hs.HeadDiscipleId == alive[i].Id) selectedIdx = i + 1;
                }
                headOpt.Selected = selectedIdx;
                headOpt.ItemSelected += idx =>
                {
                    var did = idx == 0 ? null : alive[(int)idx - 1].Id;
                    Notify(_engine.AssignHallHead(_state, hid, did));
                };
            }
            v.AddChild(headOpt);

            _hallsList.AddChild(box);
        }

        // Disciple schedules
        ClearChildren(_scheduleList);
        foreach (var d in _state.Disciples.Where(x => x.InjuryStatus != InjuryStatus.Dead))
        {
            var box = new PanelContainer();
            box.AddThemeStyleboxOverride("panel", ThemeHelper.MakeBox(ThemeHelper.PanelAlt, ThemeHelper.BorderSubtle, 1, 6, 8));
            var cardVBox = new VBoxContainer();
            cardVBox.AddThemeConstantOverride("separation", 4);
            box.AddChild(cardVBox);

            var h = new HBoxContainer();
            h.AddThemeConstantOverride("separation", 8);
            cardVBox.AddChild(h);

            var infoBox = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsStretchRatio = 1.25f };
            infoBox.AddThemeConstantOverride("separation", 1);
            h.AddChild(infoBox);

            var nameRow = new HBoxContainer();
            nameRow.AddThemeConstantOverride("separation", 6);
            infoBox.AddChild(nameRow);

            var injuryText = DiscipleProgressionService.GetInjuryDisplayName(d.InjuryStatus)
                + (d.InjuryDecadesLeft > 0 ? $"({d.InjuryDecadesLeft}旬)" : "");
            var nameLbl = new Label
            {
                Text = $"{d.Name} · {injuryText}"
            };
            nameLbl.AddThemeFontSizeOverride("font_size", 13);
            nameRow.AddChild(nameLbl);

            if (d.AssignedHallId is not null)
            {
                var hallName = _worldCatalog.GetHall(d.AssignedHallId).Name;
                var headBadge = new Label
                {
                    Text = $"[堂主·{hallName}]"
                };
                headBadge.AddThemeFontSizeOverride("font_size", 11);
                headBadge.AddThemeColorOverride("font_color", ThemeHelper.GoldAccent);
                nameRow.AddChild(headBadge);
            }

            var realm = _progCatalog.GetRealm(d.RealmId);
            var isBreakthroughReady = _progService.IsBreakthroughReady(_state, d);
            string realmProgressText;
            Color realmProgressColor;
            if (realm.NextRealmId is null)
            {
                realmProgressText = "境界已滿";
                realmProgressColor = ThemeHelper.GoldAccent;
            }
            else if (isBreakthroughReady)
            {
                realmProgressText = "✦可破境";
                realmProgressColor = ThemeHelper.GoldAccent;
            }
            else
            {
                realmProgressText = $"修為 {d.RealmExp}/{realm.RequiredExpToNext}";
                realmProgressColor = ThemeHelper.TextMuted;
            }
            var realmLbl = new Label
            {
                Text = realmProgressText,
                ClipText = true,
                TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis
            };
            realmLbl.AddThemeFontSizeOverride("font_size", 11);
            realmLbl.AddThemeColorOverride("font_color", realmProgressColor);
            infoBox.AddChild(realmLbl);

            var preview = _engine.PreviewDiscipleDecadeOutcome(_state, d);
            var previewTooltip = preview.Summary;
            if (!preview.IsWarning && (d.ScheduledActivity == DiscipleActivity.TrainRealm || d.ScheduledActivity == DiscipleActivity.TrainSkill))
            {
                var modNotes = new List<string> { $"潛質 ×{d.Potential:F2}" };
                if (d.ScheduledActivity == DiscipleActivity.TrainRealm)
                {
                    foreach (var tid in d.TraitIds)
                    {
                        var tr = _progCatalog.GetTrait(tid);
                        if (Math.Abs(tr.ProgressionMod.RealmExpBonusRate) > 1e-6)
                            modNotes.Add($"{tr.Name} {(tr.ProgressionMod.RealmExpBonusRate >= 0 ? "+" : "")}{tr.ProgressionMod.RealmExpBonusRate * 100:F0}%");
                    }
                }
                else
                {
                    var skillId = d.ScheduledSkillId ?? d.Loadout.ActiveSkillId;
                    _progService.TryGetSkillInfo(skillId, out _, out var slot);
                    foreach (var tid in d.TraitIds)
                    {
                        var tr = _progCatalog.GetTrait(tid);
                        var rate = tr.ProgressionMod.SkillExpBonusRate + (slot == SkillSlotType.Active ? tr.ProgressionMod.ActiveSkillExpBonusRate : 0);
                        if (Math.Abs(rate) > 1e-6)
                            modNotes.Add($"{tr.Name} {(rate >= 0 ? "+" : "")}{rate * 100:F0}%");
                    }
                }
                previewTooltip = $"{preview.Summary}（{string.Join(" · ", modNotes)}）";
            }
            var previewLbl = new Label
            {
                Text = preview.Summary,
                ClipText = true,
                TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
                TooltipText = previewTooltip
            };
            previewLbl.AddThemeFontSizeOverride("font_size", 11);
            previewLbl.AddThemeColorOverride("font_color", preview.IsWarning ? Color.FromHtml("#F5A623") : Color.FromHtml("#68D391"));
            infoBox.AddChild(previewLbl);

            var actOpt = new OptionButton
            {
                CustomMinimumSize = new Vector2(118, 0),
                SizeFlagsVertical = SizeFlags.ShrinkCenter
            };
            foreach (DiscipleActivity a in Enum.GetValues<DiscipleActivity>())
                actOpt.AddItem(CampaignEngine.GetActivityDisplayName(a));
            actOpt.Selected = (int)d.ScheduledActivity;
            var did = d.Id;
            actOpt.ItemSelected += idx =>
            {
                _engine.SetDiscipleSchedule(_state, did, (DiscipleActivity)idx);
                StateChanged?.Invoke();
            };
            h.AddChild(actOpt);

            if (d.ScheduledActivity == DiscipleActivity.TrainSkill)
            {
                var skillRow = new HBoxContainer();
                skillRow.AddThemeConstantOverride("separation", 6);
                cardVBox.AddChild(skillRow);

                var skillPrompt = new Label { Text = "演練武學：" };
                skillPrompt.AddThemeFontSizeOverride("font_size", 11);
                skillPrompt.AddThemeColorOverride("font_color", ThemeHelper.TextMuted);
                skillRow.AddChild(skillPrompt);

                var skillOpt = new OptionButton
                {
                    SizeFlagsHorizontal = SizeFlags.ExpandFill,
                    ClipText = true,
                    TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis
                };
                var learnedList = d.LearnedSkills.Values.OrderBy(m => m.Level).ThenBy(m => m.SkillId).ToList();
                var skillIds = new List<string>(learnedList.Count);
                var currentSkillId = d.ScheduledSkillId ?? d.Loadout.ActiveSkillId;
                var selSkillIdx = 0;
                for (var i = 0; i < learnedList.Count; i++)
                {
                    var m = learnedList[i];
                    _progService.TryGetSkillInfo(m.SkillId, out var sName, out var slotType);
                    var tag = slotType switch
                    {
                        SkillSlotType.Active => "外功",
                        SkillSlotType.Internal => "心法",
                        SkillSlotType.Passive => "被動",
                        _ => "武學"
                    };
                    skillOpt.AddItem($"[{tag}] {sName} Lv.{m.Level}");
                    skillIds.Add(m.SkillId);
                    if (m.SkillId == currentSkillId) selSkillIdx = i;
                }
                if (skillIds.Count > 0)
                {
                    skillOpt.Selected = selSkillIdx;
                    skillOpt.ItemSelected += idx =>
                    {
                        var chosenSkillId = skillIds[(int)idx];
                        _engine.SetDiscipleSchedule(_state, did, DiscipleActivity.TrainSkill, chosenSkillId);
                        StateChanged?.Invoke();
                    };
                }
                else
                {
                    skillOpt.Disabled = true;
                }
                skillRow.AddChild(skillOpt);
            }

            _scheduleList.AddChild(box);
        }

        // Inventory items for Enhance / Reforge
        var prevInvId = _invItemOption.Selected >= 0 && _invItemOption.Selected < _invItemIds.Count
            ? _invItemIds[_invItemOption.Selected]
            : null;
        _invItemOption.Clear();
        _invItemIds.Clear();
        var invSelectedIdx = 0;
        for (var i = 0; i < _state.Sect.InventoryItems.Count; i++)
        {
            var item = _state.Sect.InventoryItems[i];
            var name = _progService.GetItemDisplayName(item);
            var stats = _progService.GetItemStatSummary(item);
            _invItemOption.AddItem($"{name} ({stats})");
            _invItemIds.Add(item.InstanceId);
            if (prevInvId is not null && item.InstanceId == prevInvId) invSelectedIdx = i;
        }
        if (_invItemIds.Count > 0) _invItemOption.Selected = invSelectedIdx;

        // Recruits
        _fusionDiscOption.Clear();
        foreach (var d in _state.Disciples.Where(x => x.InjuryStatus != InjuryStatus.Dead))
            _fusionDiscOption.AddItem(d.Name);
        RefreshFusionSkillOptions();

        ClearChildren(_recruitList);
        if (_state.World.RecruitCandidates.Count == 0)
        {
            _recruitList.AddChild(new Label { Text = "本月候選弟子已招募完畢。" });
        }
        else
        {
            foreach (var c in _state.World.RecruitCandidates)
            {
                var traitNames = c.TraitIds.Select(tid => _progCatalog.GetTrait(tid).Name);
                var roleName = JiaHu.Core.Battle.BattleSimulation.GetRoleDisplayName(c.Role);
                var row = new HBoxContainer();
                row.AddThemeConstantOverride("separation", 6);
                var lbl = new Label
                {
                    Text = $"{c.Name} [{roleName}] · 潛{c.Potential:F2} · {c.HireCost}銀\n特質：{string.Join("、", traitNames)}",
                    SizeFlagsHorizontal = SizeFlags.ExpandFill,
                    AutowrapMode = TextServer.AutowrapMode.WordSmart
                };
                lbl.AddThemeFontSizeOverride("font_size", 12);
                row.AddChild(lbl);
                var isRosterFull = aliveCount >= maxCount;
                var lacksSilver = res.Silver < c.HireCost;
                var btn = new Button
                {
                    Text = isRosterFull ? "已滿" : "招募",
                    Disabled = isRosterFull || lacksSilver,
                    TooltipText = isRosterFull
                        ? $"核心弟子編制已滿（{aliveCount}/{maxCount}），請先升級議事殿。"
                        : (lacksSilver ? $"銀兩不足（缺 {c.HireCost - res.Silver} 銀）" : $"招募【{c.Name}】（消耗 {c.HireCost} 銀兩）")
                };
                var cid = c.CandidateId;
                btn.Pressed += () => Notify(_engine.HireRecruit(_state, cid));
                row.AddChild(btn);
                _recruitList.AddChild(row);
            }
        }

        // Chronicle
        _chronicleLog.Clear();
        foreach (var line in _state.World.ChronicleLog.Take(24))
        {
            _chronicleLog.AppendText($"• {line}\n");
        }

        UpdateActionButtonStates();
    }

    private void RefreshCraftOptions()
    {
        if (_state is null || _progCatalog is null) return;

        var prevCraftId = _craftOption.Selected >= 0 && _craftOption.Selected < _craftDefIds.Count
            ? _craftDefIds[_craftOption.Selected]
            : null;
        var prevLegId = _legendaryOption.Selected >= 0 && _legendaryOption.Selected < _legendaryDefIds.Count
            ? _legendaryDefIds[_legendaryOption.Selected]
            : null;

        _craftOption.Clear();
        _craftDefIds.Clear();
        _legendaryOption.Clear();
        _legendaryDefIds.Clear();

        var craftSel = 0;
        var legSel = 0;
        foreach (var eq in _progCatalog.EquipmentDefs)
        {
            var label = FormatEquipmentRecipeLabel(eq);
            if (eq.Rarity == ItemRarity.Legendary)
            {
                if (prevLegId is not null && eq.Id == prevLegId) legSel = _legendaryDefIds.Count;
                _legendaryOption.AddItem(label);
                _legendaryDefIds.Add(eq.Id);
            }
            else
            {
                if (prevCraftId is not null && eq.Id == prevCraftId) craftSel = _craftDefIds.Count;
                _craftOption.AddItem(label);
                _craftDefIds.Add(eq.Id);
            }
        }

        if (_craftDefIds.Count > 0) _craftOption.Selected = craftSel;
        if (_legendaryDefIds.Count > 0) _legendaryOption.Selected = legSel;
    }

    private string FormatEquipmentRecipeLabel(EquipmentDef eq)
    {
        var slotLabel = eq.Rarity == ItemRarity.Legendary
            ? (eq.Slot == EquipmentSlot.Weapon ? "傳世兵器" : "傳世護甲")
            : (eq.Slot == EquipmentSlot.Weapon ? "兵器" : "護甲");

        var stats = new List<string>();
        if (eq.HpBonus != 0) stats.Add($"血{eq.HpBonus:+#;-#;0}");
        if (eq.AtkBonus != 0) stats.Add($"攻{eq.AtkBonus:+#;-#;0}");
        if (eq.DefBonus != 0) stats.Add($"防{eq.DefBonus:+#;-#;0}");
        if (eq.SpeedBonus != 0) stats.Add($"速{eq.SpeedBonus:+#;-#;0}");
        if (eq.GuardBonus != 0) stats.Add($"架{eq.GuardBonus:+#;-#;0}");
        var statText = stats.Count > 0 ? $" · {string.Join(" ", stats)}" : "";

        var (silverCost, oreCost) = _engine.GetEquipmentCraftCost(_state, eq.Rarity);
        var forgedSuffix = _state.Sect.ForgedLegendaryIds.Contains(eq.Id) ? " [已鍛造]" : "";
        return $"{eq.Name} ({slotLabel}{statText} · {silverCost}銀/{oreCost}礦){forgedSuffix}";
    }

    private void UpdateActionButtonStates()
    {
        if (_state is null || _craftBtn is null) return;

        var res = _state.Sect.Resources;
        var workLv = _state.Sect.Halls.GetValueOrDefault("WorkshopHall")?.Level ?? 0;
        var libLv = _state.Sect.Halls.GetValueOrDefault("LibraryHall")?.Level ?? 0;

        // Craft equipment
        if (_craftOption.Selected >= 0 && _craftOption.Selected < _craftDefIds.Count)
        {
            var def = _progCatalog.EquipmentDefs.FirstOrDefault(e => e.Id == _craftDefIds[_craftOption.Selected]);
            _craftOption.TooltipText = _craftOption.GetItemText(_craftOption.Selected);
            if (def is not null)
            {
                var (silverCost, oreCost) = _engine.GetEquipmentCraftCost(_state, def.Rarity);
                if (workLv < 1)
                {
                    _craftBtn.Disabled = true;
                    _craftBtn.TooltipText = "需先於「山門建設」建造【工坊丹房】。";
                }
                else if (res.Silver < silverCost || res.Ore < oreCost)
                {
                    _craftBtn.Disabled = true;
                    _craftBtn.TooltipText = FormatShortfallTooltip("打造資源不足", Math.Max(0, silverCost - res.Silver), Math.Max(0, oreCost - res.Ore), 0, 0);
                }
                else
                {
                    _craftBtn.Disabled = false;
                    _craftBtn.TooltipText = $"打造【{def.Name}】（消耗 {silverCost}銀/{oreCost}礦）";
                }
            }
            else
            {
                _craftBtn.Disabled = true;
                _craftBtn.TooltipText = "找不到裝備配方。";
            }
        }
        else
        {
            _craftBtn.Disabled = true;
            _craftBtn.TooltipText = "無可用裝備配方。";
        }

        // Legendary equipment
        if (_legendaryOption.Selected >= 0 && _legendaryOption.Selected < _legendaryDefIds.Count)
        {
            var def = _progCatalog.EquipmentDefs.FirstOrDefault(e => e.Id == _legendaryDefIds[_legendaryOption.Selected]);
            var baseLegTooltip = _legendaryOption.GetItemText(_legendaryOption.Selected);
            _legendaryOption.TooltipText = !string.IsNullOrWhiteSpace(def?.CombatRule?.Description)
                ? $"{baseLegTooltip}\n神兵特效：{def.CombatRule.Description}"
                : baseLegTooltip;
            var (legSilver, legOre) = _engine.GetEquipmentCraftCost(_state, def?.Rarity ?? ItemRarity.Legendary);
            if (def is null)
            {
                _legBtn.Disabled = true;
                _legBtn.TooltipText = "無可用傳世配方。";
            }
            else if (_state.Sect.ForgedLegendaryIds.Contains(def.Id))
            {
                _legBtn.Disabled = true;
                _legBtn.TooltipText = $"【{def.Name}】已於本局鍛造過。";
            }
            else if (workLv < 2 && _state.Sect.Tier < SectTier.SecondRate)
            {
                _legBtn.Disabled = true;
                _legBtn.TooltipText = workLv < 1
                    ? "需先於「山門建設」建造【工坊丹房】並升至 Lv.2（或達二流門派）。"
                    : "需將【工坊丹房】升至 Lv.2 或門派達【二流門派】。";
            }
            else if (res.Silver < legSilver || res.Ore < legOre)
            {
                _legBtn.Disabled = true;
                _legBtn.TooltipText = FormatShortfallTooltip("鍛造資源不足", Math.Max(0, legSilver - res.Silver), Math.Max(0, legOre - res.Ore), 0, 0);
            }
            else
            {
                _legBtn.Disabled = false;
                _legBtn.TooltipText = $"鍛造傳世神兵【{def.Name}】（消耗 {legSilver}銀/{legOre}礦）";
            }
        }
        else
        {
            _legBtn.Disabled = true;
            _legBtn.TooltipText = "無可用傳世配方。";
        }

        // Refine Breakthrough Pill (talent-aware Herb cost + 80 Silver)
        var pillHerbCost = _engine.GetRefinePillHerbCost(_state);
        _pillBtn.Text = $"煉破境丹 ({pillHerbCost}藥+80銀)";
        if (workLv < 1)
        {
            _pillBtn.Disabled = true;
            _pillBtn.TooltipText = "需先於「山門建設」建造【工坊丹房】。";
        }
        else if (res.Herb < pillHerbCost || res.Silver < 80)
        {
            _pillBtn.Disabled = true;
            _pillBtn.TooltipText = FormatShortfallTooltip("煉丹資源不足", Math.Max(0, 80 - res.Silver), 0, Math.Max(0, pillHerbCost - res.Herb), 0);
        }
        else
        {
            _pillBtn.Disabled = false;
            _pillBtn.TooltipText = $"煉製【破境丹 ×1】（消耗 {pillHerbCost}藥/80銀）";
        }

        // Unlock Manual from Scrolls (2 ManualScroll)
        var (lockedBasic, lockedAdv, lockedMaster) = _engine.GetLockedManualCountsByTier(_state);
        var lockedTierSummary = $"未收錄：入門 {lockedBasic} / 上乘 {lockedAdv} / 鎮派 {lockedMaster}";
        if (libLv < 1)
        {
            _scrollBtn.Disabled = true;
            _scrollBtn.TooltipText = $"需先於「山門建設」建造【藏經閣】。\n{lockedTierSummary}";
        }
        else if (res.ManualScroll < 2)
        {
            _scrollBtn.Disabled = true;
            _scrollBtn.TooltipText = FormatShortfallTooltip("殘卷不足", 0, 0, 0, Math.Max(0, 2 - res.ManualScroll))
                                     + $"\n優先復原：入門 → 上乘 → 鎮派（藏經閣 Lv.2 / 二流解鎖鎮派）\n{lockedTierSummary}";
        }
        else
        {
            _scrollBtn.Disabled = false;
            _scrollBtn.TooltipText = $"消耗 2 殘卷復原未收錄之秘籍。\n優先復原：入門 → 上乘 → 鎮派（藏經閣 Lv.2 / 二流解鎖鎮派）\n{lockedTierSummary}";
        }

        // Selected inventory item for Enhance / Reforge
        EquipmentItemState? selectedItem = null;
        if (_invItemOption.Selected >= 0 && _invItemOption.Selected < _invItemIds.Count)
        {
            var id = _invItemIds[_invItemOption.Selected];
            selectedItem = _state.Sect.InventoryItems.FirstOrDefault(i => i.InstanceId == id);
            if (selectedItem is not null)
            {
                _invItemOption.TooltipText = _progService.GetItemFullTooltip(selectedItem);
                var rarity = _progService.GetItemRarity(selectedItem);
                var rarityLabel = DiscipleProgressionService.GetItemRarityDisplayName(rarity);
                var statSum = _progService.GetItemStatSummary(selectedItem);
                var effect = _progService.GetItemEffectDescription(selectedItem);
                var enhanceHint = selectedItem.EnhanceLevel < 5
                    ? _progService.GetItemNextEnhanceDelta(selectedItem)
                    : "已滿強化(+5)";
                var effectPart = string.IsNullOrEmpty(effect) ? "" : $"\n特效：{effect}";
                _invItemPreviewLabel.Text = $"[{rarityLabel}] {statSum}  |  {enhanceHint}{effectPart}";
                _invItemPreviewLabel.AddThemeColorOverride("font_color", Color.FromHtml(DiscipleProgressionService.GetItemRarityColorHex(rarity)));
            }
            else
            {
                _invItemOption.TooltipText = "倉庫目前無裝備";
                _invItemPreviewLabel.Text = "";
            }
        }
        else
        {
            _invItemOption.TooltipText = "倉庫目前無裝備";
            _invItemPreviewLabel.Text = "倉庫目前無可用裝備。";
            _invItemPreviewLabel.AddThemeColorOverride("font_color", ThemeHelper.TextMuted);
        }

        // Enhance (6 Ore + 90 Silver)
        if (workLv < 1)
        {
            _enhBtn.Disabled = true;
            _enhBtn.TooltipText = "需先於「山門建設」建造【工坊丹房】。";
        }
        else if (selectedItem is null)
        {
            _enhBtn.Disabled = true;
            _enhBtn.TooltipText = "請先於下拉選單選擇倉庫內裝備。";
        }
        else if (selectedItem.EnhanceLevel >= 5)
        {
            _enhBtn.Disabled = true;
            _enhBtn.TooltipText = "此裝備已達最高強化等級（+5）。";
        }
        else if (res.Ore < 6 || res.Silver < 90)
        {
            _enhBtn.Disabled = true;
            _enhBtn.TooltipText = FormatShortfallTooltip("強化資源不足", Math.Max(0, 90 - res.Silver), Math.Max(0, 6 - res.Ore), 0, 0);
        }
        else
        {
            _enhBtn.Disabled = false;
            _enhBtn.TooltipText = $"強化至 +{selectedItem.EnhanceLevel + 1}（消耗 6礦/90銀）";
        }

        // Reforge (8 Ore + 110 Silver)
        if (workLv < 1)
        {
            _refBtn.Disabled = true;
            _refBtn.TooltipText = "需先於「山門建設」建造【工坊丹房】。";
        }
        else if (selectedItem is null)
        {
            _refBtn.Disabled = true;
            _refBtn.TooltipText = "請先於下拉選單選擇倉庫內裝備。";
        }
        else if (res.Ore < 8 || res.Silver < 110)
        {
            _refBtn.Disabled = true;
            _refBtn.TooltipText = FormatShortfallTooltip("洗煉資源不足", Math.Max(0, 110 - res.Silver), Math.Max(0, 8 - res.Ore), 0, 0);
        }
        else
        {
            _refBtn.Disabled = false;
            _refBtn.TooltipText = "重洗裝備詞條（消耗 8礦/110銀）";
        }

        // Custom Skill Fusion (LibraryHall >= 1, preview starts with ✓, 2 ManualScroll + 250 Silver)
        var previewReady = _fusionPreviewLabel?.Text.StartsWith("✓") ?? false;
        if (libLv < 1)
        {
            _fuseBtn.Disabled = true;
            _fuseBtn.TooltipText = "需先於「山門建設」建造【藏經閣】。";
        }
        else if (!previewReady)
        {
            _fuseBtn.Disabled = true;
            _fuseBtn.TooltipText = string.IsNullOrEmpty(_fusionPreviewLabel?.Text)
                ? "請選擇達標的主外功（Lv.5）與輔武學（Lv.3+）。"
                : _fusionPreviewLabel.Text;
        }
        else if (res.ManualScroll < 2 || res.Silver < 250)
        {
            _fuseBtn.Disabled = true;
            _fuseBtn.TooltipText = FormatShortfallTooltip("自創資源不足", Math.Max(0, 250 - res.Silver), 0, 0, Math.Max(0, 2 - res.ManualScroll));
        }
        else
        {
            _fuseBtn.Disabled = false;
            _fuseBtn.TooltipText = "消耗 2殘卷/250銀 融會自創絕學。";
        }
    }

    private static string FormatShortfallTooltip(string prefix, int missSilver, int missOre, int missHerb, int missScroll)
    {
        var parts = new List<string>();
        if (missSilver > 0) parts.Add($"{missSilver}銀");
        if (missOre > 0) parts.Add($"{missOre}礦");
        if (missHerb > 0) parts.Add($"{missHerb}藥");
        if (missScroll > 0) parts.Add($"{missScroll}殘卷");
        return parts.Count > 0 ? $"{prefix}（缺 {string.Join("、", parts)}）" : prefix;
    }

    private void RefreshFusionSkillOptions()
    {
        _fusionPrimaryOption.Clear();
        _fusionSecondaryOption.Clear();
        _fusionPrimaryIds.Clear();
        _fusionSecondaryIds.Clear();

        var alive = _state.Disciples.Where(x => x.InjuryStatus != InjuryStatus.Dead).ToList();
        if (_fusionDiscOption.Selected < 0 || _fusionDiscOption.Selected >= alive.Count)
        {
            _fusionPreviewLabel.Text = "";
            return;
        }

        var disc = alive[_fusionDiscOption.Selected];
        foreach (var m in disc.LearnedSkills.Values.OrderByDescending(x => x.Level))
        {
            _progService.TryGetSkillInfo(m.SkillId, out var name, out var slot);
            if (slot == SkillSlotType.Active)
            {
                _fusionPrimaryOption.AddItem($"主:{name} (Lv.{m.Level})");
                _fusionPrimaryIds.Add(m.SkillId);
            }
            _fusionSecondaryOption.AddItem($"輔:{name} (Lv.{m.Level})");
            _fusionSecondaryIds.Add(m.SkillId);
        }

        if (_fusionSecondaryIds.Count > 1 && _fusionPrimaryIds.Count > 0 && _fusionSecondaryIds[0] == _fusionPrimaryIds[0])
        {
            _fusionSecondaryOption.Selected = 1;
        }

        UpdateFusionPreview();
    }

    private void UpdateFusionPreview()
    {
        var alive = _state.Disciples.Where(x => x.InjuryStatus != InjuryStatus.Dead).ToList();
        if (_fusionDiscOption.Selected < 0 || _fusionDiscOption.Selected >= alive.Count
            || _fusionPrimaryOption.Selected < 0 || _fusionPrimaryOption.Selected >= _fusionPrimaryIds.Count
            || _fusionSecondaryOption.Selected < 0 || _fusionSecondaryOption.Selected >= _fusionSecondaryIds.Count)
        {
            _fusionPreviewLabel.Text = "請選擇主外功與輔武學。";
            return;
        }

        var disc = alive[_fusionDiscOption.Selected];
        var primary = _fusionPrimaryIds[_fusionPrimaryOption.Selected];
        var secondary = _fusionSecondaryIds[_fusionSecondaryOption.Selected];
        var preview = _engine.PreviewCustomSkillFusion(_state, disc.Id, primary, secondary);
        _fusionPreviewLabel.Text = preview;
        _fusionPreviewLabel.AddThemeColorOverride("font_color",
            preview.StartsWith("✓") ? Color.FromHtml("#68D391") : ThemeHelper.TextMuted);
        UpdateActionButtonStates();
    }

    private void TryFuseCustomSkill()
    {
        var alive = _state.Disciples.Where(x => x.InjuryStatus != InjuryStatus.Dead).ToList();
        if (_fusionDiscOption.Selected < 0 || _fusionDiscOption.Selected >= alive.Count
            || _fusionPrimaryOption.Selected < 0 || _fusionPrimaryOption.Selected >= _fusionPrimaryIds.Count
            || _fusionSecondaryOption.Selected < 0 || _fusionSecondaryOption.Selected >= _fusionSecondaryIds.Count) return;
        var disc = alive[_fusionDiscOption.Selected];
        var primary = _fusionPrimaryIds[_fusionPrimaryOption.Selected];
        var secondary = _fusionSecondaryIds[_fusionSecondaryOption.Selected];
        Notify(_engine.FuseCustomSkill(_state, disc.Id, primary, secondary, _fusionNameInput.Text));
    }

    private void Notify(CampaignActionResult res)
    {
        _statusBanner.Text = res.Message;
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
