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

        _craftOption.Clear();
        _craftDefIds.Clear();
        _legendaryOption.Clear();
        _legendaryDefIds.Clear();
        foreach (var eq in progCatalog.EquipmentDefs)
        {
            var slotLabel = eq.Slot == EquipmentSlot.Weapon ? "兵器" : "護甲";
            if (eq.Rarity == ItemRarity.Legendary)
            {
                _legendaryOption.AddItem($"{eq.Name} ({slotLabel})");
                _legendaryDefIds.Add(eq.Id);
            }
            else
            {
                _craftOption.AddItem($"{eq.Name} ({slotLabel})");
                _craftDefIds.Add(eq.Id);
            }
        }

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

        var qiyuBtn = new Button { Text = "江湖探訪（奇遇）" };
        qiyuBtn.Pressed += () => TriggerQiyuRequested?.Invoke();
        stripRow.AddChild(qiyuBtn);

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
        var hallTitle = new Label { Text = "六大核心堂口（可升級 / 指派堂主）" };
        hallTitle.AddThemeFontSizeOverride("font_size", 16);
        hallTitle.AddThemeColorOverride("font_color", ThemeHelper.GoldAccent);
        hallVBox.AddChild(hallTitle);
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
        _craftOption = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        craftRow.AddChild(_craftOption);
        var craftBtn = new Button { Text = "打造" };
        craftBtn.Pressed += () =>
        {
            if (_craftOption.Selected >= 0 && _craftOption.Selected < _craftDefIds.Count)
            {
                Notify(_engine.CraftEquipment(_state, _craftDefIds[_craftOption.Selected]));
            }
        };
        craftRow.AddChild(craftBtn);

        var legRow = new HBoxContainer();
        legRow.AddThemeConstantOverride("separation", 6);
        rVBox.AddChild(legRow);
        _legendaryOption = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        legRow.AddChild(_legendaryOption);
        var legBtn = ThemeHelper.CreateAccentButton("鍛造傳世", ThemeHelper.GoldAccent, Color.FromHtml("#3C311D"), 13);
        legBtn.Pressed += () =>
        {
            if (_legendaryOption.Selected >= 0 && _legendaryOption.Selected < _legendaryDefIds.Count)
                Notify(_engine.ForgeLegendaryEquipment(_state, _legendaryDefIds[_legendaryOption.Selected]));
        };
        legRow.AddChild(legBtn);

        var utilRow = new HBoxContainer();
        utilRow.AddThemeConstantOverride("separation", 6);
        rVBox.AddChild(utilRow);
        var pillBtn = new Button { Text = "煉破境丹 (10藥+80銀)", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        pillBtn.Pressed += () => Notify(_engine.RefineBreakthroughPill(_state));
        utilRow.AddChild(pillBtn);
        var scrollBtn = new Button { Text = "解鎖秘籍 (2殘卷)", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        scrollBtn.Pressed += () => Notify(_engine.UnlockManualFromScrolls(_state));
        utilRow.AddChild(scrollBtn);

        var invRow = new HBoxContainer();
        invRow.AddThemeConstantOverride("separation", 6);
        rVBox.AddChild(invRow);
        _invItemOption = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        invRow.AddChild(_invItemOption);
        var enhBtn = new Button { Text = "強化(6礦+90銀)" };
        enhBtn.Pressed += () =>
        {
            if (_invItemOption.Selected >= 0 && _invItemOption.Selected < _invItemIds.Count)
                Notify(_engine.EnhanceEquipment(_state, _invItemIds[_invItemOption.Selected]));
        };
        invRow.AddChild(enhBtn);
        var refBtn = new Button { Text = "洗詞條(8礦+110銀)" };
        refBtn.Pressed += () =>
        {
            if (_invItemOption.Selected >= 0 && _invItemOption.Selected < _invItemIds.Count)
                Notify(_engine.ReforgeEquipmentAffixes(_state, _invItemIds[_invItemOption.Selected]));
        };
        invRow.AddChild(refBtn);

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
        var fuseBtn = new Button { Text = "融會自創" };
        fuseBtn.Pressed += TryFuseCustomSkill;
        fuseRow.AddChild(fuseBtn);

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

        var yp = _engine.PreviewNextDecadeYield(_state);
        var monthNote = yp.IsMonthEndNext
            ? $"  |  月結俸祿-{yp.MonthlySalaryIfEnd} / 分舵+{yp.MonthlyBranchSilverIfEnd}銀+{yp.MonthlyBranchRepIfEnd}望" + (yp.MonthlySynergyRepIfEnd > 0 ? $" / 風水+{yp.MonthlySynergyRepIfEnd}望" : "")
            : "";
        _statusBanner.Text = $"下旬預估：銀+{yp.SilverGain} / 礦+{yp.OreGain} / 藥+{yp.HerbGain}" + (yp.ActiveSynergyCount > 0 ? $"（含{yp.ActiveSynergyCount}條風水）" : "") + monthNote;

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
            var upBtn = new Button
            {
                Text = !isBuilt ? "需先建造" : (canUp ? $"升級 ({def.UpgradeSilverCosts[hs.Level]}銀/{def.UpgradeOreCosts[hs.Level]}礦)" : "已滿級"),
                Disabled = !canUp
            };
            var hid = def.Id;
            upBtn.Pressed += () => Notify(_engine.UpgradeHall(_state, hid));
            top.AddChild(upBtn);

            var desc = new Label { Text = def.Description, AutowrapMode = TextServer.AutowrapMode.WordSmart };
            desc.AddThemeFontSizeOverride("font_size", 12);
            desc.AddThemeColorOverride("font_color", ThemeHelper.TextMuted);
            v.AddChild(desc);

            var headOpt = new OptionButton();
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
            v.AddChild(headOpt);

            _hallsList.AddChild(box);
        }

        // Disciple schedules
        ClearChildren(_scheduleList);
        foreach (var d in _state.Disciples.Where(x => x.InjuryStatus != InjuryStatus.Dead))
        {
            var box = new PanelContainer();
            box.AddThemeStyleboxOverride("panel", ThemeHelper.MakeBox(ThemeHelper.PanelAlt, ThemeHelper.BorderSubtle, 1, 6, 8));
            var h = new HBoxContainer();
            h.AddThemeConstantOverride("separation", 8);
            box.AddChild(h);

            var skillHint = "";
            if (d.ScheduledActivity == DiscipleActivity.TrainSkill)
            {
                var sid = d.ScheduledSkillId ?? d.Loadout.ActiveSkillId;
                var lv = d.LearnedSkills.GetValueOrDefault(sid)?.Level ?? 1;
                skillHint = $"\n[演練 Lv.{lv}]";
            }
            var nameLbl = new Label
            {
                Text = $"{d.Name}\n{DiscipleProgressionService.GetInjuryDisplayName(d.InjuryStatus)}" + (d.InjuryDecadesLeft > 0 ? $"({d.InjuryDecadesLeft}旬)" : "") + skillHint,
                CustomMinimumSize = new Vector2(118, 0)
            };
            nameLbl.AddThemeFontSizeOverride("font_size", 13);
            h.AddChild(nameLbl);

            var actOpt = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill };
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

            _scheduleList.AddChild(box);
        }

        // Inventory items for Enhance / Reforge
        _invItemOption.Clear();
        _invItemIds.Clear();
        foreach (var item in _state.Sect.InventoryItems)
        {
            var name = _progService.GetItemDisplayName(item);
            var stats = _progService.GetItemStatSummary(item);
            _invItemOption.AddItem($"{name} ({stats})");
            _invItemIds.Add(item.InstanceId);
        }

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
                var btn = new Button { Text = "招募" };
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
