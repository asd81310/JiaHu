using Godot;
using JiaHu.Core.Campaign;
using JiaHu.Core.Models;
using JiaHu.Core.Progression;

namespace JiaHu.Client;

public partial class DiscipleCultivationView : Control
{
    public event Action<string>? TreatRequested;
    public event Action? StateChanged;

    private GameCatalog _battleCatalog = null!;
    private ProgressionCatalog _progCatalog = null!;
    private DiscipleProgressionService _service = null!;
    private CampaignEngine _engine = null!;
    private GameState _state = null!;
    private string _selectedDiscipleId = "";

    private Label _resourcesLabel = null!;
    private VBoxContainer _discipleList = null!;

    private Label _discNameLabel = null!;
    private Label _discTitleLabel = null!;
    private Label _statsLabel = null!;
    private Label _traitsLabel = null!;
    private Label _buildSynergyLabel = null!;
    private ProgressBar _realmBar = null!;
    private Label _realmInfoLabel = null!;
    private Button _cultivateBtn = null!;
    private Button _breakthroughBtn = null!;
    private Label _injuryStateLabel = null!;
    private Button _treatBtn = null!;

    private OptionButton _weaponOption = null!;
    private OptionButton _armorOption = null!;
    private Label _weaponCurLabel = null!;
    private Label _weaponEffectLabel = null!;
    private Label _weaponCandPreviewLabel = null!;
    private Label _armorCurLabel = null!;
    private Label _armorEffectLabel = null!;
    private Label _armorCandPreviewLabel = null!;
    private readonly List<string> _weaponInstanceIds = [];
    private readonly List<string> _armorInstanceIds = [];

    private VBoxContainer _learnedList = null!;
    private VBoxContainer _libraryList = null!;
    private Label _lockedManualHintLabel = null!;
    private RichTextLabel _logLabel = null!;

    public override void _Ready()
    {
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        SizeFlagsVertical = SizeFlags.ExpandFill;
        BuildUi();
    }

    public void Initialize(
        GameCatalog battleCatalog,
        ProgressionCatalog progCatalog,
        DiscipleProgressionService service,
        CampaignEngine engine,
        GameState state)
    {
        _battleCatalog = battleCatalog;
        _progCatalog = progCatalog;
        _service = service;
        _engine = engine;
        _state = state;
        _selectedDiscipleId = state.Disciples.FirstOrDefault()?.Id ?? "";

        AppendLog($"[color=#E6B85C]已載入宗門【{state.Sect.Name}】（核心弟子 {state.Disciples.Count} 人、藏經閣秘籍 {state.Sect.UnlockedManualIds.Count} 本、倉庫裝備 {state.Sect.InventoryItems.Count} 件）。[/color]");
        RefreshAll();
    }

    private void BuildUi()
    {
        var columns = new HBoxContainer
        {
            AnchorsPreset = (int)LayoutPreset.FullRect,
            AnchorRight = 1,
            AnchorBottom = 1
        };
        columns.AddThemeConstantOverride("separation", 12);
        AddChild(columns);

        // Left column: resources + disciple roster
        var leftPanel = new PanelContainer { CustomMinimumSize = new Vector2(355, 0), SizeFlagsVertical = SizeFlags.ExpandFill };
        columns.AddChild(leftPanel);
        var leftVBox = new VBoxContainer();
        leftVBox.AddThemeConstantOverride("separation", 8);
        leftPanel.AddChild(leftVBox);

        var leftHeaderRow = new HBoxContainer();
        leftHeaderRow.AddThemeConstantOverride("separation", 8);
        leftVBox.AddChild(leftHeaderRow);
        var leftTitle = new Label { Text = "核心弟子名冊", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        leftTitle.AddThemeFontSizeOverride("font_size", 18);
        leftTitle.AddThemeColorOverride("font_color", ThemeHelper.GoldAccent);
        leftHeaderRow.AddChild(leftTitle);
        var autoEquipBtn = ThemeHelper.CreateAccentButton("自動配裝", ThemeHelper.PlayerAccent, Color.FromHtml("#1D383A"), 12);
        autoEquipBtn.Pressed += () =>
        {
            var res = _service.AutoEquipAvailableItems(_state);
            AppendLog(res.Message);
            RefreshAll();
            StateChanged?.Invoke();
        };
        leftHeaderRow.AddChild(autoEquipBtn);

        _resourcesLabel = new Label
        {
            Text = "",
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        };
        _resourcesLabel.AddThemeFontSizeOverride("font_size", 13);
        _resourcesLabel.AddThemeColorOverride("font_color", ThemeHelper.TextMuted);
        leftVBox.AddChild(_resourcesLabel);

        var leftScroll = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        leftVBox.AddChild(leftScroll);
        _discipleList = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _discipleList.AddThemeConstantOverride("separation", 8);
        leftScroll.AddChild(_discipleList);

        // Center column: selected disciple details, realm, equipment, injury sandbox
        var centerPanel = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill };
        columns.AddChild(centerPanel);
        var centerVBox = new VBoxContainer();
        centerVBox.AddThemeConstantOverride("separation", 10);
        centerPanel.AddChild(centerVBox);

        _discNameLabel = new Label { Text = "" };
        _discNameLabel.AddThemeFontSizeOverride("font_size", 24);
        _discNameLabel.AddThemeColorOverride("font_color", ThemeHelper.GoldAccent);
        centerVBox.AddChild(_discNameLabel);

        _discTitleLabel = new Label { Text = "" };
        _discTitleLabel.AddThemeFontSizeOverride("font_size", 14);
        _discTitleLabel.AddThemeColorOverride("font_color", ThemeHelper.TextMuted);
        centerVBox.AddChild(_discTitleLabel);

        var statsBox = new PanelContainer();
        statsBox.AddThemeStyleboxOverride("panel", ThemeHelper.MakeBox(ThemeHelper.PanelAlt, ThemeHelper.BorderSubtle, 1, 8, 12));
        centerVBox.AddChild(statsBox);
        _statsLabel = new Label { Text = "", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        _statsLabel.AddThemeFontSizeOverride("font_size", 15);
        statsBox.AddChild(_statsLabel);

        var traitBox = new PanelContainer();
        traitBox.AddThemeStyleboxOverride("panel", ThemeHelper.MakeBox(ThemeHelper.PanelAlt, ThemeHelper.PlayerAccent, 1, 8, 12));
        centerVBox.AddChild(traitBox);
        _traitsLabel = new Label { Text = "", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        _traitsLabel.AddThemeFontSizeOverride("font_size", 13);
        traitBox.AddChild(_traitsLabel);

        var synergyBox = new PanelContainer();
        synergyBox.AddThemeStyleboxOverride("panel", ThemeHelper.MakeBox(ThemeHelper.PanelAlt, ThemeHelper.QiCyan, 1, 6, 10));
        centerVBox.AddChild(synergyBox);
        _buildSynergyLabel = new Label { Text = "", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        _buildSynergyLabel.AddThemeFontSizeOverride("font_size", 12);
        synergyBox.AddChild(_buildSynergyLabel);

        // Realm breakthrough section
        var realmPanel = new PanelContainer();
        realmPanel.AddThemeStyleboxOverride("panel", ThemeHelper.MakeBox(ThemeHelper.PanelAlt, ThemeHelper.GoldAccent, 1, 8, 12));
        centerVBox.AddChild(realmPanel);
        var realmVBox = new VBoxContainer();
        realmVBox.AddThemeConstantOverride("separation", 6);
        realmPanel.AddChild(realmVBox);

        _realmInfoLabel = new Label { Text = "", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        _realmInfoLabel.AddThemeFontSizeOverride("font_size", 14);
        realmVBox.AddChild(_realmInfoLabel);

        _realmBar = ThemeHelper.CreateBar(ThemeHelper.GoldAccent, 14, 100);
        realmVBox.AddChild(_realmBar);

        var realmBtns = new HBoxContainer();
        realmBtns.AddThemeConstantOverride("separation", 10);
        realmVBox.AddChild(realmBtns);

        _cultivateBtn = ThemeHelper.CreateAccentButton("掌門指點 (-60銀)", ThemeHelper.PlayerAccent, Color.FromHtml("#1D383A"), 14);
        _cultivateBtn.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _cultivateBtn.Pressed += () => ExecuteCampaignAction(_engine.CoachDiscipleRealm(_state, _selectedDiscipleId));
        realmBtns.AddChild(_cultivateBtn);

        _breakthroughBtn = ThemeHelper.CreateAccentButton("境界突破", ThemeHelper.GoldAccent, Color.FromHtml("#3C311D"), 14);
        _breakthroughBtn.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _breakthroughBtn.Pressed += () => ExecuteAction(_service.AttemptBreakthrough(_state, _selectedDiscipleId));
        realmBtns.AddChild(_breakthroughBtn);

        // Equipment section
        var eqPanel = new PanelContainer();
        eqPanel.AddThemeStyleboxOverride("panel", ThemeHelper.MakeBox(ThemeHelper.PanelAlt, ThemeHelper.BorderSubtle, 1, 8, 12));
        centerVBox.AddChild(eqPanel);
        var eqVBox = new VBoxContainer();
        eqVBox.AddThemeConstantOverride("separation", 8);
        eqPanel.AddChild(eqVBox);

        var eqTitle = new Label { Text = "裝備穿脫（倉庫守恆）" };
        eqTitle.AddThemeFontSizeOverride("font_size", 15);
        eqTitle.AddThemeColorOverride("font_color", ThemeHelper.GoldAccent);
        eqVBox.AddChild(eqTitle);

        _weaponCurLabel = new Label { Text = "兵器：未裝備", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        _weaponCurLabel.AddThemeFontSizeOverride("font_size", 13);
        eqVBox.AddChild(_weaponCurLabel);
        _weaponEffectLabel = new Label { Text = "", AutowrapMode = TextServer.AutowrapMode.WordSmart, Visible = false };
        _weaponEffectLabel.AddThemeFontSizeOverride("font_size", 11);
        _weaponEffectLabel.AddThemeColorOverride("font_color", ThemeHelper.GoldAccent);
        eqVBox.AddChild(_weaponEffectLabel);
        var wRow = new HBoxContainer();
        wRow.AddThemeConstantOverride("separation", 6);
        eqVBox.AddChild(wRow);
        _weaponOption = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill, ClipText = true, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis };
        _weaponOption.ItemSelected += _ => UpdateEquipmentCandidatePreviews();
        wRow.AddChild(_weaponOption);
        var wEquip = new Button { Text = "裝備" };
        wEquip.Pressed += () =>
        {
            if (_weaponOption.Selected >= 0 && _weaponOption.Selected < _weaponInstanceIds.Count)
                ExecuteAction(_service.EquipItem(_state, _selectedDiscipleId, _weaponInstanceIds[_weaponOption.Selected]));
        };
        wRow.AddChild(wEquip);
        var wRemove = new Button { Text = "卸下" };
        wRemove.Pressed += () => ExecuteAction(_service.UnequipItem(_state, _selectedDiscipleId, EquipmentSlot.Weapon));
        wRow.AddChild(wRemove);
        _weaponCandPreviewLabel = new Label { Text = "", AutowrapMode = TextServer.AutowrapMode.WordSmart, Visible = false };
        _weaponCandPreviewLabel.AddThemeFontSizeOverride("font_size", 11);
        _weaponCandPreviewLabel.AddThemeColorOverride("font_color", ThemeHelper.TextMuted);
        eqVBox.AddChild(_weaponCandPreviewLabel);

        _armorCurLabel = new Label { Text = "護甲：未裝備", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        _armorCurLabel.AddThemeFontSizeOverride("font_size", 13);
        eqVBox.AddChild(_armorCurLabel);
        _armorEffectLabel = new Label { Text = "", AutowrapMode = TextServer.AutowrapMode.WordSmart, Visible = false };
        _armorEffectLabel.AddThemeFontSizeOverride("font_size", 11);
        _armorEffectLabel.AddThemeColorOverride("font_color", ThemeHelper.GoldAccent);
        eqVBox.AddChild(_armorEffectLabel);
        var aRow = new HBoxContainer();
        aRow.AddThemeConstantOverride("separation", 6);
        eqVBox.AddChild(aRow);
        _armorOption = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill, ClipText = true, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis };
        _armorOption.ItemSelected += _ => UpdateEquipmentCandidatePreviews();
        aRow.AddChild(_armorOption);
        var aEquip = new Button { Text = "裝備" };
        aEquip.Pressed += () =>
        {
            if (_armorOption.Selected >= 0 && _armorOption.Selected < _armorInstanceIds.Count)
                ExecuteAction(_service.EquipItem(_state, _selectedDiscipleId, _armorInstanceIds[_armorOption.Selected]));
        };
        aRow.AddChild(aEquip);
        var aRemove = new Button { Text = "卸下" };
        aRemove.Pressed += () => ExecuteAction(_service.UnequipItem(_state, _selectedDiscipleId, EquipmentSlot.Armor));
        aRow.AddChild(aRemove);
        _armorCandPreviewLabel = new Label { Text = "", AutowrapMode = TextServer.AutowrapMode.WordSmart, Visible = false };
        _armorCandPreviewLabel.AddThemeFontSizeOverride("font_size", 11);
        _armorCandPreviewLabel.AddThemeColorOverride("font_color", ThemeHelper.TextMuted);
        eqVBox.AddChild(_armorCandPreviewLabel);

        // Injury treatment bar (clean production UI, no debug simulation buttons)
        var injRow = new HBoxContainer();
        injRow.AddThemeConstantOverride("separation", 10);
        centerVBox.AddChild(injRow);
        _injuryStateLabel = new Label { Text = "傷勢狀態：健康", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _injuryStateLabel.AddThemeFontSizeOverride("font_size", 14);
        _injuryStateLabel.AddThemeColorOverride("font_color", ThemeHelper.TextMuted);
        injRow.AddChild(_injuryStateLabel);

        _treatBtn = ThemeHelper.CreateAccentButton("目前健康", ThemeHelper.GoldAccent, Color.FromHtml("#3A311E"), 13);
        _treatBtn.Disabled = true;
        _treatBtn.Pressed += () => TreatRequested?.Invoke(_selectedDiscipleId);
        injRow.AddChild(_treatBtn);

        // Right column: Martial Arts mastery + Library + log
        var rightPanel = new PanelContainer { CustomMinimumSize = new Vector2(540, 0), SizeFlagsVertical = SizeFlags.ExpandFill };
        columns.AddChild(rightPanel);
        var rightVBox = new VBoxContainer();
        rightVBox.AddThemeConstantOverride("separation", 8);
        rightPanel.AddChild(rightVBox);

        var learnedTitle = new Label { Text = "已習得武學（1～5 層熟練度）" };
        learnedTitle.AddThemeFontSizeOverride("font_size", 16);
        learnedTitle.AddThemeColorOverride("font_color", ThemeHelper.PlayerAccent);
        rightVBox.AddChild(learnedTitle);

        var learnedScroll = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill, SizeFlagsStretchRatio = 1.4f };
        rightVBox.AddChild(learnedScroll);
        _learnedList = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _learnedList.AddThemeConstantOverride("separation", 6);
        learnedScroll.AddChild(_learnedList);

        var libTitle = new Label { Text = "藏經閣可修習秘籍" };
        libTitle.AddThemeFontSizeOverride("font_size", 15);
        libTitle.AddThemeColorOverride("font_color", ThemeHelper.GoldAccent);
        rightVBox.AddChild(libTitle);

        var libScroll = new ScrollContainer { CustomMinimumSize = new Vector2(0, 175), SizeFlagsVertical = SizeFlags.ExpandFill, SizeFlagsStretchRatio = 0.85f };
        rightVBox.AddChild(libScroll);
        _libraryList = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _libraryList.AddThemeConstantOverride("separation", 6);
        libScroll.AddChild(_libraryList);

        _lockedManualHintLabel = new Label
        {
            Text = "",
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            Visible = false
        };
        _lockedManualHintLabel.AddThemeFontSizeOverride("font_size", 11);
        _lockedManualHintLabel.AddThemeColorOverride("font_color", ThemeHelper.TextMuted);
        rightVBox.AddChild(_lockedManualHintLabel);

        _logLabel = new RichTextLabel
        {
            BbcodeEnabled = true,
            ScrollFollowing = true,
            CustomMinimumSize = new Vector2(0, 120)
        };
        var logBox = new PanelContainer();
        logBox.AddThemeStyleboxOverride("panel", ThemeHelper.MakeBox(Color.FromHtml("#14171D"), ThemeHelper.BorderSubtle, 1, 6, 8));
        logBox.AddChild(_logLabel);
        rightVBox.AddChild(logBox);
    }

    private void ExecuteAction(ProgressionActionResult result)
    {
        if (!result.Success)
        {
            AppendLog($"[color=#E05A5A]• {result.Message}[/color]");
            return;
        }

        foreach (var evt in result.Events)
        {
            var color = evt is RealmBreakthroughEvent or SkillTierUnlockedEvent ? "#E6B85C" : "#9AE6B4";
            AppendLog($"[color={color}]• {evt.Message}[/color]");
        }
        RefreshAll();
        StateChanged?.Invoke();
    }

    private void ExecuteCampaignAction(CampaignActionResult result)
    {
        var color = result.Success ? "#9AE6B4" : "#E05A5A";
        AppendLog($"[color={color}]• {result.Message}[/color]");
        if (!result.Success) return;
        RefreshAll();
        StateChanged?.Invoke();
    }

    public void BindState(GameState state)
    {
        _state = state;
        if (!_state.Disciples.Any(d => d.Id == _selectedDiscipleId))
        {
            _selectedDiscipleId = _state.Disciples.FirstOrDefault()?.Id ?? "";
        }
        RefreshAll();
    }

    public void AppendExternalLog(string text)
    {
        AppendLog($"[color=#E6B85C]• {text}[/color]");
        RefreshAll();
    }

    public void RefreshAll()
    {
        if (_state is null) return;

        var res = _state.Sect.Resources;
        _resourcesLabel.Text =
            $"宗門：{ _state.Sect.Name }  |  破境丹：{res.BreakthroughPills} 顆\n" +
            $"藏經閣：{ _state.Sect.UnlockedManualIds.Count } 本  |  倉庫裝備：{ _state.Sect.InventoryItems.Count } 件";

        ClearChildren(_discipleList);
        foreach (var d in _state.Disciples)
        {
            var eff = _service.ComputeEffectiveStats(d);
            var realm = _progCatalog.GetRealm(d.RealmId);
            var selected = d.Id == _selectedDiscipleId;

            var isReady = _service.IsBreakthroughReady(_state, d);
            var realmProgress = realm.NextRealmId is null
                ? "巔峰"
                : $"修為 {d.RealmExp}/{realm.RequiredExpToNext}";
            var readyTag = isReady ? "  ✦可破境" : "";

            var card = new Button
            {
                Text = $"{d.Name}  [{realm.Name}]{readyTag}\n{realmProgress} | 戰力 {eff.CombatPowerScore} | {DiscipleProgressionService.GetInjuryDisplayName(d.InjuryStatus)} | 潛質 {d.Potential:F2}",
                Alignment = HorizontalAlignment.Left
            };
            card.AddThemeStyleboxOverride("normal", ThemeHelper.MakeBox(
                selected ? Color.FromHtml("#2B3445") : ThemeHelper.PanelAlt,
                (selected || isReady) ? ThemeHelper.GoldAccent : ThemeHelper.BorderSubtle,
                (selected || isReady) ? 2 : 1, 6, 8));
            var id = d.Id;
            card.Pressed += () =>
            {
                _selectedDiscipleId = id;
                RefreshAll();
            };
            _discipleList.AddChild(card);
        }

        var disc = _state.Disciples.FirstOrDefault(d => d.Id == _selectedDiscipleId);
        if (disc is null) return;

        var stats = _service.ComputeEffectiveStats(disc);
        var curRealm = _progCatalog.GetRealm(disc.RealmId);
        _discNameLabel.Text = $"{disc.Name}  [{curRealm.Name}]  戰力 {stats.CombatPowerScore}";
        _discTitleLabel.Text = $"{disc.Title}  |  潛質 {disc.Potential:F2}x  |  狀態：{DiscipleProgressionService.GetInjuryDisplayName(disc.InjuryStatus)}" +
                               (disc.InjuryDecadesLeft > 0 ? $"（餘 {disc.InjuryDecadesLeft} 旬）" : "");

        var isInjured = disc.InjuryStatus is InjuryStatus.LightInjury or InjuryStatus.SevereInjury;
        var injurySummary = DiscipleProgressionService.GetInjuryEffectSummary(disc.InjuryStatus);
        _injuryStateLabel.Text = isInjured
            ? $"傷勢狀態：{injurySummary}（餘 {disc.InjuryDecadesLeft} 旬；可排程休養或醫館急診）"
            : $"傷勢狀態：{injurySummary}";
        _injuryStateLabel.AddThemeColorOverride("font_color", isInjured ? ThemeHelper.BleedRed : Color.FromHtml("#9AE6B4"));
        var infLv = _state.Sect.Halls.GetValueOrDefault("InfirmaryHall")?.Level ?? 0;
        if (isInjured && infLv < 1)
        {
            _treatBtn.Disabled = true;
            _treatBtn.Text = "需先建造醫館";
            _treatBtn.TooltipText = "請先至「山門建設」建造【醫館】。";
        }
        else if (isInjured && res.Herb < 8)
        {
            _treatBtn.Disabled = true;
            _treatBtn.Text = $"醫館急診 (-8藥 · 缺{8 - res.Herb}藥)";
            _treatBtn.TooltipText = $"藥材不足，缺 {8 - res.Herb} 藥材。";
        }
        else if (isInjured)
        {
            _treatBtn.Disabled = false;
            _treatBtn.Text = "醫館急診 (-8藥)";
            _treatBtn.TooltipText = "";
        }
        else
        {
            _treatBtn.Disabled = true;
            _treatBtn.Text = "目前健康";
            _treatBtn.TooltipText = "";
        }

        _statsLabel.Text =
            $"氣血 {stats.MaxHp:F0}    攻擊 {stats.Atk:F1}    防禦 {stats.Def:F1}\n" +
            $"身法 {stats.Speed:F1}    韌性 {stats.MaxGuard:F0}    真氣上限 {stats.MaxQi:F0}\n" +
            $"傷勢倍率 {(stats.InjuryMultiplier * 100):F0}%    武學倍率 外{stats.ActiveSkillPowerMult:F2}x / 內{stats.InternalPowerMult:F2}x / 心{stats.PassivePowerMult:F2}x";

        var traitLines = disc.TraitIds.Select(tid =>
        {
            var t = _progCatalog.GetTrait(tid);
            return $"• 【{t.Name} ({t.Category})】{t.Description}";
        });
        _traitsLabel.Text = "先天特質：\n" + string.Join("\n", traitLines);

        var synergy = _service.AnalyzeDiscipleBuild(disc);
        var sharedPart = synergy.SharedTags.Count > 0
            ? $"共鳴：{string.Join(" · ", synergy.SharedTags)}"
            : (synergy.AllTags.Count > 0 ? $"標籤：{string.Join(" · ", synergy.AllTags)}" : "標籤：暫無");
        var fusionPrefix = synergy.HasFusionReadyPair ? "✦ " : "自創進度：";
        var fusionActionHint = synergy.HasFusionReadyPair ? "（至「宗門排程」消耗 2殘卷+250銀 執行）" : "";
        _buildSynergyLabel.Text =
            $"流派共鳴與自創進度  |  {sharedPart}\n" +
            $"流派建議：{synergy.Recommendation}\n" +
            $"{fusionPrefix}{synergy.FusionHint}{fusionActionHint}";
        _buildSynergyLabel.AddThemeColorOverride("font_color",
            synergy.HasFusionReadyPair ? ThemeHelper.GoldAccent : ThemeHelper.TextMain);

        var estRealmExp = _service.EstimateRealmExpGain(disc, 55);
        _cultivateBtn.Text = $"掌門指點 (-60銀 → +{estRealmExp}修為)";
        if (disc.InjuryStatus == InjuryStatus.Dead)
        {
            _cultivateBtn.Disabled = true;
            _cultivateBtn.TooltipText = "陣亡弟子無法接受指點";
        }
        else if (res.Silver < 60)
        {
            _cultivateBtn.Disabled = true;
            _cultivateBtn.TooltipText = $"缺 {60 - res.Silver} 銀";
        }
        else
        {
            _cultivateBtn.Disabled = false;
            _cultivateBtn.TooltipText = $"潛質 {disc.Potential:F2}x 與特質加成後實際獲得 +{estRealmExp} 修為";
        }

        if (curRealm.NextRealmId is null)
        {
            _realmInfoLabel.Text = $"境界：{curRealm.Name}（已達巔峰）";
            _realmBar.MaxValue = 1;
            _realmBar.Value = 1;
            _breakthroughBtn.Disabled = true;
            _breakthroughBtn.Text = "已達巔峰";
        }
        else
        {
            var next = _progCatalog.GetRealm(curRealm.NextRealmId);
            var bp = _service.PreviewBreakthrough(disc);
            var previewLine = bp is null
                ? ""
                : $"\n突破預覽：倍率 {bp.CurrentMultiplier:F2}x→{bp.NextMultiplier:F2}x · 戰力 +{bp.PowerDelta}（血+{bp.HpDelta:0} 攻+{bp.AtkDelta:0.#} 防+{bp.DefDelta:0.#} 韌+{bp.GuardDelta:0}）";
            _realmInfoLabel.Text = $"修為 {disc.RealmExp} / {curRealm.RequiredExpToNext} → 下一境【{next.Name}】（需破境丹 {curRealm.RequiredPillsToNext} 顆）{previewLine}";
            _realmBar.MaxValue = Math.Max(1, curRealm.RequiredExpToNext);
            _realmBar.Value = Math.Min(curRealm.RequiredExpToNext, disc.RealmExp);
            _breakthroughBtn.Disabled = disc.InjuryStatus == InjuryStatus.SevereInjury
                                        || disc.RealmExp < curRealm.RequiredExpToNext
                                        || _state.Sect.Resources.BreakthroughPills < curRealm.RequiredPillsToNext;
            _breakthroughBtn.Text = disc.InjuryStatus == InjuryStatus.SevereInjury ? "重傷禁止突破" : "境界突破";
        }

        // Equipment dropdowns
        if (disc.WeaponInstance is null)
        {
            _weaponCurLabel.Text = "兵器：未裝備";
            _weaponCurLabel.AddThemeColorOverride("font_color", ThemeHelper.TextMuted);
        }
        else
        {
            var wRarity = _service.GetItemRarity(disc.WeaponInstance);
            _weaponCurLabel.Text = $"兵器：{_service.GetItemDisplayName(disc.WeaponInstance)} [{DiscipleProgressionService.GetItemRarityDisplayName(wRarity)}]  {_service.GetItemStatSummary(disc.WeaponInstance)}";
            _weaponCurLabel.AddThemeColorOverride("font_color", Color.FromHtml(DiscipleProgressionService.GetItemRarityColorHex(wRarity)));
        }
        var wEffect = disc.WeaponInstance is null ? "" : _service.GetItemEffectDescription(disc.WeaponInstance);
        _weaponEffectLabel.Text = string.IsNullOrEmpty(wEffect) ? "" : $"特效：{wEffect}";
        _weaponEffectLabel.Visible = !string.IsNullOrEmpty(wEffect);

        if (disc.ArmorInstance is null)
        {
            _armorCurLabel.Text = "護甲：未裝備";
            _armorCurLabel.AddThemeColorOverride("font_color", ThemeHelper.TextMuted);
        }
        else
        {
            var aRarity = _service.GetItemRarity(disc.ArmorInstance);
            _armorCurLabel.Text = $"護甲：{_service.GetItemDisplayName(disc.ArmorInstance)} [{DiscipleProgressionService.GetItemRarityDisplayName(aRarity)}]  {_service.GetItemStatSummary(disc.ArmorInstance)}";
            _armorCurLabel.AddThemeColorOverride("font_color", Color.FromHtml(DiscipleProgressionService.GetItemRarityColorHex(aRarity)));
        }
        var aEffect = disc.ArmorInstance is null ? "" : _service.GetItemEffectDescription(disc.ArmorInstance);
        _armorEffectLabel.Text = string.IsNullOrEmpty(aEffect) ? "" : $"特效：{aEffect}";
        _armorEffectLabel.Visible = !string.IsNullOrEmpty(aEffect);

        _weaponOption.Clear();
        _weaponInstanceIds.Clear();
        _armorOption.Clear();
        _armorInstanceIds.Clear();
        var artisanRate = disc.TraitIds.Sum(tid => _progCatalog.GetTrait(tid).ProgressionMod.EquipmentStatBonusRate);
        foreach (var item in _state.Sect.InventoryItems)
        {
            var def = _progCatalog.GetEquipment(item.EquipmentDefId);
            var itemName = _service.GetItemDisplayName(item);
            var rarityLabel = DiscipleProgressionService.GetItemRarityDisplayName(_service.GetItemRarity(item));
            var statSummary = _service.GetItemStatSummary(item);
            var equipped = def.Slot == EquipmentSlot.Weapon ? disc.WeaponInstance : disc.ArmorInstance;
            string optionText;
            if (equipped is null)
            {
                optionText = artisanRate > 0
                    ? $"{itemName} [{rarityLabel}] ({statSummary} | 有效 {_service.GetItemDeltaSummary(item, null, artisanRate)})"
                    : $"{itemName} [{rarityLabel}] ({statSummary})";
            }
            else
            {
                var deltaSummary = _service.GetItemDeltaSummary(item, equipped, artisanRate);
                optionText = $"{itemName} [{rarityLabel}] ({statSummary} | {deltaSummary})";
            }

            if (def.Slot == EquipmentSlot.Weapon)
            {
                _weaponOption.AddItem(optionText);
                _weaponInstanceIds.Add(item.InstanceId);
            }
            else
            {
                _armorOption.AddItem(optionText);
                _armorInstanceIds.Add(item.InstanceId);
            }
        }
        UpdateEquipmentCandidatePreviews();

        // Learned skills
        var hasSecondaryReady = disc.LearnedSkills.Values.Any(m => m.Level >= 3);
        ClearChildren(_learnedList);
        foreach (var mastery in disc.LearnedSkills.Values.OrderBy(m => m.SkillId))
        {
            _service.TryGetSkillInfo(mastery.SkillId, out var sName, out var slot);
            var tierDef = _progCatalog.GetMasteryTier(mastery.Level);
            var isEquipped = disc.Loadout.ActiveSkillId == mastery.SkillId
                             || disc.Loadout.InternalArtId == mastery.SkillId
                             || disc.Loadout.PassiveRuleId == mastery.SkillId;
            var tags = _service.GetSkillTags(mastery.SkillId);
            var tagBadges = tags.Count > 0
                ? " " + string.Join("", tags.Select(t => $"[{DiscipleProgressionService.GetCombatTagDisplayName(t)}]"))
                : "";
            var fusionNote = "";
            if (tierDef.EnablesFusion && slot == SkillSlotType.Active)
            {
                var otherReady = disc.LearnedSkills.Values.Any(m => m.SkillId != mastery.SkillId && m.Level >= 3);
                fusionNote = otherReady ? " ✦可自創" : " ✦主滿層(待輔Lv.3)";
            }
            else if (slot == SkillSlotType.Active && mastery.Level >= 3)
            {
                fusionNote = $" · 距自創差{5 - mastery.Level}層";
            }
            else if (slot != SkillSlotType.Active && mastery.Level >= 3 && hasSecondaryReady)
            {
                fusionNote = " · 可作輔修";
            }

            var box = new PanelContainer();
            box.AddThemeStyleboxOverride("panel", ThemeHelper.MakeBox(
                ThemeHelper.PanelAlt,
                isEquipped ? ThemeHelper.PlayerAccent : ThemeHelper.BorderSubtle,
                isEquipped ? 2 : 1, 6, 8));
            var v = new VBoxContainer();
            v.AddThemeConstantOverride("separation", 3);
            box.AddChild(v);

            var top = new HBoxContainer();
            top.AddThemeConstantOverride("separation", 4);
            v.AddChild(top);
            var mTier = _service.GetMartialTier(mastery.SkillId);
            var tierBadge = new Label
            {
                Text = $"[{DiscipleProgressionService.GetMartialTierDisplayName(mTier)}]"
            };
            tierBadge.AddThemeFontSizeOverride("font_size", 13);
            tierBadge.AddThemeColorOverride("font_color", Color.FromHtml(DiscipleProgressionService.GetMartialTierColorHex(mTier)));
            top.AddChild(tierBadge);
            var title = new Label
            {
                Text = $"[{DiscipleProgressionService.GetSlotDisplayName(slot)}] {sName}{tagBadges}  Lv.{mastery.Level}/5 · {tierDef.TierTitle}" +
                       (isEquipped ? " ★出戰" : "") + fusionNote,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                ClipText = true,
                TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis
            };
            title.AddThemeFontSizeOverride("font_size", 13);
            top.AddChild(title);

            var sid = mastery.SkillId;
            var estSkillExp = _service.EstimateSkillExpGain(disc, sid, 65);
            var isMaxLv = mastery.Level >= _progCatalog.MaxMasteryLevel;
            var trainBtn = new Button
            {
                Text = isMaxLv ? "已圓滿" : $"陪練 (-45銀 → +{estSkillExp})",
                Disabled = isMaxLv || res.Silver < 45
            };
            if (!isMaxLv && res.Silver < 45)
            {
                trainBtn.TooltipText = $"缺 {45 - res.Silver} 銀";
            }
            else if (!isMaxLv)
            {
                trainBtn.TooltipText = $"潛質與特質加成後實際獲得 +{estSkillExp} 熟練度";
            }
            trainBtn.Pressed += () => ExecuteCampaignAction(_engine.CoachDiscipleSkill(_state, _selectedDiscipleId, sid));
            top.AddChild(trainBtn);

            if (!isEquipped)
            {
                var eqBtn = new Button { Text = "出戰" };
                eqBtn.Pressed += () => ExecuteAction(_service.EquipSkill(_state, _selectedDiscipleId, slot, sid));
                top.AddChild(eqBtn);
            }

            var barRow = new HBoxContainer();
            barRow.AddThemeConstantOverride("separation", 8);
            v.AddChild(barRow);
            var bar = ThemeHelper.CreateBar(tierDef.EnablesFusion ? ThemeHelper.GoldAccent : ThemeHelper.QiCyan, 8, Math.Max(1, tierDef.ExpToNext));
            bar.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            bar.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            bar.Value = tierDef.ExpToNext <= 0 ? 1 : mastery.Exp;
            barRow.AddChild(bar);
            var expText = tierDef.ExpToNext <= 0 ? "已圓滿" : $"{mastery.Exp}/{tierDef.ExpToNext}";
            var expLbl = new Label { Text = expText, CustomMinimumSize = new Vector2(64, 0), HorizontalAlignment = HorizontalAlignment.Right };
            expLbl.AddThemeFontSizeOverride("font_size", 11);
            expLbl.AddThemeColorOverride("font_color", tierDef.ExpToNext <= 0 ? ThemeHelper.GoldAccent : ThemeHelper.TextMuted);
            barRow.AddChild(expLbl);

            var synNote = _service.GetSkillSynergyNote(disc, mastery.SkillId);
            if (!string.IsNullOrEmpty(synNote))
            {
                var synLbl = new Label { Text = $"✦ {synNote}", AutowrapMode = TextServer.AutowrapMode.WordSmart };
                synLbl.AddThemeFontSizeOverride("font_size", 11);
                synLbl.AddThemeColorOverride("font_color", ThemeHelper.QiCyan);
                v.AddChild(synLbl);
            }

            var bonus = _progCatalog.TryGetSkillTierBonus(mastery.SkillId);
            if (bonus is not null)
            {
                var bLbl = new Label
                {
                    Text = mastery.Level >= 5 ? $"✓ {bonus.Tier5Summary}" :
                           mastery.Level >= 3 ? $"✓ {bonus.Tier3Summary}  |  5層：{bonus.Tier5Summary}" :
                           $"3層：{bonus.Tier3Summary}  |  5層：{bonus.Tier5Summary}",
                    AutowrapMode = TextServer.AutowrapMode.WordSmart
                };
                bLbl.AddThemeFontSizeOverride("font_size", 11);
                bLbl.AddThemeColorOverride("font_color", mastery.Level >= 3 ? ThemeHelper.GoldAccent : ThemeHelper.TextMuted);
                v.AddChild(bLbl);
            }

            _learnedList.AddChild(box);
        }

        // Unlearned manuals in Sect Library
        ClearChildren(_libraryList);
        foreach (var manualId in _state.Sect.UnlockedManualIds.Where(id => !disc.LearnedSkills.ContainsKey(id)))
        {
            _service.TryGetSkillInfo(manualId, out var sName, out var slot);
            var tags = _service.GetSkillTags(manualId);
            var tagBadges = tags.Count > 0
                ? " " + string.Join("", tags.Select(t => $"[{DiscipleProgressionService.GetCombatTagDisplayName(t)}]"))
                : "";
            var synNote = _service.GetSkillSynergyNote(disc, manualId);
            var card = new PanelContainer();
            card.AddThemeStyleboxOverride("panel", ThemeHelper.MakeBox(
                ThemeHelper.PanelAlt,
                !string.IsNullOrEmpty(synNote) ? ThemeHelper.QiCyan : ThemeHelper.BorderSubtle,
                1, 6, 8));
            var v = new VBoxContainer();
            v.AddThemeConstantOverride("separation", 3);
            card.AddChild(v);

            var top = new HBoxContainer();
            top.AddThemeConstantOverride("separation", 6);
            v.AddChild(top);
            var mTier = _service.GetMartialTier(manualId);
            var tierBadge = new Label
            {
                Text = $"[{DiscipleProgressionService.GetMartialTierDisplayName(mTier)}]"
            };
            tierBadge.AddThemeFontSizeOverride("font_size", 13);
            tierBadge.AddThemeColorOverride("font_color", Color.FromHtml(DiscipleProgressionService.GetMartialTierColorHex(mTier)));
            top.AddChild(tierBadge);
            var lbl = new Label
            {
                Text = $"[{DiscipleProgressionService.GetSlotDisplayName(slot)}] {sName}{tagBadges}",
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                ClipText = true,
                TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis
            };
            lbl.AddThemeFontSizeOverride("font_size", 13);
            top.AddChild(lbl);
            var learnBtn = new Button { Text = "修習", CustomMinimumSize = new Vector2(68, 0) };
            var mid = manualId;
            learnBtn.Pressed += () => ExecuteAction(_service.LearnSkill(_state, _selectedDiscipleId, mid));
            top.AddChild(learnBtn);

            if (!string.IsNullOrEmpty(synNote))
            {
                var synLbl = new Label { Text = $"✦ {synNote}", AutowrapMode = TextServer.AutowrapMode.WordSmart };
                synLbl.AddThemeFontSizeOverride("font_size", 11);
                synLbl.AddThemeColorOverride("font_color", ThemeHelper.GoldAccent);
                v.AddChild(synLbl);
            }

            var detailLbl = new Label
            {
                Text = _service.GetSkillPreviewText(manualId),
                AutowrapMode = TextServer.AutowrapMode.WordSmart
            };
            detailLbl.AddThemeFontSizeOverride("font_size", 11);
            detailLbl.AddThemeColorOverride("font_color", ThemeHelper.TextMuted);
            v.AddChild(detailLbl);

            _libraryList.AddChild(card);
        }

        // Muted guide for locked higher-tier manuals
        var lockedHigherCount = _battleCatalog.ActiveSkills.Select(x => (x.Id, x.Tier))
            .Concat(_battleCatalog.InternalArts.Select(x => (x.Id, x.Tier)))
            .Concat(_battleCatalog.PassiveRules.Select(x => (x.Id, x.Tier)))
            .Count(x => x.Tier > MartialTier.Basic && !_state.Sect.UnlockedManualIds.Contains(x.Id));
        var sourceHints = _service.GetLockedHigherTierSourceHints(_state);
        if (lockedHigherCount > 0 && sourceHints.Count > 0)
        {
            _lockedManualHintLabel.Text = $"尚有 {lockedHigherCount} 本 [上乘]/[鎮派] 秘籍未收錄：{string.Join(" / ", sourceHints)}。";
            _lockedManualHintLabel.Visible = true;
        }
        else
        {
            _lockedManualHintLabel.Visible = false;
        }
    }

    private void UpdateEquipmentCandidatePreviews()
    {
        if (_state is null || _weaponOption is null || _armorOption is null) return;

        EquipmentItemState? wItem = null;
        if (_weaponOption.Selected >= 0 && _weaponOption.Selected < _weaponInstanceIds.Count)
        {
            var id = _weaponInstanceIds[_weaponOption.Selected];
            wItem = _state.Sect.InventoryItems.FirstOrDefault(i => i.InstanceId == id);
        }
        if (wItem is not null)
        {
            _weaponOption.TooltipText = _service.GetItemFullTooltip(wItem);
            var eff = _service.GetItemEffectDescription(wItem);
            _weaponCandPreviewLabel.Text = string.IsNullOrEmpty(eff) ? "" : $"候選特效：{eff}";
            _weaponCandPreviewLabel.Visible = !string.IsNullOrEmpty(eff);
        }
        else
        {
            _weaponOption.TooltipText = "倉庫中無可用兵器";
            _weaponCandPreviewLabel.Text = "";
            _weaponCandPreviewLabel.Visible = false;
        }

        EquipmentItemState? aItem = null;
        if (_armorOption.Selected >= 0 && _armorOption.Selected < _armorInstanceIds.Count)
        {
            var id = _armorInstanceIds[_armorOption.Selected];
            aItem = _state.Sect.InventoryItems.FirstOrDefault(i => i.InstanceId == id);
        }
        if (aItem is not null)
        {
            _armorOption.TooltipText = _service.GetItemFullTooltip(aItem);
            var eff = _service.GetItemEffectDescription(aItem);
            _armorCandPreviewLabel.Text = string.IsNullOrEmpty(eff) ? "" : $"候選特效：{eff}";
            _armorCandPreviewLabel.Visible = !string.IsNullOrEmpty(eff);
        }
        else
        {
            _armorOption.TooltipText = "倉庫中無可用護甲";
            _armorCandPreviewLabel.Text = "";
            _armorCandPreviewLabel.Visible = false;
        }
    }

    private void AppendLog(string bbcodeLine)
    {
        _logLabel.AppendText(bbcodeLine + "\n");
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
