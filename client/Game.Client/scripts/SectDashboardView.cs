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
    private SectWorkshopPanel _workshopPanel = null!;
    private RichTextLabel _chronicleLog = null!;
    private Label _statusBanner = null!;
    private Button _payArrearsBtn = null!;
    private Button _autoAssignHallHeadsBtn = null!;
    private Button _qiyuBtn = null!;
    private Button _advanceBtn = null!;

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

        _workshopPanel.Initialize(progCatalog, progService, engine, state);
        RefreshAll();
    }

    public void BindState(GameState state)
    {
        _state = state;
        _workshopPanel.BindState(state);
        RefreshAll();
    }

    private void BuildUi()
    {
        var root = new VBoxContainer();
        ThemeHelper.ApplyFullRect(root);
        root.AddThemeConstantOverride("separation", 8);
        AddChild(root);

        // Top action strip
        var strip = new PanelContainer();
        root.AddChild(strip);
        var stripRow = new HBoxContainer();
        stripRow.AddThemeConstantOverride("separation", 10);
        strip.AddChild(stripRow);

        _statusBanner = new Label
        {
            Text = "排程本旬堂口與修煉後，點擊推進結算。",
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            VerticalAlignment = VerticalAlignment.Center,
            ClipText = true,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis
        };
        _statusBanner.AddThemeFontSizeOverride("font_size", 14);
        _statusBanner.AddThemeColorOverride("font_color", ThemeHelper.TextMuted);
        stripRow.AddChild(_statusBanner);

        _payArrearsBtn = ThemeHelper.CreateAccentButton("補發欠薪", ThemeHelper.BleedRed, Color.FromHtml("#4A2024"), 13);
        _payArrearsBtn.Visible = false;
        _payArrearsBtn.Pressed += () => Notify(_engine.PaySalaryArrears(_state));
        stripRow.AddChild(_payArrearsBtn);

        _qiyuBtn = new Button { Text = "江湖探訪（奇遇）" };
        _qiyuBtn.Pressed += () => TriggerQiyuRequested?.Invoke();
        stripRow.AddChild(_qiyuBtn);

        var saveBtn = new Button { Text = "儲存進度" };
        saveBtn.Pressed += () => SaveRequested?.Invoke();
        stripRow.AddChild(saveBtn);

        var loadBtn = new Button { Text = "讀取存檔" };
        loadBtn.Pressed += () => LoadRequested?.Invoke();
        stripRow.AddChild(loadBtn);

        _advanceBtn = ThemeHelper.CreateAccentButton("結束本旬 → 推進結算", ThemeHelper.GoldAccent, Color.FromHtml("#3C311D"), 15);
        _advanceBtn.Pressed += () =>
        {
            if (_state is null || _state.Clock.Phase == CampaignPhase.GameOver) return;
            AdvanceDecadeRequested?.Invoke();
        };
        stripRow.AddChild(_advanceBtn);

        // Balanced 3 Columns
        var cols = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        cols.AddThemeConstantOverride("separation", 12);
        root.AddChild(cols);

        // Left: 6 Core Halls
        var hallPanel = new PanelContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsStretchRatio = 0.95f,
            SizeFlagsVertical = SizeFlags.ExpandFill
        };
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
        var hallScroll = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        hallVBox.AddChild(hallScroll);
        _hallsList = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _hallsList.AddThemeConstantOverride("separation", 6);
        hallScroll.AddChild(_hallsList);

        // Center: Disciple Decade Schedule
        var schPanel = new PanelContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsStretchRatio = 1.00f,
            SizeFlagsVertical = SizeFlags.ExpandFill
        };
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
        var schScroll = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        schVBox.AddChild(schScroll);
        _scheduleList = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _scheduleList.AddThemeConstantOverride("separation", 6);
        schScroll.AddChild(_scheduleList);

        // Right: Workshop / Library / Recruit (Scrollable) + Chronicle
        var rightPanel = new PanelContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsStretchRatio = 1.15f,
            CustomMinimumSize = new Vector2(460, 0),
            SizeFlagsVertical = SizeFlags.ExpandFill
        };
        cols.AddChild(rightPanel);
        var rSplit = new VBoxContainer();
        rSplit.AddThemeConstantOverride("separation", 8);
        rightPanel.AddChild(rSplit);

        var rScroll = new ScrollContainer
        {
            SizeFlagsVertical = SizeFlags.ExpandFill,
            SizeFlagsStretchRatio = 1.65f,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
        };
        rSplit.AddChild(rScroll);

        var rVBox = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        rVBox.AddThemeConstantOverride("separation", 10);
        rScroll.AddChild(rVBox);

        _workshopPanel = new SectWorkshopPanel { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _workshopPanel.ActionExecuted += Notify;
        rVBox.AddChild(_workshopPanel);

        var recTitle = new Label { Text = "招募名冊（月初刷新）" };
        recTitle.AddThemeFontSizeOverride("font_size", 15);
        recTitle.AddThemeColorOverride("font_color", ThemeHelper.PlayerAccent);
        rVBox.AddChild(recTitle);

        _recruitList = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _recruitList.AddThemeConstantOverride("separation", 4);
        rVBox.AddChild(_recruitList);

        // Bottom Chronicle Box (guaranteed readable height)
        var logBox = new PanelContainer
        {
            SizeFlagsVertical = SizeFlags.ExpandFill,
            SizeFlagsStretchRatio = 0.65f,
            CustomMinimumSize = new Vector2(0, 120)
        };
        logBox.AddThemeStyleboxOverride("panel", ThemeHelper.MakeBox(Color.FromHtml("#14171D"), ThemeHelper.BorderSubtle, 1, 6, 8));
        rSplit.AddChild(logBox);
        var logVBox = new VBoxContainer();
        logVBox.AddThemeConstantOverride("separation", 4);
        logBox.AddChild(logVBox);
        var logTitle = new Label { Text = "宗門記事" };
        logTitle.AddThemeFontSizeOverride("font_size", 14);
        logTitle.AddThemeColorOverride("font_color", ThemeHelper.TextMuted);
        logVBox.AddChild(logTitle);
        _chronicleLog = new RichTextLabel
        {
            BbcodeEnabled = true,
            SizeFlagsVertical = SizeFlags.ExpandFill
        };
        logVBox.AddChild(_chronicleLog);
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

        var yp = _engine.PreviewNextDecadeYield(_state);
        var dutyRepNote = yp.DutyReputationGain > 0 ? $" / 望+{yp.DutyReputationGain}" : "";
        var monthNote = yp.IsMonthEndNext
            ? $"  |  月結俸祿-{yp.MonthlySalaryIfEnd} / 分舵+{yp.MonthlyBranchSilverIfEnd}銀+{yp.MonthlyBranchRepIfEnd}望"
              + (yp.MonthlySynergyRepIfEnd > 0 ? $" / 風水+{yp.MonthlySynergyRepIfEnd}望" : "")
              + (yp.MonthlyMainHallRepIfEnd > 0 ? $" / 堂主+{yp.MonthlyMainHallRepIfEnd}望" : "")
            : "";
        var arrearsPrefix = res.SalaryArrears > 0 ? $"⚠ 欠薪 {res.SalaryArrears}銀(-25%修煉) │ " : "";
        _statusBanner.Text = $"{arrearsPrefix}下旬預估：銀+{yp.SilverGain} / 礦+{yp.OreGain} / 藥+{yp.HerbGain}{dutyRepNote}" + (yp.ActiveSynergyCount > 0 ? $"（含{yp.ActiveSynergyCount}條風水）" : "") + monthNote;
        _statusBanner.TooltipText = _statusBanner.Text;
        _statusBanner.AddThemeColorOverride("font_color", res.SalaryArrears > 0 ? ThemeHelper.BleedRed : ThemeHelper.TextMuted);

        _payArrearsBtn.Visible = res.SalaryArrears > 0;
        if (res.SalaryArrears > 0)
        {
            _payArrearsBtn.Disabled = res.Silver <= 0;
            _payArrearsBtn.TooltipText = res.Silver <= 0
                ? $"銀兩不足（尚欠 {res.SalaryArrears} 銀兩）"
                : $"補發積欠俸祿（最多扣 {Math.Min(res.Silver, res.SalaryArrears)} 銀兩）";
        }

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
            top.AddThemeConstantOverride("separation", 6);
            v.AddChild(top);
            var isBuilt = hs.Level > 0;
            var lbl = new Label
            {
                Text = isBuilt ? $"{def.Name}  Lv.{hs.Level}/{def.MaxLevel}" : $"{def.Name}  [未建造 — 至「山門建設」]",
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                ClipText = true,
                TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis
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
            var upTooltip = !isBuilt
                ? $"請先至「山門建設」選地建造【{def.Name}】。"
                : (!canUp
                    ? $"【{def.Name}】已達最高等級。"
                    : (!canAffordUp
                        ? $"升級資源不足（缺 {shortage}）"
                        : $"升級【{def.Name}】至 Lv.{hs.Level + 1}（消耗 {silverCost}銀/{oreCost}礦）"));
            var upBtnText = !isBuilt
                ? "需先建造"
                : (canUp
                    ? (canAffordUp ? $"升級 ({silverCost}銀/{oreCost}礦)" : $"缺 {shortage}")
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
                headEffectLbl.AddThemeColorOverride("font_color", hasActiveHead ? ThemeHelper.SuccessGreen : ThemeHelper.TextMuted);
                v.AddChild(headEffectLbl);
            }

            var headOpt = new OptionButton { ClipText = true, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis };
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
            var nameLbl = new Label { Text = $"{d.Name} · {injuryText}" };
            nameLbl.AddThemeFontSizeOverride("font_size", 13);
            nameRow.AddChild(nameLbl);

            if (d.AssignedHallId is not null)
            {
                var hallName = _worldCatalog.GetHall(d.AssignedHallId).Name;
                var headBadge = new Label { Text = $"[堂主·{hallName}]" };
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
            var previewLbl = new Label
            {
                Text = preview.Summary,
                ClipText = true,
                TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
                TooltipText = preview.Summary
            };
            previewLbl.AddThemeFontSizeOverride("font_size", 11);
            previewLbl.AddThemeColorOverride("font_color", preview.IsWarning ? ThemeHelper.WarnAmber : ThemeHelper.SuccessGreen);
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

        // Workshop & Skill Fusion
        _workshopPanel.RefreshAll();

        // Recruits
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
    }

    private void Notify(CampaignActionResult res)
    {
        _statusBanner.Text = res.Message;
        _statusBanner.TooltipText = res.Message;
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
